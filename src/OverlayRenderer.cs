using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Text;
using System.Linq;

namespace ScreenTranslate
{
    /// Everything the result window shows: the screenshot under it and the translated blocks.
    sealed class OverlayContent : IDisposable
    {
        public Rectangle Bounds;
        public Bitmap Background;
        public List<PlacedBlock> Blocks;
        public string Original;
        public string Translation;
        /// The translation of each block, in the order the blocks were read.
        public string[] Translations;
        public long OcrMs;
        public long TranslateMs;

        /// An area where no text was found.
        public static OverlayContent Empty(Rectangle bounds)
        {
            return new OverlayContent { Bounds = bounds, Blocks = new List<PlacedBlock>(), Original = "", Translation = "", Translations = new string[0] };
        }

        /// The same translation for a window that shows the live screen under the blocks, not a screenshot.
        public OverlayContent WithoutBackground()
        {
            return new OverlayContent { Bounds = Bounds, Blocks = Blocks, Original = Original, Translation = Translation, Translations = Translations };
        }

        public void Dispose()
        {
            if (Background != null) Background.Dispose();
        }
    }

    static class OverlayRenderer
    {
        const float BlockPaddingPx = 3f;
        const float CornerRadiusPx = 4f;
        const float MeasureSlackPx = 1f;
        const float UnlimitedHeight = 100000f;

        static readonly StringFormat Format = new StringFormat(StringFormat.GenericTypographic);
        static readonly Bitmap MeasureSurface = new Bitmap(1, 1);
        static readonly Graphics MeasureGraphics = Graphics.FromImage(MeasureSurface);

        public static SizeF Measure(LayoutInput block, float fontPx, float maxWidth)
        {
            using (var font = CreateFont(block, fontPx))
            {
                lock (MeasureGraphics)
                {
                    MeasureGraphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                    SizeF size = MeasureGraphics.MeasureString(block.Text, font, new SizeF(maxWidth, UnlimitedHeight), Format);
                    return new SizeF((float)Math.Ceiling(size.Width), (float)Math.Ceiling(size.Height));
                }
            }
        }

        public static void Draw(Graphics g, OverlayContent content)
        {
            g.DrawImageUnscaled(content.Background, 0, 0);
            DrawBlocks(g, content.Blocks, content.Background);
            DrawFrame(g, content.Bounds.Size);
        }

        public static void DrawFrame(Graphics g, Size size)
        {
            using (var pen = new Pen(Theme.Accent))
                g.DrawRectangle(pen, 0, 0, size.Width - 1, size.Height - 1);
        }

        /// screenshot: the picture an untouched line is taken from when a neighbour has moved it. Without a screenshot
        /// such lines are not drawn: the live screen under the window shows them.
        public static void DrawBlocks(Graphics g, List<PlacedBlock> blocks, Bitmap screenshot = null)
        {
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            var translated = blocks.Where(b => !b.Source.Untouched).ToList();
            var moved = blocks.Where(b => b.Source.Untouched && screenshot != null && b.Rect.Location != b.SourceBox.Location).ToList();

            // All fills first, so a block that grew never paints over its neighbour's text.
            foreach (var block in translated)
            {
                FillRounded(g, block.Source.Colors.Background, block.SourceBox);
                FillRounded(g, block.Source.Colors.Background, block.Rect);
            }
            foreach (var block in moved) FillRounded(g, block.Source.Colors.Background, block.SourceBox);
            foreach (var block in moved)
            {
                // Whole pixels at both ends, or the copied letters would blur.
                Rectangle from = Rectangle.Round(RectangleF.Inflate(block.SourceBox, BlockPaddingPx, BlockPaddingPx));
                from.Intersect(new Rectangle(Point.Empty, screenshot.Size));
                var to = from;
                to.Offset((int)Math.Round(block.Rect.X - block.SourceBox.X), (int)Math.Round(block.Rect.Y - block.SourceBox.Y));
                g.DrawImage(screenshot, to, from, GraphicsUnit.Pixel);
            }
            foreach (var block in translated)
            {
                using (var font = CreateFont(block.Source, block.FontPx))
                using (var brush = new SolidBrush(block.Source.Colors.Foreground))
                {
                    var area = new RectangleF(block.Rect.X, block.Rect.Y, block.Rect.Width + MeasureSlackPx, block.Rect.Height + MeasureSlackPx);
                    g.DrawString(block.Text, font, brush, area, Format);
                }
            }
        }

        /// The nearest system font to the original: bold when it was bold, monospaced when it was.
        static Font CreateFont(LayoutInput block, float fontPx)
        {
            return new Font(block.Monospace ? Theme.MonospaceFontName : Theme.PageFontName, fontPx,
                block.Bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        }

        static void FillRounded(Graphics g, Color color, RectangleF rect)
        {
            rect.Inflate(BlockPaddingPx, BlockPaddingPx);
            Theme.FillRounded(g, color, rect, CornerRadiusPx);
        }
    }
}
