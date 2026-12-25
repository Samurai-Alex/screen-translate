using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate
{
    public sealed class LayoutInput
    {
        public string Text;
        public RectangleF Box;
        public float FontPx;
        /// The original took several lines, so the translation wraps inside the same width.
        public bool Wrapped;
        public BlockColors Colors;
        public bool Bold;
        public bool Monospace;
        /// Not a translation but a line that is left as it is on the screen. It keeps its size and has no text;
        /// it only moves when a neighbour that grew needs its place.
        public bool Untouched;
    }

    public sealed class PlacedBlock
    {
        public int SourceIndex;
        public LayoutInput Source;
        public string Text;
        public RectangleF Rect;
        public RectangleF SourceBox;
        public float FontPx;
    }

    public sealed class LayoutResult
    {
        public List<PlacedBlock> Blocks;
        public SizeF Size;
    }

    /// The size of the block's text in its own font (bold, monospaced) at the given size and wrap width.
    public delegate SizeF MeasureText(LayoutInput block, float fontPx, float maxWidth);

    /// Places each translated block over its original. Russian is usually longer, so a block first
    /// gets a slightly smaller font; if that is not enough, a label moves its right-hand neighbours
    /// and a paragraph grows downwards and moves what is below it.
    public static class OverlayLayout
    {
        public const float MinFontPx = 11f;
        public const float MaxFontPx = 48f;
        public const float MinWidthPx = 180f;
        public const float MaxShrink = 0.8f;

        const float FontShrinkStep = 0.92f;
        // The text may be taller than the box of the original letters by less than one more line.
        const float HeightSlackPerFont = 0.9f;
        const float BlockGapPx = 4f;

        public static LayoutResult Arrange(float width, float height, IReadOnlyList<LayoutInput> blocks, MeasureText measure, float dpiScale)
        {
            float gap = BlockGapPx * dpiScale;
            var placed = blocks.Select((block, index) => Fit(block, index, blocks, width, gap, measure, dpiScale)).ToList();

            foreach (var block in placed.OrderBy(b => b.SourceBox.Left))
            {
                foreach (var left in placed.Where(o => o.SourceBox.Left < block.SourceBox.Left && SameRow(o.SourceBox, block.SourceBox)))
                    if (left.Rect.Right + gap > block.Rect.Left) block.Rect.X = left.Rect.Right + gap;
            }
            foreach (var block in placed.OrderBy(b => b.SourceBox.Top))
            {
                foreach (var above in placed.Where(o => o.SourceBox.Top < block.SourceBox.Top && !SameRow(o.SourceBox, block.SourceBox)))
                {
                    bool sameColumn = above.Rect.Left < block.Rect.Right && above.Rect.Right > block.Rect.Left;
                    if (sameColumn && above.Rect.Bottom + gap > block.Rect.Top) block.Rect.Y = above.Rect.Bottom + gap;
                }
            }

            return new LayoutResult
            {
                Blocks = placed.OrderBy(b => b.SourceBox.Top).ToList(),
                Size = new SizeF(Math.Max(width, placed.Max(b => b.Rect.Right)), Math.Max(height, placed.Max(b => b.Rect.Bottom))),
            };
        }

        static PlacedBlock Fit(LayoutInput block, int index, IReadOnlyList<LayoutInput> all, float width, float gap, MeasureText measure, float dpiScale)
        {
            RectangleF box = block.Box;
            if (block.Untouched) return new PlacedBlock { SourceIndex = index, Source = block, Text = block.Text, Rect = box, SourceBox = box, FontPx = block.FontPx };
            float x = Math.Max(0, box.Left);
            float toEdge = Math.Max(width - x, box.Width);
            float toNeighbour = toEdge;
            foreach (var other in all.Where(o => o != block && SameRow(o.Box, box) && o.Box.Left >= box.Right))
                toNeighbour = Math.Min(toNeighbour, Math.Max(other.Box.Left - gap - x, box.Width));
            float room = block.Wrapped ? box.Width : toNeighbour;

            float minFont = MinFontPx * dpiScale;
            float font = Math.Min(MaxFontPx * dpiScale, Math.Max(minFont, block.FontPx));
            float smallest = Math.Max(minFont, font * MaxShrink);
            SizeF size = measure(block, font, room);
            while (TooTall(size, box, font) && font > smallest)
            {
                font = Math.Max(smallest, font * FontShrinkStep);
                size = measure(block, font, room);
            }
            // A label that still does not fit runs on to the window edge and moves its neighbours.
            if (!block.Wrapped && TooTall(size, box, font)) size = measure(block, font, toEdge);

            float y = Math.Max(0, box.Top + (box.Height - size.Height) / 2);
            return new PlacedBlock { SourceIndex = index, Source = block, Text = block.Text, Rect = new RectangleF(new PointF(x, y), size), SourceBox = box, FontPx = font };
        }

        static bool TooTall(SizeF size, RectangleF box, float font)
        {
            return size.Height > box.Height + font * HeightSlackPerFont;
        }

        static bool SameRow(RectangleF a, RectangleF b)
        {
            return a.Top < b.Bottom && a.Bottom > b.Top;
        }
    }
}
