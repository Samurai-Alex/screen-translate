using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// A failure with a message that is shown to the user as it is.
    sealed class PipelineException : Exception
    {
        public PipelineException(string message, Exception inner = null) : base(message, inner) { }
    }

    /// What was read in one screenshot.
    sealed class Reading
    {
        public List<TextBlock> Blocks;
        public long OcrMs;

        public List<string> Texts { get { return Blocks.Select(b => b.Text).ToList(); } }
        public string Original { get { return string.Join(Environment.NewLine, Texts); } }
    }

    /// Selected area -> screenshot -> recognised text -> translation -> ready-to-draw overlay.
    static class Pipeline
    {
        const int ColourMarginPx = ColorPicker.RingPx + 1;

        public static async Task<OverlayContent> RunAsync(Rectangle selection, LanguagePair languages)
        {
            using (Bitmap capture = ScreenCapture.Grab(selection))
            {
                Reading reading = await ReadAsync(capture, languages.Source);
                if (reading.Blocks.Count == 0) throw new PipelineException(Texts.NoText);
                var clock = Stopwatch.StartNew();
                string[] translated = await Translator.TranslateAsync(reading.Texts, languages);
                return Compose(selection, capture, reading, translated, clock.ElapsedMilliseconds, true);
            }
        }

        public static async Task<Reading> ReadAsync(Bitmap capture, string source)
        {
            var clock = Stopwatch.StartNew();
            var blocks = TextBlocks.Group(await OcrReader.ReadAsync(capture, source), Languages.IsSpaced(source));
            TextBlocks.UnifyFontSizes(blocks);
            return new Reading { Blocks = blocks, OcrMs = clock.ElapsedMilliseconds };
        }

        /// Lays the translations over the selection. withBackground: also keep a screenshot to draw under them;
        /// a pinned area does without it and shows the live screen.
        public static OverlayContent Compose(Rectangle selection, Bitmap capture, Reading reading, string[] translated, long translateMs, bool withBackground)
        {
            Rectangle screen = Screen.FromRectangle(selection).Bounds;
            float dpiScale = Native.DpiScaleAt(selection.Location);
            float roomToTheRight = screen.Right - selection.Left;
            float width = Math.Max(selection.Width, Math.Min(OverlayLayout.MinWidthPx * dpiScale, roomToTheRight));
            var inputs = reading.Blocks.Select((b, i) => Describe(capture, b, translated[i])).ToList();
            LayoutResult layout = OverlayLayout.Arrange(width, selection.Height, inputs, OverlayRenderer.Measure, dpiScale);

            var bounds = new Rectangle(selection.Location, Size.Ceiling(layout.Size));
            bounds.Intersect(Rectangle.Union(screen, selection));

            Bitmap background = null;
            if (withBackground)
            {
                // The window may be larger than the selection, so the screen under the extra part is
                // captured too; the first screenshot goes on top to keep text and background in step.
                background = ScreenCapture.Grab(bounds);
                using (var g = Graphics.FromImage(background))
                    g.DrawImageUnscaled(capture, 0, 0);
            }

            return new OverlayContent
            {
                Bounds = bounds,
                Background = background,
                Blocks = layout.Blocks,
                Original = reading.Original,
                Translation = string.Join(Environment.NewLine, translated),
                Translations = translated,
                OcrMs = reading.OcrMs,
                TranslateMs = translateMs,
            };
        }

        /// What the layout and the drawing need to know about one block: its place, size, colours and font style.
        static LayoutInput Describe(Bitmap capture, TextBlock block, string translation)
        {
            Rectangle area = Rectangle.Round(block.Box);
            area.Inflate(ColourMarginPx, ColourMarginPx);
            area.Intersect(new Rectangle(Point.Empty, capture.Size));
            int[] pixels = ScreenCapture.ReadPixels(capture, area);
            BlockColors colors = ColorPicker.Pick(pixels, area.Width);
            return new LayoutInput
            {
                Text = translation,
                Box = block.Box,
                FontPx = block.FontPx,
                Wrapped = block.Wrapped,
                Colors = colors,
                Bold = FontStyleDetector.IsBold(pixels, area.Width, colors, block.FontPx),
                Monospace = block.Monospace,
            };
        }
    }
}