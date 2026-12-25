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

        readonly string settingsPath = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), SettingsFile);
        readonly Settings settings;
        readonly GestureLogic gesture = new GestureLogic();
        readonly SelectionFrame frame = new SelectionFrame();
        readonly Toast toast = new Toast();
        readonly NotifyIcon tray = new NotifyIcon();
        readonly ContextMenuStrip menu = Theme.CreateMenu();
        readonly MouseHook hook;
        readonly SynchronizationContext ui;

        ResultOverlay overlay;
        bool paused;
        int run;

        public TrayApp()
        {
            settings = Settings.Load(settingsPath);
            ApplySettings();

            // Creating a window handle also sets up the context used to leave the mouse hook quickly.
            IntPtr handle = frame.Handle;
            ui = SynchronizationContext.Current;

            hook = new MouseHook(OnMouse) { Trigger = settings.Button };
            BuildMenu();
            tray.ContextMenuStrip = menu;
            tray.Visible = true;
            UpdateTray();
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
                gesture.Reset();
                frame.Hide();
                UpdateTray();
            };

            var back = new ToolStripMenuItem(Texts.MenuButtonBack);
            var forward = new ToolStripMenuItem(Texts.MenuButtonForward);
            Action<TriggerButton> choose = button =>
            {
                settings.Button = hook.Trigger = button;
                back.Checked = button == TriggerButton.Back;
                forward.Checked = button == TriggerButton.Forward;
                ApplySettings();
            };
            back.Click += (s, e) => choose(TriggerButton.Back);
            forward.Click += (s, e) => choose(TriggerButton.Forward);
            back.Checked = settings.Button == TriggerButton.Back;
            forward.Checked = settings.Button == TriggerButton.Forward;
            var buttonMenu = new ToolStripMenuItem(Texts.MenuButton);
            buttonMenu.DropDown = Theme.CreateMenu();
            buttonMenu.DropDownItems.Add(back);
            buttonMenu.DropDownItems.Add(forward);

            var autostart = new ToolStripMenuItem(Texts.MenuAutostart) { CheckOnClick = true, Checked = settings.Autostart };
            autostart.CheckedChanged += (s, e) =>
            {
                settings.Autostart = autostart.Checked;
                ApplySettings();
            };

            menu.Items.Add(pause);
            menu.Items.Add(buttonMenu);
            menu.Items.Add(autostart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Texts.MenuExit, null, (s, e) => ExitThread());
        }

        void UpdateTray()
        {
            Icon old = tray.Icon;
            tray.Icon = DrawIcon(paused ? Theme.AccentPaused : Theme.Accent);
            tray.Text = paused ? Texts.TrayHintPaused : Texts.TrayHint;
            if (old != null)
            {
                Native.DestroyIcon(old.Handle);
                old.Dispose();
            }
        }

        static Icon DrawIcon(Color colour)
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
            if (paused) return false;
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
                    return false;
            }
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
                    ui.Post(_ => hook.ReplayClick(), null);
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
                hook.Dispose();
                tray.Visible = false;
                tray.Dispose();
                menu.Dispose();
                CloseOverlay();
                frame.Dispose();
                toast.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
