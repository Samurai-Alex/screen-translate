using System;
using System.Drawing;
using System.Drawing.Drawing2D;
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
        const int IconSizePx = 32;
        const int IconCornerPx = 8;
        const float IconFontPx = 22f;
        const string IconLetter = "Я";
        // Windows cuts the tray hint at this length; a longer text makes NotifyIcon throw.
        const int TrayTextLimit = 63;

        readonly string settingsPath = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), SettingsFile);
        readonly Settings settings;
        readonly GestureLogic gesture = new GestureLogic();
        readonly SelectionFrame frame = new SelectionFrame();
        readonly Toast toast = new Toast();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = Theme.CreateMenu();
        readonly Icon activeIcon = DrawIcon(Theme.Accent);
        readonly Icon pausedIcon = DrawIcon(Theme.AccentPaused);
        readonly MouseHook hook;
        readonly SynchronizationContext ui;
        readonly RegisteredWaitHandle settingsRequests;

        // Both exist only while the trigger is on the keyboard.
        KeyboardHook keyboard;
        KeyTriggerLogic keyLogic;
        SettingsWindow settingsWindow;
        ResultOverlay overlay;
        bool paused;
        int run;

        /// showSettings is signalled when the program is started a second time.
        public TrayApp(WaitHandle showSettings)
        {
            bool firstRun = !File.Exists(settingsPath);
            settings = Settings.Load(settingsPath);
            ApplySettings();

            // Creating a window handle also sets up the context used to leave the mouse hook quickly.
            IntPtr handle = frame.Handle;
            ui = SynchronizationContext.Current;

            hook = new MouseHook(OnMouse);
            ApplyTrigger();
            BuildMenu();
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => OpenSettings();
            tray.Visible = true;
            UpdateTray();

            settingsRequests = ThreadPool.RegisterWaitForSingleObject(
                showSettings, (state, timedOut) => ui.Post(_ => OpenSettings(), null), null, Timeout.Infinite, false);
            // A new user sees at once what to hold and that the program is running.
            if (firstRun) OpenSettings();
        }

        void ApplySettings()
        {
            settings.Save(settingsPath);
            Autostart.Apply(settings.Autostart);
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
            menu.Items.Add(Texts.MenuSettings, null, (s, e) => OpenSettings());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Texts.MenuExit, null, (s, e) => ExitThread());
        }

        void OpenSettings()
        {
            if (settingsWindow != null)
            {
                settingsWindow.Activate();
                return;
            }
            settingsWindow = new SettingsWindow(settings.Trigger, settings.Autostart, activeIcon, true);
            // The trigger does nothing while the window is open, so it can be pressed there to pick it again.
            DropGesture();
            settingsWindow.TriggerChosen += trigger =>
            {
                settings.Trigger = trigger;
                ApplySettings();
                ApplyTrigger();
                UpdateTray();
            };
            settingsWindow.AutostartChanged += enabled =>
            {
                settings.Autostart = enabled;
                ApplySettings();
            };
            settingsWindow.FormClosed += (s, e) => settingsWindow = null;
            settingsWindow.Show();
            settingsWindow.Activate();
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

        public static Icon DrawIcon(Color colour)
        {
            using (var bitmap = new Bitmap(IconSizePx, IconSizePx))
            using (var g = Graphics.FromImage(bitmap))
            using (var shape = new GraphicsPath())
            using (var fill = new SolidBrush(colour))
            using (var ink = new SolidBrush(Theme.Surface))
            using (var font = new Font(Theme.FontName, IconFontPx, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAliasGridFit;
                int d = IconCornerPx * 2, far = IconSizePx - d - 1;
                shape.AddArc(0, 0, d, d, 180, 90);
                shape.AddArc(far, 0, d, d, 270, 90);
                shape.AddArc(far, far, d, d, 0, 90);
                shape.AddArc(0, far, d, d, 90, 90);
                shape.CloseFigure();
                g.FillPath(fill, shape);
                g.DrawString(IconLetter, font, ink, new RectangleF(0, 0, IconSizePx, IconSizePx), centred);
                return Icon.FromHandle(bitmap.GetHicon());
            }
        }

        /// Runs inside the mouse hook: only quick work here, the rest is posted to the message loop.
        bool OnMouse(MouseEventKind kind, Point position)
        {
            if (Suspended) return false;
            switch (kind)
            {
                case MouseEventKind.TriggerDown:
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

        async void Translate(Rectangle selection)
        {
            int started = run;
            toast.ShowNear(selection, Texts.Translating, false);
            OverlayContent content = null;
            string failure = null;
            try { content = await Pipeline.RunAsync(selection); }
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
            overlay = new ResultOverlay(content);
            overlay.Copied += () => toast.ShowNear(content.Bounds, Texts.Copied, true);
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
                hook.Dispose();
                if (keyboard != null) keyboard.Dispose();
                if (settingsWindow != null) settingsWindow.Close();
                tray.Visible = false;
                tray.Dispose();
                foreach (Icon icon in new[] { activeIcon, pausedIcon })
                {
                    Native.DestroyIcon(icon.Handle);
                    icon.Dispose();
                }
                menu.Dispose();
                CloseOverlay();
                frame.Dispose();
                toast.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
