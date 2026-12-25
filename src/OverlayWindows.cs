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

    /// The rectangle shown while the area is being dragged out: a faint fill with a clear outline around it, so the
    /// area is seen on any page. The outline is a window of its own: one window has one opacity for all its pixels.
    sealed class SelectionFrame : OverlayWindow
    {
        const double FillOpacity = 0.3;

        readonly SelectionOutline outline = new SelectionOutline();

        public SelectionFrame() : base(true, true)
        {
            BackColor = Theme.Accent;
            Opacity = FillOpacity;
        }

        public void ShowAt(Rectangle area)
        {
            Bounds = area;
            if (!Visible) Show();
            outline.ShowAround(area);
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) outline.Hide();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) outline.Dispose();
            base.Dispose(disposing);
        }
    }

    /// The outline of the selection: a line in the accent colour with a dark hairline outside it, so that one of the
    /// two stands out on a light page and the other on a dark one.
    sealed class SelectionOutline : OverlayWindow
    {
        const int LinePx = 2;
        const int HairlinePx = 1;
        // Not fully opaque on purpose: only a window with an opacity lets the mouse through to other programs.
        const double OutlineOpacity = 0.9;

        int hairline;

        public SelectionOutline() : base(true, true)
        {
            BackColor = Theme.OnAccent;
            Opacity = OutlineOpacity;
            // Only thin strips are painted; a buffer as large as the selection for every mouse move would be slow.
            DoubleBuffered = false;
        }

        public void ShowAround(Rectangle area)
        {
            int scale = Math.Max(1, (int)Math.Round(Native.DpiScaleAt(area.Location)));
            hairline = HairlinePx * scale;
            Bounds = area;
            var strips = new Region(Rectangle.Empty);
            foreach (Rectangle strip in SelectionShape.OutlineStrips(area.Size, (LinePx + HairlinePx) * scale)) strips.Union(strip);
            Region old = Region;
            Region = strips;
            if (old != null) old.Dispose();
            if (!Visible) Show();
            // Painted at once and not when the message loop gets to it: the outline has to follow the mouse.
            Invalidate();
            Update();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            using (var line = new SolidBrush(Theme.Accent))
                e.Graphics.FillRectangle(line, Rectangle.Inflate(ClientRectangle, -hairline, -hairline));
        }
    }

    /// A window whose whole content is one picture with see-through pixels. Windows passes the clicks on
    /// such pixels to whatever is under the window.
    abstract class PictureWindow : OverlayWindow
    {
        protected PictureWindow(bool clickThrough, bool hiddenFromCapture) : base(clickThrough, hiddenFromCapture) { }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED;
                return cp;
            }
        }

        protected void ShowPicture(Bitmap picture, Rectangle bounds)
        {
            Bounds = bounds;
            Native.ShowLayered(Handle, picture, bounds.Location);
            if (!Visible) Show();
        }
    }

    /// A short status line next to the selected area: a pill with smooth edges.
    sealed class Toast : PictureWindow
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
                using (Bitmap picture = Draw(text, font, size))
                    ShowPicture(picture, new Rectangle(new Point(x, y), size));
            }
            hideTimer.Stop();
            if (autoHide) hideTimer.Start();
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

        /// Raised when the user asks to keep this translation on the screen and follow the text.
        public event Action PinRequested;

        public ResultOverlay(OverlayContent content) : base(false, false)
        {
            this.content = content;
            Bounds = content.Bounds;
            menu.ShowCheckMargin = false;
            menu.Items.Add(Texts.MenuCopyTranslation, null, (s, e) => Copy(content.Translation));
            menu.Items.Add(Texts.MenuCopyOriginal, null, (s, e) => Copy(content.Original));
            menu.Items.Add(Texts.MenuPin, null, (s, e) => { if (PinRequested != null) PinRequested(); });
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

    /// The translation that stays over a pinned area. Only the translated blocks, the frame and the close mark are
    /// drawn: the rest is see-through, so the page under it stays live and takes the clicks. It is hidden from
    /// screen capture, or the program would read its own translation at the next look.
    sealed class PinnedOverlay : PictureWindow
    {
        const int MarkPx = 20;
        const int MarkEdgePx = 5;
        // The cross is this share of the spot wide.
        const float CrossShare = 0.3f;
        const float CrossStrokePx = 1.6f;

        readonly ContextMenuStrip menu = Theme.CreateMenu();
        OverlayContent content;
        Rectangle mark;

        public event Action Copied;

        public PinnedOverlay() : base(false, true)
        {
            menu.ShowCheckMargin = false;
            ToolStripItem copyTranslation = menu.Items.Add(Texts.MenuCopyTranslation, null, (s, e) => Copy(content.Translation));
            ToolStripItem copyOriginal = menu.Items.Add(Texts.MenuCopyOriginal, null, (s, e) => Copy(content.Original));
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(Texts.MenuUnpin, null, (s, e) => Close());
            // There is nothing to copy while the area has no text.
            menu.Opening += (s, e) => copyTranslation.Enabled = copyOriginal.Enabled = content.Translation.Length > 0;
        }

        public void Show(OverlayContent shown)
        {
            content = shown;
            Size size = shown.Bounds.Size;
            float scale = Native.DpiScaleAt(shown.Bounds.Location);
            int side = (int)(MarkPx * scale), edge = (int)(MarkEdgePx * scale);
            mark = new Rectangle(size.Width - side - edge, edge, side, side);
            using (var picture = new Bitmap(size.Width, size.Height, PixelFormat.Format32bppPArgb))
            {
                using (var g = Graphics.FromImage(picture))
                {
                    OverlayRenderer.DrawBlocks(g, shown.Blocks);
                    OverlayRenderer.DrawFrame(g, size);
                    DrawMark(g, scale);
                }
                ShowPicture(picture, shown.Bounds);
            }
        }

        /// The close mark: a cross in a round spot in the corner of the area.
        void DrawMark(Graphics g, float scale)
        {
            Theme.FillPill(g, Theme.Accent, mark);
            float reach = mark.Width * CrossShare;
            float x = mark.Left + mark.Width / 2f, y = mark.Top + mark.Height / 2f;
            Theme.DrawStroke(g, Theme.OnAccent, CrossStrokePx * scale, new PointF(x - reach / 2, y - reach / 2), new PointF(x + reach / 2, y + reach / 2));
            Theme.DrawStroke(g, Theme.OnAccent, CrossStrokePx * scale, new PointF(x + reach / 2, y - reach / 2), new PointF(x - reach / 2, y + reach / 2));
        }

        void Copy(string text)
        {
            Clipboard.SetText(text);
            if (Copied != null) Copied();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (e.Button == MouseButtons.Right) menu.Show(Cursor.Position);
            else if (e.Button == MouseButtons.Left && mark.Contains(e.Location)) Close();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }
}
