using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// Soft warm colours; the user dislikes blue, so the default blue menu highlight is replaced too.
    static class Theme
    {
        public const string FontName = "Segoe UI";
        public const string MonospaceFontName = "Consolas";
        public const float MenuFontPt = 9.5f;
        public const string CheckMark = "✓";
        /// Sizes in the code are written for a monitor at 100 % scale.
        public const float DesignDpi = 96f;

        public static readonly Color Surface = Color.FromArgb(46, 43, 40);
        public static readonly Color SurfaceHover = Color.FromArgb(72, 66, 59);
        public static readonly Color Border = Color.FromArgb(96, 89, 80);
        public static readonly Color Text = Color.FromArgb(237, 230, 218);
        public static readonly Color TextMuted = Color.FromArgb(178, 170, 158);
        public static readonly Color Accent = Color.FromArgb(156, 175, 136);

        /// A size written for 100 % scale, in the pixels of the monitor the control is on.
        public static int Scaled(Control control, int designPx)
        {
            return (int)Math.Round(designPx * control.DeviceDpi / DesignDpi);
        }

        public static ContextMenuStrip CreateMenu()
        {
            return new ContextMenuStrip
            {
                Renderer = new MenuRenderer(),
                BackColor = Surface,
                ForeColor = Text,
                Font = new Font(FontName, MenuFontPt),
                ShowImageMargin = false,
                ShowCheckMargin = true,
            };
        }

        sealed class MenuRenderer : ToolStripProfessionalRenderer
        {
            public MenuRenderer() : base(new MenuColors()) { }

            protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e)
            {
                e.TextColor = Text;
                base.OnRenderItemText(e);
            }

            protected override void OnRenderItemCheck(ToolStripItemImageRenderEventArgs e)
            {
                TextRenderer.DrawText(e.Graphics, CheckMark, e.Item.Font, e.ImageRectangle, Accent,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            }

            protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e)
            {
                e.ArrowColor = Text;
                base.OnRenderArrow(e);
            }
        }

        sealed class MenuColors : ProfessionalColorTable
        {
            public override Color ToolStripDropDownBackground { get { return Surface; } }
            public override Color ImageMarginGradientBegin { get { return Surface; } }
            public override Color ImageMarginGradientMiddle { get { return Surface; } }
            public override Color ImageMarginGradientEnd { get { return Surface; } }
            public override Color MenuBorder { get { return Border; } }
            public override Color MenuItemBorder { get { return SurfaceHover; } }
            public override Color MenuItemSelected { get { return SurfaceHover; } }
            public override Color SeparatorDark { get { return Border; } }
            public override Color SeparatorLight { get { return Surface; } }
        }
    }
}
