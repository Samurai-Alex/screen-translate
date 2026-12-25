using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace ScreenTranslate
{
    static class Autostart
    {
        const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
        const string ValueName = "ScreenTranslate";

        public static void Apply(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKey, true))
            {
                if (enabled) key.SetValue(ValueName, "\"" + Application.ExecutablePath + "\"");
                else key.DeleteValue(ValueName, false);
            }
        }
    }

    /// The tray icon and the link between the mouse gesture, the translation and the windows.
    sealed class TrayApp : ApplicationContext
    {
        const string SettingsFile = "settings.ini";
        const string HistoryFile = "history.json";
        // Windows cuts the tray hint at this length; a longer text makes NotifyIcon throw.
        const int TrayTextLimit = 63;
        const int UpdateNoteMs = 8000;

        readonly string settingsPath = DataFolder.PathOf(SettingsFile);
        readonly string historyPath = DataFolder.PathOf(HistoryFile);
        readonly Settings settings;
        readonly HistoryStore history;
        readonly GestureLogic gesture = new GestureLogic();
        readonly SelectionFrame frame = new SelectionFrame();
        readonly Toast toast = new Toast();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = Theme.CreateMenu();
        readonly Icon activeIcon = AppIcons.Tray(false);
        readonly Icon pausedIcon = AppIcons.Tray(true);
        readonly Icon windowIcon = AppIcons.Window();
        readonly MouseHook hook;
        readonly UpdateChecker updates = new UpdateChecker();
        readonly SynchronizationContext ui;
        readonly RegisteredWaitHandle settingsRequests;

        // Both exist only while the trigger is on the keyboard.
        KeyboardHook keyboard;
        KeyTriggerLogic keyLogic;
        SettingsWindow settingsWindow;
        HistoryWindow historyWindow;
        ResultOverlay overlay;
        PinnedArea pinned;
        // The first lines of the tray menu while a newer version waits to be downloaded.
        ToolStripItem updateItem;
        Release update;
        string[] pausedApps;
        bool paused;
        int run;

        /// showSettings is signalled when the program is started a second time.
        public TrayApp(WaitHandle showSettings)
        {
            bool firstRun = !File.Exists(settingsPath);
            settings = Settings.Load(settingsPath);
            history = HistoryStore.Load(historyPath);
            ApplySettings();

            // Creating a window handle also sets up the context used to leave the mouse hook quickly.
            IntPtr handle = frame.Handle;
            ui = SynchronizationContext.Current;

            hook = new MouseHook(OnMouse);
            ApplyTrigger();
            BuildMenu();
            tray.ContextMenuStrip = menu;
            tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) OpenSettings(); };
            tray.Visible = true;
            UpdateTray();
            updates.Found += OfferUpdate;

            settingsRequests = ThreadPool.RegisterWaitForSingleObject(
                showSettings, (state, timedOut) => ui.Post(_ => OpenSettings(), null), null, Timeout.Infinite, false);
            // A new user sees at once what to hold and that the program is running.
            if (firstRun) OpenSettings();
        }

        void ApplySettings()
        {
            settings.Save(settingsPath);
            Autostart.Apply(settings.Autostart);
            pausedApps = AutoPause.ParseApps(settings.PausedApps);
        }

        /// True while the user is in a program that must be left alone: the trigger then acts there as if
        /// this program was not running. Runs inside the hooks, so it only asks Windows a few quick questions.
        bool StaysAway()
        {
            if (!settings.PauseInFullscreen && pausedApps.Length == 0) return false;
            IntPtr window = Native.ForegroundWindow();
            Rectangle bounds, monitor;
            bool maximized;
            string className;
            if (settings.PauseInFullscreen && Native.TryDescribe(window, out bounds, out monitor, out maximized, out className)
                && AutoPause.IsFullscreen(bounds, monitor, maximized, className)) return true;
            if (pausedApps.Length == 0) return false;
            string path = Native.ProcessPathOf(window);
            return path != null && Array.IndexOf(pausedApps, AutoPause.NameOf(path)) >= 0;
        }

        void BuildMenu()
        {
            var pause = new ToolStripMenuItem(Texts.MenuPause) { CheckOnClick = true };
            pause.CheckedChanged += (s, e) =>
            {
                paused = pause.Checked;
                DropGesture();
                UpdateTray();
            };

            menu.Items.Add(pause);
            menu.Items.Add(Texts.MenuHistory, null, (s, e) => OpenHistory());
            menu.Items.Add(Texts.MenuSettings, null, (s, e) => OpenSettings());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Texts.MenuExit, null, (s, e) => ExitThread());
        }

        /// Tells about a newer version once and keeps a line for it at the top of the tray menu.
        void OfferUpdate(Release release)
        {
            update = release;
            string version = UpdateInfo.Label(release.Version);
            if (updateItem == null)
            {
                updateItem = new ToolStripMenuItem();
                // UpdateInfo lets through only pages of GitHub itself.
                updateItem.Click += (s, e) => Process.Start(update.Page);
                menu.Items.Insert(0, updateItem);
                menu.Items.Insert(1, new ToolStripSeparator());
            }
            updateItem.Text = string.Format(Texts.MenuUpdateFormat, version);
            tray.ShowBalloonTip(UpdateNoteMs, Texts.AppName, string.Format(Texts.UpdateNoteFormat, version), ToolTipIcon.None);
        }

        void OpenSettings()
        {
            if (settingsWindow != null)
            {
                settingsWindow.Activate();
                return;
            }
            settingsWindow = new SettingsWindow(settings, OcrReader.InstalledTags(), windowIcon, true);
            // The trigger does nothing while the window is open, so it can be pressed there to pick it again.
            DropGesture();
            settingsWindow.Changed += () =>
            {
                ApplySettings();
                ApplyTrigger();
                UpdateTray();
            };
            settingsWindow.FormClosed += (s, e) => settingsWindow = null;
            settingsWindow.Show();
            settingsWindow.Activate();
        }

        void OpenHistory()
        {
            if (historyWindow == null)
            {
                historyWindow = new HistoryWindow(history, windowIcon, true);
                historyWindow.Cleared += () => history.Save(historyPath);
                historyWindow.FormClosed += (s, e) => historyWindow = null;
                historyWindow.Show();
            }
            historyWindow.Activate();
        }

        void Remember(OverlayContent content)
        {
            if (!history.Add(content.Original, content.Translation, DateTime.Now)) return;
            history.Save(historyPath);
            if (historyWindow != null) historyWindow.Reload();
        }

        bool Suspended { get { return paused || settingsWindow != null; } }

        /// Points the hooks at the trigger from the settings.
        void ApplyTrigger()
        {
            hook.Trigger = settings.Trigger.Button;
            DropGesture();
            bool onKeyboard = keyLogic != null;
            if (onKeyboard && keyboard == null) keyboard = new KeyboardHook(OnKey);
            if (!onKeyboard && keyboard != null)
            {
                keyboard.Dispose();
                keyboard = null;
            }
        }

        /// Forgets a half-made selection and the keys seen so far.
        void DropGesture()
        {
            gesture.Reset();
            frame.Hide();
            keyLogic = settings.Trigger.IsMouse ? null : new KeyTriggerLogic(settings.Trigger);
        }

        void UpdateTray()
        {
            string text = paused ? Texts.TrayHintPaused : string.Format(Texts.TrayHintFormat, TriggerNames.Describe(settings.Trigger));
            tray.Icon = paused ? pausedIcon : activeIcon;
            tray.Text = text.Length > TrayTextLimit ? text.Substring(0, TrayTextLimit) : text;
        }

        /// Runs inside the mouse hook: only quick work here, the rest is posted to the message loop.
        bool OnMouse(MouseEventKind kind, Point position)
        {
            if (Suspended) return false;
            switch (kind)
            {
                case MouseEventKind.TriggerDown:
                    if (StaysAway()) return false;
                    ui.Post(_ => CloseOverlay(), null);
                    return Apply(gesture.TriggerDown(position));
                case MouseEventKind.TriggerUp:
                    return Apply(gesture.TriggerUp(position));
                case MouseEventKind.Move:
                    return Apply(gesture.Move(position));
                default:
                    if (overlay != null && !overlay.Covers(position)) ui.Post(_ => CloseOverlay(), null);
                    // A click while the keys are held means the keys were for that click (Ctrl+Alt+click), not for a selection.
                    if (keyLogic != null && gesture.Active)
                    {
                        keyLogic.Cancel();
                        gesture.Reset();
                        frame.Hide();
                    }
                    return false;
            }
        }

        /// Runs inside the keyboard hook, with the same rule: only quick work here.
        bool OnKey(int key, bool down)
        {
            if (Suspended) return false;
            KeyResult result = down ? keyLogic.Down(key, Native.HeldModifiers()) : keyLogic.Up(key);
            switch (result.Signal)
            {
                case KeySignal.TriggerDown:
                    if (StaysAway())
                    {
                        // Forgets the press, so the key goes to the program now and at its release.
                        keyLogic = new KeyTriggerLogic(settings.Trigger);
                        return false;
                    }
                    ui.Post(_ => CloseOverlay(), null);
                    Apply(gesture.TriggerDown(MouseHook.CursorPosition()));
                    break;
                case KeySignal.TriggerUp:
                    Apply(gesture.TriggerUp(MouseHook.CursorPosition()));
                    break;
                case KeySignal.Cancel:
                    gesture.Reset();
                    frame.Hide();
                    break;
            }
            return result.Swallow;
        }

        bool Apply(GestureResult result)
        {
            switch (result.Signal)
            {
                case GestureSignal.Begin:
                    run++;
                    toast.HideNow();
                    frame.ShowAt(gesture.Selection);
                    break;
                case GestureSignal.Update:
                    frame.ShowAt(gesture.Selection);
                    break;
                case GestureSignal.Cancel:
                    frame.Hide();
                    break;
                case GestureSignal.Complete:
                    Rectangle selection = gesture.Selection;
                    ui.Post(_ => Translate(selection), null);
                    break;
                case GestureSignal.ReplayClick:
                    // Modifiers alone were never held back, so there is nothing to send again.
                    Trigger trigger = settings.Trigger;
                    if (trigger.IsMouse) ui.Post(_ => hook.ReplayClick(), null);
                    else if (trigger.Key != 0) ui.Post(_ => KeyboardHook.ReplayPress(trigger.Key), null);
                    break;
            }
            return result.Swallow;
        }

        /// Keeps this translation on the screen; it then follows the text in the selected area.
        void Pin(Rectangle selection, OverlayContent content)
        {
            Unpin();
            var area = new PinnedArea(selection, settings.Pair, content);
            area.Copied += place => toast.ShowNear(place, Texts.Copied, true);
            area.Unpinned += () => { if (pinned == area) pinned = null; };
            pinned = area;
            CloseOverlay();
        }

        void Unpin()
        {
            if (pinned == null) return;
            PinnedArea area = pinned;
            pinned = null;
            area.Dispose();
        }

        async void Translate(Rectangle selection)
        {
            // One pinned area at a time: a new selection takes its place.
            Unpin();
            int started = run;
            toast.ShowNear(selection, Texts.Translating, false);
            OverlayContent content = null;
            string failure = null;
            try { content = await Pipeline.RunAsync(selection, settings.Pair); }
            catch (PipelineException e) { failure = e.Message; }
            catch (Exception) { failure = Texts.UnexpectedError; }

            if (started != run)
            {
                // A new selection began meanwhile; this result is no longer wanted.
                if (content != null) content.Dispose();
                return;
            }
            frame.Hide();
            if (content == null)
            {
                toast.ShowNear(selection, failure, true);
                return;
            }
            toast.HideNow();
            Remember(content);
            overlay = new ResultOverlay(content);
            overlay.Copied += () => toast.ShowNear(content.Bounds, Texts.Copied, true);
            overlay.PinRequested += () => Pin(selection, content);
            overlay.FormClosed += (s, e) =>
            {
                overlay = null;
                // The pixel buffers of a capture are large and the app then idles for hours: free them now, not at the next
                // collection. Posted, because the window is disposed only after this event.
                ui.Post(_ => GC.Collect(), null);
            };
            overlay.Show();
        }

        void CloseOverlay()
        {
            if (overlay != null) overlay.Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                settingsRequests.Unregister(null);
                updates.Dispose();
                hook.Dispose();
                if (keyboard != null) keyboard.Dispose();
                if (settingsWindow != null) settingsWindow.Close();
                if (historyWindow != null) historyWindow.Close();
                tray.Visible = false;
                tray.Dispose();
                foreach (Icon icon in new[] { activeIcon, pausedIcon, windowIcon }) icon.Dispose();
                menu.Dispose();
                CloseOverlay();
                Unpin();
                frame.Dispose();
                toast.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
