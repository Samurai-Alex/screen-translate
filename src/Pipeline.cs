using System;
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

    /// Selected area -> screenshot -> recognised text -> translation -> ready-to-draw overlay.
    static class Pipeline
    {
        public static async Task<OverlayContent> RunAsync(Rectangle selection)
        {
            using (Bitmap capture = ScreenCapture.Grab(selection))
            {
                var clock = Stopwatch.StartNew();
                var blocks = TextBlocks.Group(await OcrReader.ReadAsync(capture));
                long ocrMs = clock.ElapsedMilliseconds;
                if (blocks.Count == 0) throw new PipelineException(Texts.NoText);

                clock.Restart();
                string[] translated = await Translator.TranslateAsync(blocks.Select(b => b.Text).ToList());
                long translateMs = clock.ElapsedMilliseconds;

                Rectangle screen = Screen.FromRectangle(selection).Bounds;
                float dpiScale = Native.DpiScaleAt(selection.Location);
                float roomToTheRight = screen.Right - selection.Left;
                float width = Math.Max(selection.Width, Math.Min(OverlayLayout.MinWidthPx * dpiScale, roomToTheRight));
                var inputs = blocks.Select((b, i) => new LayoutInput { Text = translated[i], Box = b.Box, LineHeight = b.LineHeight }).ToList();
                LayoutResult layout = OverlayLayout.Arrange(width, selection.Height, inputs, OverlayRenderer.Measure, dpiScale);

                var bounds = new Rectangle(selection.Location, Size.Ceiling(layout.Size));
                bounds.Intersect(Rectangle.Union(screen, selection));

                // The window may be larger than the selection, so the screen under the extra part is
                // captured too; the first screenshot goes on top to keep text and background in step.
                Bitmap background = ScreenCapture.Grab(bounds);
                using (var g = Graphics.FromImage(background))
                    g.DrawImageUnscaled(capture, 0, 0);

                return new OverlayContent
                {
                    Bounds = bounds,
                    Background = background,
                    Blocks = layout.Blocks,
                    Colors = blocks.Select(b => ColorPicker.Pick(ScreenCapture.ReadPixels(capture, Rectangle.Round(b.Box)))).ToArray(),
                    Original = string.Join(Environment.NewLine, blocks.Select(b => b.Text)),
                    Translation = string.Join(Environment.NewLine, translated),
                    OcrMs = ocrMs,
                    TranslateMs = translateMs,
                };
            }
        }
    }
}
