using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// Knows whether the mouse is over a control and whether it is pressed there, and repaints the control when that changes.
    sealed class PointerState
    {
        readonly Control control;

        public bool Over { get; private set; }
        public bool Pressed { get; private set; }

        public PointerState(Control control)
        {
            this.control = control;
            control.MouseEnter += (s, e) => Set(true, Pressed);
            control.MouseLeave += (s, e) => Set(false, false);
            control.MouseDown += (s, e) => Set(Over, e.Button == MouseButtons.Left);
            control.MouseUp += (s, e) => Set(Over, false);
        }

        void Set(bool over, bool pressed)
        {
            Over = over;
            Pressed = pressed;
            control.Invalidate();
        }
    }

    /// A button without a frame: a pill that differs from the window only by its fill.
    class PillButton : Button
    {
        readonly PointerState pointer;

        public PillButton()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            pointer = new PointerState(this);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Surface);
            // The keyboard focus is shown the same way as the mouse over the button, by the fill.
            Theme.FillPill(e.Graphics, Theme.Fill(pointer.Over || (Focused && ShowFocusCues), pointer.Pressed), ClientRectangle);
            PaintContent(e.Graphics);
        }

        protected virtual void PaintContent(Graphics g)
        {
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, Theme.Text,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    /// A value shown in a pill. Active marks the moment it waits for input.
    sealed class PillField : Label
    {
        bool active;

        public bool Active
        {
            get { return active; }
            set
            {
                active = value;
                Invalidate();
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Surface);
            Theme.FillPill(e.Graphics, active ? Theme.ControlActive : Theme.Control, ClientRectangle);
            var textArea = new Rectangle(Padding.Left, 0, Width - Padding.Horizontal, Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textArea, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    /// A text box in a pill; the standard one has a frame and square corners.
    sealed class PillTextBox : Control
    {
        const int PaddingPx = 16;

        readonly TextBox box = new TextBox { BorderStyle = BorderStyle.None, BackColor = Theme.Control, ForeColor = Theme.Text };
        readonly string prompt;

        public PillTextBox(string text, string prompt)
        {
            this.prompt = prompt;
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            box.Text = text;
            box.TextChanged += (s, e) => OnTextChanged(e);
            box.HandleCreated += (s, e) => Native.SetPrompt(box.Handle, prompt);
            Controls.Add(box);
        }

        public override string Text
        {
            get { return box.Text; }
            set { box.Text = value; }
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int padding = Theme.Scaled(this, PaddingPx);
            box.SetBounds(padding, (Height - box.Height) / 2, Width - 2 * padding, box.Height);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Theme.Surface);
            Theme.FillPill(e.Graphics, Theme.Control, ClientRectangle);
        }
    }

    /// A check box in the colours of the theme; the standard one is light with a blue tick.
    sealed class ThemedCheckBox : CheckBox
    {
        const int BoxPx = 20;
        const int TextGapPx = 10;

        readonly PointerState pointer;

        public ThemedCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            pointer = new PointerState(this);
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
            var box = new Rectangle(0, (Height - side) / 2, side, side);
            e.Graphics.Clear(Theme.Surface);
            Color fill = Checked ? Theme.Accent : Theme.Fill(pointer.Over || (Focused && ShowFocusCues), pointer.Pressed);
            Theme.FillRounded(e.Graphics, fill, box, Theme.Scaled(this, Theme.CheckRadiusPx));
            if (Checked) Theme.DrawCheck(e.Graphics, box, Theme.OnAccent);
            var textArea = new Rectangle(side + gap, 0, Width - side - gap, Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textArea, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    /// A drop-down list in the colours of the theme: a pill that opens the themed menu. The standard one stays light.
    sealed class ThemedDropDown : PillButton
    {
        const int PaddingPx = 16;
        const int ArrowWidthPx = 38;
        const int MenuGapPx = 4;
        // The arrow is a small "v" drawn around the middle of its area.
        const float ArrowHalfWidthPx = 4f;
        const float ArrowHalfHeightPx = 2f;
        const float ArrowStrokePx = 1.5f;

        readonly ContextMenuStrip menu = Theme.CreateMenu();
        string picked;

        /// Gets the code of the line the user picked.
        public event Action<string> Picked;

        public ThemedDropDown(IEnumerable<string> codes, string picked, Func<string, string> nameOf)
        {
            this.picked = picked;
            Text = nameOf(picked);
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
            menu.Show(this, new Point(0, Height + Theme.Scaled(this, MenuGapPx)));
        }

        protected override void PaintContent(Graphics g)
        {
            int padding = Theme.Scaled(this, PaddingPx);
            int arrow = Theme.Scaled(this, ArrowWidthPx);
            var textArea = new Rectangle(padding, 0, Width - padding - arrow, Height);
            TextRenderer.DrawText(g, Text, Font, textArea, Theme.Text,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
            float scale = DeviceDpi / Theme.DesignDpi;
            float x = Width - arrow / 2f, y = Height / 2f;
            float dx = ArrowHalfWidthPx * scale, dy = ArrowHalfHeightPx * scale;
            Theme.DrawStroke(g, Theme.TextMuted, ArrowStrokePx * scale,
                new PointF(x - dx, y - dy), new PointF(x, y + dy), new PointF(x + dx, y - dy));
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) menu.Dispose();
            base.Dispose(disposing);
        }
    }
}
