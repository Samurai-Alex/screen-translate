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
        public float LineHeight;
    }

    public sealed class PlacedBlock
    {
        public int SourceIndex;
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

    public delegate SizeF MeasureText(string text, float fontPx, float maxWidth);

    /// Places each translated block over its original: same place and size when it fits,
    /// a smaller font when it does not, and further growth downwards at the minimum font.
    public static class OverlayLayout
    {
        public const float MinFontPx = 12f;
        public const float MaxFontPx = 48f;
        public const float MinWidthPx = 180f;
        public const float FontPerLineHeight = 1.0f;

        const float FontShrinkStep = 0.92f;
        // A drawn line is taller than the recognised letters, and Russian runs a little longer.
        const float HeightTolerance = 1.6f;
        const float BlockGapPx = 4f;

        public static LayoutResult Arrange(float width, float height, IReadOnlyList<LayoutInput> blocks, MeasureText measure, float dpiScale)
        {
            float minFont = MinFontPx * dpiScale, maxFont = MaxFontPx * dpiScale, gap = BlockGapPx * dpiScale;
            var placed = new List<PlacedBlock>();
            float right = width, bottom = height;

            foreach (int index in Enumerable.Range(0, blocks.Count).OrderBy(i => blocks[i].Box.Top))
            {
                var block = blocks[index];
                RectangleF box = block.Box;
                float x = Math.Max(0, box.Left);
                float rightLimit = width;
                foreach (var other in blocks)
                {
                    bool sameRow = other.Box.Top < box.Bottom && other.Box.Bottom > box.Top;
                    if (other != block && sameRow && other.Box.Left >= box.Right)
                        rightLimit = Math.Min(rightLimit, other.Box.Left - gap);
                }
                float available = Math.Max(rightLimit - x, box.Width);

                float font = Math.Min(maxFont, Math.Max(minFont, block.LineHeight * FontPerLineHeight));
                SizeF size = measure(block.Text, font, available);
                while (size.Height > box.Height * HeightTolerance && font > minFont)
                {
                    font = Math.Max(minFont, font * FontShrinkStep);
                    size = measure(block.Text, font, available);
                }

                float y = Math.Max(0, box.Top + (box.Height - size.Height) / 2);
                foreach (var above in placed)
                {
                    bool sameColumn = above.Rect.Left < x + size.Width && above.Rect.Right > x;
                    if (sameColumn && above.Rect.Bottom + gap > y) y = above.Rect.Bottom + gap;
                }

                var rect = new RectangleF(x, y, size.Width, size.Height);
                placed.Add(new PlacedBlock { SourceIndex = index, Text = block.Text, Rect = rect, SourceBox = box, FontPx = font });
                right = Math.Max(right, rect.Right);
                bottom = Math.Max(bottom, rect.Bottom);
            }
            return new LayoutResult { Blocks = placed, Size = new SizeF(right, bottom) };
        }
    }
}
