using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// A window in the colours and the font of the theme: one column of rows, as tall as its content.
    abstract class ThemedWindow : Form
    {
        protected const int GapPx = 10;
        protected const int SectionGapPx = 22;
        protected const int RowHeightPx = 36;
        protected const int ButtonWidthPx = 110;
        protected const int ContentWidthPx = 410;
        const float FontPt = 10f;
        const float HeadingFontPt = 11f;
        const int EdgePx = 22;

        readonly bool takesFocus;
        readonly Font headingFont = new Font(Theme.UiFontName, HeadingFontPt, FontStyle.Bold);

        /// takesFocus is false only for the look check, which must not pull the keyboard away from the user's work.
        protected ThemedWindow(string title, Icon icon, bool takesFocus)
        {
            this.takesFocus = takesFocus;
            Text = title;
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
        }

        protected override bool ShowWithoutActivation { get { return !takesFocus; } }

        /// Puts the rows into the window from top to bottom.
        protected void AddRows(params Control[] rows)
        {
            var layout = new TableLayoutPanel { ColumnCount = 1, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, Padding = new Padding(EdgePx) };
            layout.Controls.AddRange(rows);
            Controls.Add(layout);
        }

        protected Label Heading(string text)
        {
            return new Label { Text = text, Font = headingFont, AutoSize = true, Margin = new Padding(0, 0, 0, GapPx) };
        }

        /// A muted explanation under a row. The height is fixed, so the window keeps its size when the text changes.
        protected static Label Hint(string text, int heightPx)
        {
            return new Label
            {
                Text = text,
                AutoSize = false,
                Size = new Size(ContentWidthPx, heightPx),
                ForeColor = Theme.TextMuted,
                Margin = new Padding(0, GapPx, 0, SectionGapPx),
            };
        }

        protected static PillButton RowButton(string text)
        {
            return new PillButton { Text = text, Size = new Size(ButtonWidthPx, RowHeightPx), Margin = Padding.Empty };
        }

        /// A row of controls side by side.
        protected static FlowLayoutPanel Row(params Control[] controls)
        {
            var row = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = Padding.Empty };
            row.Controls.AddRange(controls);
            return row;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.UseDarkTitleBar(Handle);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                headingFont.Dispose();
                Font.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
