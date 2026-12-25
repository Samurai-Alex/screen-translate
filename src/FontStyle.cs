using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate
{
    /// Guesses from the screenshot whether a text is bold or monospaced, so the translation can be
    /// drawn in a similar font. The exact font cannot be known: the screen only has pixels.
    public static class FontStyleDetector
    {
        // The thickness of a letter's vertical stroke as a share of the font size:
        // measured on real screens, 0.05-0.105 in regular text and 0.14-0.15 in bold.
        public const float BoldStemPerFont = 0.125f;

        const float MinInk = 0.2f;
        const float MinStemInk = 0.5f;
        const int MinStems = 8;

        const int MinWordLength = 3;
        const int MinWords = 3;
        // Each word box is narrower than its letters' cells by about this much of one cell.
        const float SideGapPerCell = 0.15f;
        const float MaxCellSpread = 0.06f;
        // The space between words is a whole letter cell there; in ordinary fonts it is about half of one.
        const float MinSpacePerCell = 0.85f;

        /// The typical stroke thickness divided by the font size; 0 when there is too little text to tell.
        /// Half-covered pixels at smoothed edges count as half, so small text is not taken for bold.
        public static float StemPerFont(int[] argbPixels, int width, BlockColors colors, float fontPx)
        {
            if (width <= 0 || fontPx <= 0) return 0;
            float background = Brightness(colors.Background.ToArgb());
            float range = Brightness(colors.Foreground.ToArgb()) - background;
            if (range == 0) return 0;

            var stems = new List<float>();
            float stem = 0;
            for (int i = 0; i < argbPixels.Length; i++)
            {
                float ink = Math.Min(1, Math.Max(0, (Brightness(argbPixels[i]) - background) / range));
                bool rowStart = i % width == 0;
                if (rowStart || ink < MinInk)
                {
                    if (stem >= MinStemInk) stems.Add(stem);
                    stem = 0;
                }
                if (ink >= MinInk) stem += ink;
            }
            if (stem >= MinStemInk) stems.Add(stem);
            if (stems.Count < MinStems) return 0;
            stems.Sort();
            return stems[stems.Count / 2] / fontPx;
        }

        public static bool IsBold(int[] argbPixels, int width, BlockColors colors, float fontPx)
        {
            return StemPerFont(argbPixels, width, colors, fontPx) >= BoldStemPerFont;
        }

        /// In a monospaced font every letter takes the same width, so word width divided by the number
        /// of letters is nearly the same for all words, and the space between words is as wide as a letter.
        public static bool IsMonospace(IReadOnlyList<OcrWord> words)
        {
            var cells = words.Where(w => w.Text.Length >= MinWordLength)
                .Select(w => w.Box.Width / (w.Text.Length - SideGapPerCell)).ToList();
            if (cells.Count < MinWords) return false;
            float mean = cells.Average();
            if (cells.Any(c => Math.Abs(c - mean) > mean * MaxCellSpread)) return false;
            for (int i = 1; i < words.Count; i++)
                if (words[i].Box.Left - words[i - 1].Box.Right < mean * MinSpacePerCell) return false;
            return true;
        }

        static float Brightness(int argb)
        {
            return (((argb >> 16) & 0xFF) + ((argb >> 8) & 0xFF) + (argb & 0xFF)) / 3f;
        }
    }
}
