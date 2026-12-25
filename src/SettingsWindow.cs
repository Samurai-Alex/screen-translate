using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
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

    /// The settings: what to hold for a selection, the languages, and the start with Windows. Every change applies at once.
    sealed class SettingsWindow : Form, IMessageFilter
    {
        const float FontPt = 10f;
        const float HeadingFontPt = 11f;
        const int EdgePx = 22;
        const int GapPx = 10;
        const int SectionGapPx = 22;
        const int ValueWidthPx = 290;
        const int RowHeightPx = 36;
        const int ButtonWidthPx = 110;
        const int ContentWidthPx = ValueWidthPx + GapPx + ButtonWidthPx;
        const int LanguageArrowWidthPx = 30;
        const int LanguageWidthPx = (ContentWidthPx - LanguageArrowWidthPx) / 2;
        const int ValuePaddingPx = 16;
        // Two lines of the hint, so the window keeps its size when the hint changes.
        const int HintHeightPx = 40;
        const int XButtonMask = 0xFFFF;

        readonly Settings settings;
        readonly bool takesFocus;
        readonly PillField value = new PillField();
        readonly Label hint = new Label();
        readonly PillButton change = RowButton();
        readonly Font headingFont = new Font(Theme.UiFontName, HeadingFontPt, FontStyle.Bold);

        bool capturing;
        KeyModifiers capturedModifiers;

        /// Raised after the window has changed something in the settings it was given.
        public event Action Changed;

        /// recognizerTags: the languages Windows can read, as Windows names them.
        /// takesFocus is false only for the look check, which must not pull the keyboard away from the user's work.
        public SettingsWindow(Settings settings, IReadOnlyList<string> recognizerTags, Icon icon, bool takesFocus)
        {
            this.settings = settings;
            this.takesFocus = takesFocus;

            Text = Texts.SettingsTitle;
            Icon = icon;
            Font = new Font(Theme.UiFontName, FontPt);
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(Theme.DesignDpi, Theme.DesignDpi);
            AutoScaleMode = AutoScaleMode.Dpi;
            AutoSize = true;
            AutoSizeMode = AutoSizeMode.GrowAndShrink;

            Label heading = Heading(Texts.SettingsTriggerHeading);

            value.AutoSize = false;
            value.Size = new Size(ValueWidthPx, RowHeightPx);
            value.TextAlign = ContentAlignment.MiddleLeft;
            value.Padding = new Padding(ValuePaddingPx, 0, ValuePaddingPx, 0);
            value.Margin = new Padding(0, 0, GapPx, 0);

            change.Click += (s, e) => { if (capturing) StopCapture(); else StartCapture(); };

            var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
            row.Controls.Add(value);
            row.Controls.Add(change);

            StyleHint(hint);

            var installed = recognizerTags.Select(Languages.CodeOf).ToList();
            var source = new ThemedDropDown(Languages.SourceChoices(recognizerTags, settings.Source), settings.Source,
                code => installed.Contains(code) ? Languages.NameOf(code) : string.Format(Texts.LanguageNotInstalledFormat, Languages.NameOf(code)));
            source.Picked += code => { settings.Source = code; RaiseChanged(); };
            var target = new ThemedDropDown(Languages.Targets, settings.Target, Languages.NameOf);
            target.Picked += code => { settings.Target = code; RaiseChanged(); };
            var arrow = new Label
            {
                Text = Texts.LanguageArrow,
                AutoSize = false,
                Size = new Size(LanguageArrowWidthPx, RowHeightPx),
                TextAlign = ContentAlignment.MiddleCenter,
                ForeColor = Theme.TextMuted,
                Margin = Padding.Empty,
            };
            var languageRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
            foreach (ThemedDropDown list in new[] { source, target })
            {
                list.Size = new Size(LanguageWidthPx, RowHeightPx);
                list.Margin = Padding.Empty;
            }
            languageRow.Controls.AddRange(new Control[] { source, arrow, target });
            var languageHint = new Label { Text = Texts.SettingsLanguagesHint };
            StyleHint(languageHint);

            var pauseInFullscreen = new ThemedCheckBox
            {
                Text = Texts.SettingsPauseFullscreen,
                Checked = settings.PauseInFullscreen,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, GapPx),
            };
            pauseInFullscreen.CheckedChanged += (s, e) =>
            {
                settings.PauseInFullscreen = pauseInFullscreen.Checked;
                RaiseChanged();
            };
            var pausedApps = new PillTextBox(settings.PausedApps, Texts.SettingsPausedAppsPrompt)
            {
                Size = new Size(ContentWidthPx, RowHeightPx),
                Margin = Padding.Empty,
            };
            pausedApps.TextChanged += (s, e) =>
            {
                settings.PausedApps = pausedApps.Text;
                RaiseChanged();
            };
            var pausedAppsHint = new Label { Text = Texts.SettingsPausedAppsHint };
            StyleHint(pausedAppsHint);

            var startWithWindows = new ThemedCheckBox
            {
                Text = Texts.SettingsAutostart,
                Checked = settings.Autostart,
                AutoSize = true,
                Margin = new Padding(0, 0, 0, SectionGapPx),
            };
            startWithWindows.CheckedChanged += (s, e) =>
            {
                settings.Autostart = startWithWindows.Checked;
                RaiseChanged();
            };

            PillButton done = RowButton();
            done.Text = Texts.SettingsDone;
            done.Anchor = AnchorStyles.Right;
            done.Click += (s, e) => Close();

            var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(EdgePx) };
            foreach (Control control in new Control[]
            {
                heading, row, hint,
                Heading(Texts.SettingsLanguagesHeading), languageRow, languageHint,
                Heading(Texts.SettingsPauseHeading), pauseInFullscreen, pausedApps, pausedAppsHint,
                startWithWindows, done,
            }) layout.Controls.Add(control);
            Controls.Add(layout);

            ShowTrigger();
            Application.AddMessageFilter(this);
        }

        protected override bool ShowWithoutActivation { get { return !takesFocus; } }

        Label Heading(string text)
        {
            return new Label { Text = text, Font = headingFont, AutoSize = true, Margin = new Padding(0, 0, 0, GapPx) };
        }

        static void StyleHint(Label label)
        {
            label.AutoSize = false;
            label.Size = new Size(ContentWidthPx, HintHeightPx);
            label.ForeColor = Theme.TextMuted;
            label.Margin = new Padding(0, GapPx, 0, SectionGapPx);
        }

        void RaiseChanged()
        {
            if (Changed != null) Changed();
        }

        static PillButton RowButton()
        {
            return new PillButton { Size = new Size(ButtonWidthPx, RowHeightPx), Margin = Padding.Empty };
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.UseDarkTitleBar(Handle);
        }

        void ShowTrigger()
        {
            Trigger trigger = settings.Trigger;
            value.Text = TriggerNames.Describe(trigger);
            hint.Text = trigger.IsMouse ? Texts.SettingsHowMouse : trigger.Key != 0 ? Texts.SettingsHowKey : Texts.SettingsHowModifiers;
            change.Text = Texts.SettingsChange;
            value.Active = false;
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
            value.Active = true;
        }

        void StopCapture()
        {
            capturing = false;
            ShowTrigger();
        }

        void Choose(Trigger chosen)
        {
            settings.Trigger = chosen;
            StopCapture();
            RaiseChanged();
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
