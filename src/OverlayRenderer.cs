using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;

namespace ScreenTranslate
{
    /// Everything the result window shows: the screenshot under it and the translated blocks.
    sealed class OverlayContent : IDisposable
    {
        public Rectangle Bounds;
        public Bitmap Background;
        public List<PlacedBlock> Blocks;
        public BlockColors[] Colors;
        public string Original;
        public string Translation;
        public long OcrMs;
        public long TranslateMs;

        public void Dispose()
        {
            Background.Dispose();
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

        public static SizeF Measure(string text, float fontPx, float maxWidth)
        {
            using (var font = CreateFont(fontPx))
            {
                lock (MeasureGraphics)
                {
                    MeasureGraphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
                    SizeF size = MeasureGraphics.MeasureString(text, font, new SizeF(maxWidth, UnlimitedHeight), Format);
                    return new SizeF((float)Math.Ceiling(size.Width), (float)Math.Ceiling(size.Height));
                }
            }
        }

        public static void Draw(Graphics g, OverlayContent content)
        {
            g.DrawImageUnscaled(content.Background, 0, 0);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;

            // All fills first, so a block that grew never paints over its neighbour's text.
            foreach (var block in content.Blocks)
            {
                using (var brush = new SolidBrush(content.Colors[block.SourceIndex].Background))
                {
                    FillRounded(g, brush, block.SourceBox);
                    FillRounded(g, brush, block.Rect);
                }
            }
            foreach (var block in content.Blocks)
            {
                using (var font = CreateFont(block.FontPx))
                using (var brush = new SolidBrush(content.Colors[block.SourceIndex].Foreground))
                {
                    var area = new RectangleF(block.Rect.X, block.Rect.Y, block.Rect.Width + MeasureSlackPx, block.Rect.Height + MeasureSlackPx);
                    g.DrawString(block.Text, font, brush, area, Format);
                }
            }
            using (var pen = new Pen(Theme.Accent))
                g.DrawRectangle(pen, 0, 0, content.Bounds.Width - 1, content.Bounds.Height - 1);
        }

        static Font CreateFont(float fontPx)
        {
            return new Font(Theme.FontName, fontPx, GraphicsUnit.Pixel);
        }

        static void FillRounded(Graphics g, Brush brush, RectangleF rect)
        {
            rect.Inflate(BlockPaddingPx, BlockPaddingPx);
            float d = CornerRadiusPx * 2;
            using (var path = new GraphicsPath())
            {
                path.AddArc(rect.Left, rect.Top, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Top, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.Left, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }
    }
}
