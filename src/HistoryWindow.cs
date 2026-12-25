using System;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// The rows of the history: the translation, the original under it and the time. No frame, a dark scroll bar.
    sealed class HistoryList : ListBox
    {
        const int RowPx = 58;
        const int PaddingPx = 14;
        const int LineGapPx = 3;
        const int TimeWidthPx = 54;
        const int RowRadiusPx = 12;
        const int NoRow = -1;

        int hovered = NoRow;

        /// Gets the entry of the row that was clicked or chosen with Enter.
        public event Action<HistoryEntry> Chosen;

        public HistoryList()
        {
            DrawMode = DrawMode.OwnerDrawFixed;
            BorderStyle = BorderStyle.None;
            IntegralHeight = false;
            BackColor = Theme.Surface;
            ForeColor = Theme.Text;
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            ItemHeight = Theme.Scaled(this, RowPx);
            Native.UseDarkScrollBars(Handle);
        }

        void Hover(int row)
        {
            if (row == hovered) return;
            foreach (int changed in new[] { hovered, row })
                if (changed >= 0 && changed < Items.Count) Invalidate(GetItemRectangle(changed));
            hovered = row;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            Hover(IndexFromPoint(e.Location));
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            Hover(NoRow);
        }

        protected override void OnMouseClick(MouseEventArgs e)
        {
            base.OnMouseClick(e);
            if (e.Button == MouseButtons.Left) Choose(IndexFromPoint(e.Location));
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Enter) Choose(SelectedIndex);
        }

        void Choose(int row)
        {
            if (row >= 0 && row < Items.Count && Chosen != null) Chosen((HistoryEntry)Items[row]);
        }

        protected override void OnDrawItem(DrawItemEventArgs e)
        {
            if (e.Index < 0) return;
            var entry = (HistoryEntry)Items[e.Index];
            Rectangle row = e.Bounds;
            using (var back = new SolidBrush(Theme.Surface)) e.Graphics.FillRectangle(back, row);
            // The keyboard selection is shown the same way as the mouse over a row, by the fill.
            bool marked = e.Index == hovered || (Focused && ShowFocusCues && e.Index == SelectedIndex);
            if (marked) Theme.FillRounded(e.Graphics, Theme.Control, row, Theme.Scaled(this, RowRadiusPx));

            int padding = Theme.Scaled(this, PaddingPx);
            int timeWidth = Theme.Scaled(this, TimeWidthPx);
            int lineHeight = Font.Height;
            int top = row.Top + (row.Height - 2 * lineHeight - Theme.Scaled(this, LineGapPx)) / 2;
            int textWidth = row.Width - 2 * padding - timeWidth;
            const TextFormatFlags OneLine = TextFormatFlags.Left | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix | TextFormatFlags.SingleLine;
            TextRenderer.DrawText(e.Graphics, HistoryStore.OneLine(entry.Translation), Font,
                new Rectangle(row.Left + padding, top, textWidth, lineHeight), Theme.Text, OneLine);
            TextRenderer.DrawText(e.Graphics, HistoryStore.OneLine(entry.Original), Font,
                new Rectangle(row.Left + padding, row.Bottom - (top - row.Top) - lineHeight, textWidth, lineHeight), Theme.TextMuted, OneLine);
            TextRenderer.DrawText(e.Graphics, HistoryStore.ShortTime(entry, DateTime.Now), Font,
                new Rectangle(row.Right - padding - timeWidth, top, timeWidth, lineHeight), Theme.TextMuted,
                TextFormatFlags.Right | TextFormatFlags.SingleLine);
        }
    }

    /// The last translations; a click on one copies it.
    sealed class HistoryWindow : ThemedWindow
    {
        const int ListHeightPx = 348;
        const int HintHeightPx = 40;
        const int CopiedNoteMs = 1500;

        readonly HistoryStore store;
        readonly HistoryList list = new HistoryList { Dock = DockStyle.Fill };
        readonly Label empty = new Label { Text = Texts.HistoryEmpty, Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleCenter, ForeColor = Theme.TextMuted };
        readonly Label hint = Hint(Texts.HistoryHint, HintHeightPx);
        readonly Timer noteTimer = new Timer { Interval = CopiedNoteMs };

        /// Raised after the user has emptied the history.
        public event Action Cleared;

        public HistoryWindow(HistoryStore store, Icon icon, bool takesFocus) : base(Texts.HistoryTitle, icon, takesFocus)
        {
            this.store = store;
            list.Chosen += Copy;
            noteTimer.Tick += (s, e) => ShowNote(Texts.HistoryHint);

            var content = new Panel { Size = new Size(ContentWidthPx, ListHeightPx), Margin = Padding.Empty };
            content.Controls.Add(list);
            content.Controls.Add(empty);

            PillButton clear = RowButton(Texts.HistoryClear);
            clear.Margin = new Padding(0, 0, GapPx, 0);
            clear.Click += (s, e) =>
            {
                store.Clear();
                Reload();
                if (Cleared != null) Cleared();
            };
            PillButton close = RowButton(Texts.MenuClose);
            close.Click += (s, e) => Close();
            FlowLayoutPanel buttons = Row(clear, close);
            buttons.Anchor = AnchorStyles.Right;

            AddRows(content, hint, buttons);
            Reload();
        }

        /// Shows the entries of the store as they are now.
        public void Reload()
        {
            list.BeginUpdate();
            list.Items.Clear();
            foreach (HistoryEntry entry in store.Entries) list.Items.Add(entry);
            list.EndUpdate();
            list.Visible = store.Entries.Count > 0;
            empty.Visible = !list.Visible;
        }

        void Copy(HistoryEntry entry)
        {
            Clipboard.SetText(entry.Translation);
            ShowNote(Texts.Copied);
            noteTimer.Start();
        }

        void ShowNote(string text)
        {
            noteTimer.Stop();
            hint.Text = text;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) noteTimer.Dispose();
            base.Dispose(disposing);
        }
    }
}
