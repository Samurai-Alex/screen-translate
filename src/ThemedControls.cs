using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// A check box in the colours of the theme; the standard one is light with a blue tick.
    sealed class ThemedCheckBox : CheckBox
    {
        const int BoxPx = 18;
        const int TextGapPx = 9;

        public ThemedCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font);
            int box = Theme.Scaled(this, BoxPx);
            return new Size(box + Theme.Scaled(this, TextGapPx) + text.Width, Math.Max(box, text.Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int side = Theme.Scaled(this, BoxPx);
            int gap = Theme.Scaled(this, TextGapPx);
            var box = new Rectangle(0, (Height - side) / 2, side - 1, side - 1);
            e.Graphics.Clear(Theme.Surface);
            using (var fill = new SolidBrush(Theme.SurfaceHover))
            using (var edge = new Pen(Focused ? Theme.Accent : Theme.Border))
            {
                e.Graphics.FillRectangle(fill, box);
                e.Graphics.DrawRectangle(edge, box);
            }
            const TextFormatFlags Centred = TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter;
            if (Checked)
                using (var bold = new Font(Font, FontStyle.Bold))
                    TextRenderer.DrawText(e.Graphics, Theme.CheckMark, bold, box, Theme.Accent, Centred);
            var textArea = new Rectangle(side + gap, 0, Width - side - gap, Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textArea, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    /// A drop-down list in the colours of the theme: a field that opens the themed menu. The standard one stays light.
    sealed class ThemedDropDown : Button
    {
        const string Arrow = "▾";
        const int PaddingPx = 12;
        const int ArrowWidthPx = 30;

        readonly ContextMenuStrip menu = Theme.CreateMenu();
        string picked;

        /// Gets the code of the line the user picked.
        public event Action<string> Picked;

        public ThemedDropDown(IEnumerable<string> codes, string picked, Func<string, string> nameOf)
        {
            this.picked = picked;
            // Not drawn by Windows, but read by screen readers.
            Text = nameOf(picked);
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            foreach (string code in codes)
            {
                var item = new ToolStripMenuItem(nameOf(code)) { Tag = code, Checked = code == picked };
                item.Click += (s, e) => Pick((string)item.Tag);
                menu.Items.Add(item);
            }
        }

        void Pick(string code)
        {
            if (code == picked) return;
            picked = code;
            foreach (ToolStripMenuItem item in menu.Items)
            {
                item.Checked = (string)item.Tag == code;
                if (item.Checked) Text = item.Text;
            }
            if (Picked != null) Picked(code);
        }

        protected override void OnClick(EventArgs e)
        {
            base.OnClick(e);
            menu.MinimumSize = new Size(Width, 0);
            menu.Show(this, new Point(0, Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int padding = Theme.Scaled(this, PaddingPx);
            int arrow = Theme.Scaled(this, ArrowWidthPx);
            e.Graphics.Clear(Theme.SurfaceHover);
            using (var edge = new Pen(Focused ? Theme.Accent : Theme.Border))
                e.Graphics.DrawRectangle(edge, 0, 0, Width - 1, Height - 1);
            var textArea = new Rectangle(padding, 0, Width - padding - arrow, Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textArea, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            var arrowArea = new Rectangle(Width - arrow, 0, arrow, Height);
            TextRenderer.DrawText(e.Graphics, Arrow, Font, arrowArea, Theme.TextMuted,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }
}
