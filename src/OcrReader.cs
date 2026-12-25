using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace ScreenTranslate
{
    /// Text recognition built into Windows: works offline, nothing leaves the PC at this step.
    static class OcrReader
    {
        const string LanguagePrefix = "en";
        // Small interface text is recognised much better when enlarged first.
        const int Upscale = 2;
        // The engine misses text that touches the image edge.
        const int MarginPx = 16;

        static OcrEngine engine;

        static OcrEngine Engine
        {
            get
            {
                if (engine == null)
                {
                    var language = OcrEngine.AvailableRecognizerLanguages
                        .FirstOrDefault(l => l.LanguageTag.StartsWith(LanguagePrefix, StringComparison.OrdinalIgnoreCase));
                    if (language != null) engine = OcrEngine.TryCreateFromLanguage(language);
                }
                return engine;
            }
        }

        /// Recognised lines with their boxes in the pixels of the given screenshot.
        public static async Task<List<OcrLine>> ReadAsync(Bitmap capture)
        {
            OcrEngine ocr = Engine;
            if (ocr == null) throw new PipelineException(Texts.NoOcrLanguage);

            int scale = Upscale;
            int longest = Math.Max(capture.Width, capture.Height);
            while (scale > 1 && longest * scale + 2 * MarginPx > OcrEngine.MaxImageDimension) scale--;
            if (longest * scale + 2 * MarginPx > OcrEngine.MaxImageDimension) throw new PipelineException(Texts.AreaTooLarge);

            using (SoftwareBitmap image = await Task.Run(() => Prepare(capture, scale)))
            {
                OcrResult result = await ocr.RecognizeAsync(image);
                var lines = new List<OcrLine>();
                foreach (var line in result.Lines)
                {
                    RectangleF box = RectangleF.Empty;
                    foreach (var word in line.Words)
                    {
                        var r = word.BoundingRect;
                        var wordBox = new RectangleF(
                            ((float)r.X - MarginPx) / scale, ((float)r.Y - MarginPx) / scale,
                            (float)r.Width / scale, (float)r.Height / scale);
                        box = box.IsEmpty ? wordBox : RectangleF.Union(box, wordBox);
                    }
                    lines.Add(new OcrLine(line.Text, box));
                }
                return lines;
            }
        }

        static SoftwareBitmap Prepare(Bitmap capture, int scale)
        {
            int width = capture.Width * scale + 2 * MarginPx;
            int height = capture.Height * scale + 2 * MarginPx;
            using (var enlarged = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppRgb))
            {
                using (var g = Graphics.FromImage(enlarged))
                using (var edges = new System.Drawing.Imaging.ImageAttributes())
                {
                    g.Clear(capture.GetPixel(0, 0));
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.PixelOffsetMode = PixelOffsetMode.Half;
                    edges.SetWrapMode(WrapMode.TileFlipXY);
                    g.DrawImage(capture, new Rectangle(MarginPx, MarginPx, capture.Width * scale, capture.Height * scale),
                        0, 0, capture.Width, capture.Height, GraphicsUnit.Pixel, edges);
                }
                byte[] bytes = ScreenCapture.ReadBytes(enlarged);
                return SoftwareBitmap.CreateCopyFromBuffer(bytes.AsBuffer(), BitmapPixelFormat.Bgra8, width, height, BitmapAlphaMode.Ignore);
            }
        }
    }
}
