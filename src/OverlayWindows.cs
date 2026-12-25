using System;
using System.Drawing;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// A borderless always-on-top window that never takes the keyboard focus,
    /// so the program under it keeps its open menus and tooltips.
    abstract class OverlayWindow : Form
    {
        readonly bool clickThrough;
        readonly bool hiddenFromCapture;

        protected OverlayWindow(bool clickThrough, bool hiddenFromCapture)
        {
            this.clickThrough = clickThrough;
            this.hiddenFromCapture = hiddenFromCapture;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            AutoScaleMode = AutoScaleMode.None;
            ShowInTaskbar = false;
            DoubleBuffered = true;
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_TOPMOST | Native.WS_EX_TOOLWINDOW | Native.WS_EX_NOACTIVATE;
                if (clickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            if (hiddenFromCapture) Native.SetWindowDisplayAffinity(Handle, Native.WDA_EXCLUDEFROMCAPTURE);
        }

        protected override void WndProc(ref Message m)
        {
            // Sizes are set in screen pixels; the automatic rescale on another monitor would change them.
            if (m.Msg == Native.WM_DPICHANGED) return;
            base.WndProc(ref m);
        }
    }

    /// The translucent rectangle shown while the area is being dragged out.
    sealed class SelectionFrame : OverlayWindow
    {
        const double FrameOpacity = 0.3;

        public SelectionFrame() : base(true, true)
        {
            BackColor = Theme.Accent;
            Opacity = FrameOpacity;
        }

        public void ShowAt(Rectangle area)
        {
            Bounds = area;
            if (!Visible) Show();
        }
    }

    /// A short status line next to the selected area: a pill with smooth edges, shown as a picture with see-through corners.
    sealed class Toast : OverlayWindow
    {
        const float FontPx = 15f;
        const int PaddingX = 16;
        const int PaddingY = 8;
        const int OffsetPx = 6;
        const int AutoHideMs = 3000;

        static readonly StringFormat Centred = new StringFormat(StringFormatFlags.NoWrap | StringFormatFlags.NoClip)
        {
            Alignment = StringAlignment.Center,
            LineAlignment = StringAlignment.Center,
        };

        readonly Timer hideTimer = new Timer { Interval = AutoHideMs };

        public Toast() : base(true, true)
        {
            hideTimer.Tick += (s, e) => HideNow();
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED;
                return cp;
            }
        }

        /// Shows the message under the area, or above it when there is no room below.
        public void ShowNear(Rectangle area, string text, bool autoHide)
        {
            float scale = Native.DpiScaleAt(area.Location);
            using (var font = new Font(Theme.UiFontName, FontPx * scale, GraphicsUnit.Pixel))
            {
                Size size = TextRenderer.MeasureText(text, font);
                size = new Size(size.Width + (int)(2 * PaddingX * scale), size.Height + (int)(2 * PaddingY * scale));
                Rectangle screen = Screen.FromRectangle(area).Bounds;
                int offset = (int)(OffsetPx * scale);
                int y = area.Bottom + offset + size.Height <= screen.Bottom ? area.Bottom + offset : area.Top - offset - size.Height;
                int x = Math.Max(screen.Left, Math.Min(area.Left, screen.Right - size.Width));
                Bounds = new Rectangle(new Point(x, y), size);
                using (Bitmap picture = Draw(text, font, size))
                    Native.ShowLayered(Handle, picture, Bounds.Location);
            }
            hideTimer.Stop();
            if (autoHide) hideTimer.Start();
            if (!Visible) Show();
        }

        static Bitmap Draw(string text, Font font, Size size)
        {
            var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb);
            var area = new Rectangle(Point.Empty, size);
            using (var g = Graphics.FromImage(picture))
            using (var brush = new SolidBrush(Theme.Text))
            {
                Theme.FillPill(g, Theme.Surface, area);
                g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                g.DrawString(text, font, brush, area, Centred);
            }
            return picture;
        }

        public void HideNow()
        {
            hideTimer.Stop();
            Hide();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) hideTimer.Dispose();
            base.Dispose(disposing);
        }
    }

    /// The translation drawn over the selected area. Esc and Ctrl+C are taken as
    /// system hotkeys while it is open, because the window itself never has the focus.
    sealed class ResultOverlay : OverlayWindow
    {
        const int EscHotkeyId = 1;
        const int CopyHotkeyId = 2;

        readonly OverlayContent content;
        readonly ContextMenuStrip menu = Theme.CreateMenu();

        public event Action Copied;

        public ResultOverlay(OverlayContent content) : base(false, false)
        {
            this.content = content;
            Bounds = content.Bounds;
            menu.ShowCheckMargin = false;
            menu.Items.Add(Texts.MenuCopyTranslation, null, (s, e) => Copy(content.Translation));
            menu.Items.Add(Texts.MenuCopyOriginal, null, (s, e) => Copy(content.Original));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Texts.MenuClose, null, (s, e) => Close());
        }

        public bool Covers(Point screenPoint)
        {
            return Bounds.Contains(screenPoint) || (menu.Visible && menu.Bounds.Contains(screenPoint));
        }

        void Copy(string text)
        {
            Clipboard.SetText(text);
            if (Copied != null) Copied();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RegisterHotKey(Handle, EscHotkeyId, Native.MOD_NOREPEAT, Native.VK_ESCAPE);
            Native.RegisterHotKey(Handle, CopyHotkeyId, Native.MOD_CONTROL | Native.MOD_NOREPEAT, Native.VK_C);
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Native.UnregisterHotKey(Handle, EscHotkeyId);
            Native.UnregisterHotKey(Handle, CopyHotkeyId);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                if ((int)m.WParam == EscHotkeyId) Close();
                else Copy(content.Translation);
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) menu.Show(Cursor.Position);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            OverlayRenderer.Draw(e.Graphics, content);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                menu.Dispose();
                content.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
