using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// Soft warm colours; the user dislikes blue, so the default blue menu highlight is replaced too.
    /// Nothing has a frame: a control differs from the window only by its fill, and every shape is rounded.
    static class Theme
    {
        /// The translation is drawn in the nearest system font to the page, not in the font of the program's own windows.
        public const string PageFontName = "Segoe UI";
        public const string MonospaceFontName = "Consolas";
        public const float MenuFontPt = 9.5f;
        /// Sizes in the code are written for a monitor at 100 % scale.
        public const float DesignDpi = 96f;
        public const int CheckRadiusPx = 5;
        const float MenuItemRadiusPx = 6f;
        const int MenuPaddingPx = 4;
        const int MenuItemPaddingPx = 4;
        // The tick inside its square box, as shares of the side.
        const float CheckStrokeShare = 0.1f;
        static readonly PointF CheckStart = new PointF(0.27f, 0.52f);
        static readonly PointF CheckTurn = new PointF(0.43f, 0.68f);
        static readonly PointF CheckEnd = new PointF(0.74f, 0.34f);

        public static readonly Color Surface = Color.FromArgb(46, 43, 40);
        public static readonly Color Control = Color.FromArgb(62, 58, 53);
        public static readonly Color ControlHover = Color.FromArgb(76, 70, 63);
        public static readonly Color ControlPressed = Color.FromArgb(90, 83, 75);
        /// A field that waits for input: the accent mixed into the surface.
        public static readonly Color ControlActive = Color.FromArgb(77, 80, 67);
        public static readonly Color Divider = Color.FromArgb(96, 89, 80);
        public static readonly Color Text = Color.FromArgb(237, 230, 218);
        public static readonly Color TextMuted = Color.FromArgb(178, 170, 158);
        public static readonly Color Accent = Color.FromArgb(156, 175, 136);
        /// Text and marks on an accent fill.
        public static readonly Color OnAccent = Surface;
        // A menu floats above the window, so it is one step lighter than the window, and so is its highlight.
        static readonly Color MenuSurface = Control;
        static readonly Color MenuHighlight = ControlPressed;

        /// The font of the program's own windows, menus and messages.
        public static string UiFontName { get; private set; } = PageFontName;

        /// Takes the first of the fonts that this Windows has; without any of them the font stays as it is.
        public static void UseUiFont(params string[] preferred)
        {
            foreach (string name in preferred)
            {
                // A missing font is silently replaced by another one, which shows in the name.
                using (var probe = new Font(name, MenuFontPt))
                {
                    if (probe.Name != name) continue;
                    UiFontName = name;
                    return;
                }
            }
        }

        /// A size written for 100 % scale, in the pixels of the monitor the control is on.
        public static int Scaled(Control control, int designPx)
        {
            return (int)Math.Round(designPx * control.DeviceDpi / DesignDpi);
        }

        public static Color Fill(bool hover, bool pressed)
        {
            return pressed ? ControlPressed : hover ? ControlHover : Control;
        }

        /// A filled shape with smooth round corners.
        public static void FillRounded(Graphics g, Color color, RectangleF rect, float radius)
        {
            float d = Math.Min(radius * 2, Math.Min(rect.Width, rect.Height));
            if (d <= 0) return;
            using (var path = new GraphicsPath())
            using (var brush = new SolidBrush(color))
            {
                path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                Smooth(g, () => g.FillPath(brush, path));
            }
        }

        /// A line through the points with smooth round ends and corners.
        public static void DrawStroke(Graphics g, Color color, float width, params PointF[] points)
        {
            using (var pen = new Pen(color, width) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round })
                Smooth(g, () => g.DrawLines(pen, points));
        }

        /// A tick in the middle of the box. Drawn, because the tick of a font looks different in every font.
        public static void DrawCheck(Graphics g, RectangleF box, Color color)
        {
            float side = Math.Min(box.Width, box.Height);
            float left = box.Left + (box.Width - side) / 2, top = box.Top + (box.Height - side) / 2;
            Func<PointF, PointF> place = share => new PointF(left + share.X * side, top + share.Y * side);
            DrawStroke(g, color, side * CheckStrokeShare, place(CheckStart), place(CheckTurn), place(CheckEnd));
        }

        static void Smooth(Graphics g, Action draw)
        {
            SmoothingMode smoothing = g.SmoothingMode;
            PixelOffsetMode offset = g.PixelOffsetMode;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            draw();
            g.SmoothingMode = smoothing;
            g.PixelOffsetMode = offset;
        }

        /// A shape with fully round ends.
        public static void FillPill(Graphics g, Color color, Rectangle rect)
        {
            FillRounded(g, color, rect, rect.Height / 2f);
        }

        public static ContextMenuStrip CreateMenu()
        {
            var menu = new ContextMenuStrip
            {
                Renderer = new MenuRenderer(),
                BackColor = MenuSurface,
                ForeColor = Text,
                Font = new Font(UiFontName, MenuFontPt),
                ShowImageMargin = false,
                ShowCheckMargin = true,
                Padding = new Padding(MenuPaddingPx),
            };
            menu.HandleCreated += (s, e) => Native.RoundCorners(menu.Handle);
            menu.ItemAdded += (s, e) => e.Item.Padding = new Padding(0, MenuItemPaddingPx, 0, MenuItemPaddingPx);
            return menu;
        }

        sealed class MenuRenderer : ToolStripProfessionalRenderer
        {
            public MenuRenderer() : base(new MenuColors()) { }

            protected override void OnRenderToolStripBorder(ToolStripRenderEventArgs e) { }

            protected override void OnRenderMenuItemBackground(ToolStripItemRenderEventArgs e)
            {
                if (e.Item.Selected && e.Item.Enabled)
                    FillRounded(e.Graphics, MenuHighlight, new RectangleF(PointF.Empty, e.Item.Size), MenuItemRadiusPx);
            }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = Text;
                base.OnRenderItemText(e);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                DrawCheck(e.Graphics, e.ImageRectangle, Accent);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = Text;
                base.OnRenderArrow(e);
            }
        }

        sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return MenuSurface; } }
            public override Color ImageMarginGradientBegin { get { return MenuSurface; } }
            public override Color ImageMarginGradientMiddle { get { return MenuSurface; } }
            public override Color ImageMarginGradientEnd { get { return MenuSurface; } }
            public override Color SeparatorDark { get { return Divider; } }
            public override Color SeparatorLight { get { return MenuSurface; } }
        }
    }
}
