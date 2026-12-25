using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Runtime.InteropServices.WindowsRuntime;
using System.Threading.Tasks;
using Windows.Globalization;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;

namespace ScreenTranslate
{
    /// Text recognition built into Windows: works offline, nothing leaves the PC at this step.
    static class OcrReader
    {
        // The screenshot is read at its own size and enlarged: measured on real screens, labels inside
        // bordered buttons are found only at the original size, and some small text only when enlarged.
        static readonly int[] Scales = { 1, 2 };
        // The engine misses text that touches the image edge.
        const int MarginPx = 16;

        static readonly Dictionary<string, OcrEngine> Engines = new Dictionary<string, OcrEngine>();

        /// The recognition languages installed in Windows, as Windows names them.
        public static List<string> InstalledTags()
        {
            return OcrEngine.AvailableRecognizerLanguages.Select(l => l.LanguageTag).ToList();
        }

        public static bool CanRead(string language)
        {
            return EngineFor(language) != null;
        }

        /// Null when Windows has no recognition for the language. Asked again every time then: the user may install it meanwhile.
        static OcrEngine EngineFor(string language)
        {
            OcrEngine engine;
            if (Engines.TryGetValue(language, out engine)) return engine;
            string tag = Languages.RecognizerFor(language, InstalledTags());
            engine = tag == null ? null : OcrEngine.TryCreateFromLanguage(new Language(tag));
            if (engine != null) Engines[language] = engine;
            return engine;
        }

        /// What the recognition of each of the languages reads in the screenshot, in the order of the languages:
        /// lines with their boxes in the pixels of the screenshot.
        public static async Task<List<OcrLine>[]> ReadAsync(Bitmap capture, params string[] languages)
        {
            var engines = new OcrEngine[languages.Length];
            for (int i = 0; i < languages.Length; i++)
            {
                engines[i] = EngineFor(languages[i]);
                if (engines[i] == null) throw new PipelineException(string.Format(Texts.NoOcrLanguageFormat, Languages.NameOf(languages[i])));
            }

            int longest = Math.Max(capture.Width, capture.Height);
            var readings = new List<OcrLine>[languages.Length];
            foreach (int scale in Scales.Where(s => longest * s + 2 * MarginPx <= OcrEngine.MaxImageDimension))
            {
                // The picture is prepared once for all languages.
                using (SoftwareBitmap image = await Task.Run(() => Prepare(capture, scale)))
                {
                    for (int i = 0; i < engines.Length; i++)
                    {
                        List<OcrLine> lines = Lines(await engines[i].RecognizeAsync(image), scale, Languages.IsSpaced(languages[i]));
                        readings[i] = readings[i] == null ? lines : TextBlocks.MergePasses(readings[i], lines);
                    }
                }
            }
            if (readings[0] == null) throw new PipelineException(Texts.AreaTooLarge);
            return readings;
        }

        static List<OcrLine> Lines(OcrResult result, int scale, bool spaced)
        {
            return TextBlocks.Lines(result.Lines.Select(line => line.Words.Select(word =>
            {
                var r = word.BoundingRect;
                return new OcrWord(word.Text, new RectangleF(
                    ((float)r.X - MarginPx) / scale, ((float)r.Y - MarginPx) / scale,
                    (float)r.Width / scale, (float)r.Height / scale));
            }).ToList()), spaced);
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
