using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// The names of triggers as the user reads them.
    static class TriggerNames
    {
        const int FirstDigit = 0x30, LastDigit = 0x39, FirstLetter = 0x41, LastLetter = 0x5A;

        public static string Describe(Trigger trigger)
        {
            switch (trigger.Button)
            {
                case TriggerButton.Back: return Texts.TriggerBack;
                case TriggerButton.Forward: return Texts.TriggerForward;
                case TriggerButton.Middle: return Texts.TriggerMiddle;
                default: return Describe(trigger.Modifiers, trigger.Key == 0 ? null : KeyName(trigger.Key));
            }
        }

        /// "Ctrl + Alt + Q"; lastPart is the key name, or a placeholder while the keys are still being pressed.
        public static string Describe(KeyModifiers modifiers, string lastPart)
        {
            var parts = new List<string>();
            foreach (KeyModifiers one in Trigger.AllModifiers)
                if ((modifiers & one) != 0) parts.Add(one.ToString());
            if (lastPart != null) parts.Add(lastPart);
            return string.Join(Texts.KeyJoin, parts);
        }

        static string KeyName(int key)
        {
            // Windows names a letter key by the current keyboard layout ("Й" for Q); the code itself is the Latin letter.
            bool plain = (key >= FirstDigit && key <= LastDigit) || (key >= FirstLetter && key <= LastLetter);
            if (plain) return ((char)key).ToString();
            return Native.KeyName(key) ?? string.Format(Texts.KeyFallbackFormat, key);
        }
    }

    /// A check box in the colours of the theme; the standard one is light with a blue tick.
    sealed class ThemedCheckBox : CheckBox
    {
        const int BoxPx = 18;
        const int TextGapPx = 9;
        const float DesignDpi = 96f;

        public ThemedCheckBox()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
        }

        int Scaled(int designPx)
        {
            return (int)Math.Round(designPx * DeviceDpi / DesignDpi);
        }

        public override Size GetPreferredSize(Size proposedSize)
        {
            Size text = TextRenderer.MeasureText(Text, Font);
            return new Size(Scaled(BoxPx) + Scaled(TextGapPx) + text.Width, Math.Max(Scaled(BoxPx), text.Height));
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            int side = Scaled(BoxPx);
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
            var textArea = new Rectangle(side + Scaled(TextGapPx), 0, Width - side - Scaled(TextGapPx), Height);
            TextRenderer.DrawText(e.Graphics, Text, Font, textArea, Theme.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    /// The settings: what to hold for a selection, and the start with Windows. Every change applies at once.
    sealed class SettingsWindow : Form, IMessageFilter
    {
        const float FontPt = 10f;
        const float HeadingFontPt = 11f;
        const float DesignDpi = 96f;
        const int EdgePx = 22;
        const int GapPx = 10;
        const int SectionGapPx = 22;
        const int ValueWidthPx = 290;
        const int RowHeightPx = 36;
        const int ButtonWidthPx = 110;
        const int ValuePaddingPx = 12;
        // Two lines of the hint, so the window keeps its size when the hint changes.
        const int HintHeightPx = 40;
        const int XButtonMask = 0xFFFF;

        readonly bool takesFocus;
        readonly Label value = new Label();
        readonly Label hint = new Label();
        readonly Button change = new Button();
        readonly Font headingFont = new Font(Theme.FontName, HeadingFontPt, FontStyle.Bold);

        Trigger trigger;
        bool capturing;
        KeyModifiers capturedModifiers;

        public event Action<Trigger> TriggerChosen;
        public event Action<bool> AutostartChanged;

        /// takesFocus is false only for the look check, which must not pull the keyboard away from the user's work.
        public SettingsWindow(Trigger trigger, bool autostart, Icon icon, bool takesFocus)
        {
            this.trigger = trigger;
            this.takesFocus = takesFocus;

            Text = Texts.SettingsTitle;
            Icon = icon;
            Font = new Font(Theme.FontName, FontPt);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(DesignDpi, DesignDpi);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            var heading = new Label { Text = Texts.SettingsTriggerHeading, Font = headingFont, AutoSize = true, Margin = new Padding(0, 0, 0, GapPx) };

            value.AutoSize = false;
            value.Size = new Size(ValueWidthPx, RowHeightPx);
            value.TextAlign = ContentAlignment.MiddleLeft;
            value.Padding = new Padding(ValuePaddingPx, 0, ValuePaddingPx, 0);
            value.BackColor = Theme.SurfaceHover;
            value.AutoEllipsis = true;
            value.Margin = new Padding(0, 0, GapPx, 0);
            value.Paint += (s, e) =>
            {
                using (var pen = new Pen(capturing ? Theme.Accent : Theme.Border))
                    e.Graphics.DrawRectangle(pen, 0, 0, value.Width - 1, value.Height - 1);
            };

            StyleButton(change);
            change.Click += (s, e) => { if (capturing) StopCapture(); else StartCapture(); };

            var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
            row.Controls.Add(value);
            row.Controls.Add(change);

            hint.AutoSize = false;
            hint.Size = new Size(ValueWidthPx + GapPx + ButtonWidthPx, HintHeightPx);
            hint.ForeColor = Theme.TextMuted;
            hint.Margin = new Padding(0, GapPx, 0, SectionGapPx);

            var startWithWindows = new ThemedCheckBox
            {
                Text = Texts.SettingsAutostart,
                Checked = autostart,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, SectionGapPx),
            };
            startWithWindows.CheckedChanged += (s, e) => { if (AutostartChanged != null) AutostartChanged(startWithWindows.Checked); };

            var done = new Button { Text = Texts.SettingsDone, Anchor = AnchorStyles.Right };
            StyleButton(done);
            done.Click += (s, e) => Close();

            var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(EdgePx) };
            foreach (Control control in new Control[] { heading, row, hint, startWithWindows, done }) layout.Controls.Add(control);
            Controls.Add(layout);

            ShowTrigger();
            Application.AddMessageFilter(this);
        }

        protected override bool ShowWithoutActivation { get { return !takesFocus; } }

        static void StyleButton(Button button)
        {
            button.Size = new Size(ButtonWidthPx, RowHeightPx);
            button.Margin = Padding.Empty;
            button.FlatStyle = FlatStyle.Flat;
            button.BackColor = Theme.Surface;
            button.FlatAppearance.BorderColor = Theme.Border;
            button.FlatAppearance.MouseOverBackColor = Theme.SurfaceHover;
            button.FlatAppearance.MouseDownBackColor = Theme.Border;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.UseDarkTitleBar(Handle);
        }

        void ShowTrigger()
        {
            value.Text = TriggerNames.Describe(trigger);
            hint.Text = trigger.IsMouse ? Texts.SettingsHowMouse : trigger.Key != 0 ? Texts.SettingsHowKey : Texts.SettingsHowModifiers;
            change.Text = Texts.SettingsChange;
            value.Invalidate();
        }

        void StartCapture()
        {
            capturing = true;
            capturedModifiers = KeyModifiers.None;
            change.Text = Texts.SettingsCancelChange;
            ShowCapture(Texts.CaptureHint);
        }

        void ShowCapture(string hintText)
        {
            value.Text = capturedModifiers == KeyModifiers.None
                ? Texts.CapturePrompt
                : TriggerNames.Describe(capturedModifiers, Texts.CaptureMore);
            hint.Text = hintText;
            value.Invalidate();
        }

        void StopCapture()
        {
            capturing = false;
            ShowTrigger();
        }

        void Choose(Trigger chosen)
        {
            trigger = chosen;
            StopCapture();
            if (TriggerChosen != null) TriggerChosen(chosen);
        }

        /// While a new trigger is being picked, keys and the extra mouse buttons are read here,
        /// before the buttons of the window could react to them.
        public bool PreFilterMessage(ref Message m)
        {
            if (!capturing) return false;
            Control target = FromChildHandle(m.HWnd);
            if (target == null || target.FindForm() != this) return false;
            switch (m.Msg)
            {
                case Native.WM_KEYDOWN:
                case Native.WM_SYSKEYDOWN:
                    CaptureKeyDown((int)m.WParam.ToInt64());
                    return true;
                case Native.WM_KEYUP:
                case Native.WM_SYSKEYUP:
                    CaptureKeyUp();
                    return true;
                case Native.WM_MBUTTONDOWN:
                    Choose(new Trigger(TriggerButton.Middle));
                    return true;
                case Native.WM_XBUTTONDOWN:
                    var side = new Trigger((TriggerButton)((m.WParam.ToInt64() >> Native.HighWordShift) & XButtonMask));
                    if (side.IsMouse && side.IsValid) Choose(side);
                    return true;
                default:
                    return false;
            }
        }

        void CaptureKeyDown(int key)
        {
            if (key == VirtualKeys.Escape)
            {
                StopCapture();
                return;
            }
            KeyModifiers modifier = VirtualKeys.ModifierOf(key);
            if (modifier != KeyModifiers.None)
            {
                capturedModifiers |= modifier;
                ShowCapture(Texts.CaptureHint);
                return;
            }
            var chosen = new Trigger(key, capturedModifiers);
            if (chosen.IsValid) Choose(chosen);
            else ShowCapture(Texts.CaptureKeyNotAllowed);
        }

        /// Releasing the keys without an ordinary key means "these modifiers alone".
        void CaptureKeyUp()
        {
            if (capturedModifiers == KeyModifiers.None) return;
            var chosen = new Trigger(0, capturedModifiers);
            capturedModifiers = KeyModifiers.None;
            if (chosen.IsValid) Choose(chosen);
            else ShowCapture(Texts.CaptureNeedsMore);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (capturing) StopCapture();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                Application.RemoveMessageFilter(this);
                headingFont.Dispose();
                Font.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
