using System.Collections.Generic;
using System.Drawing;

namespace ScreenTranslate.Tests
{
    public static class FontStyleTests
    {
        const int Width = 120;
        const int Height = 20;
        const int StemEvery = 10;
        const float FontPx = 20f;

        static readonly BlockColors BlackOnWhite = new BlockColors { Background = Color.White, Foreground = Color.Black };

        /// Vertical strokes every few pixels; each stroke is a list of pixel colours across it.
        static int[] Stems(Color background, params Color[] acrossTheStroke)
        {
            var pixels = new int[Width * Height];
            for (int i = 0; i < pixels.Length; i++)
            {
                int inStem = i % Width % StemEvery;
                pixels[i] = (inStem < acrossTheStroke.Length ? acrossTheStroke[inStem] : background).ToArgb();
            }
            return pixels;
        }

        public static void ThinStrokesAreRegular()
        {
            int[] pixels = Stems(Color.White, Color.Black, Color.Black);
            Check.Equal(2f / FontPx, FontStyleDetector.StemPerFont(pixels, Width, BlackOnWhite, FontPx));
            Check.True(!FontStyleDetector.IsBold(pixels, Width, BlackOnWhite, FontPx), "regular");
        }

        public static void ThickStrokesAreBold()
        {
            int[] pixels = Stems(Color.White, Color.Black, Color.Black, Color.Black, Color.Black);
            Check.True(FontStyleDetector.IsBold(pixels, Width, BlackOnWhite, FontPx), "bold");
        }

        public static void SmoothedEdgesDoNotMakeThinTextBold()
        {
            var grey = Color.FromArgb(128, 128, 128);
            int[] pixels = Stems(Color.White, grey, Color.Black, grey);
            float stem = FontStyleDetector.StemPerFont(pixels, Width, BlackOnWhite, FontPx);
            Check.True(stem > 0.09f && stem < 0.11f, "three touched pixels count as two: " + stem);
        }

        public static void LightTextOnDarkWorksTheSame()
        {
            var colors = new BlockColors { Background = Color.FromArgb(30, 30, 30), Foreground = Color.FromArgb(230, 230, 230) };
            int[] thick = Stems(colors.Background, colors.Foreground, colors.Foreground, colors.Foreground, colors.Foreground);
            int[] thin = Stems(colors.Background, colors.Foreground, colors.Foreground);
            Check.True(FontStyleDetector.IsBold(thick, Width, colors, FontPx), "bold on dark");
            Check.True(!FontStyleDetector.IsBold(thin, Width, colors, FontPx), "regular on dark");
        }

        public static void TooLittleTextIsNotCalledBold()
        {
            Check.True(!FontStyleDetector.IsBold(new int[0], 0, BlackOnWhite, FontPx), "empty");
            var flat = new int[Width * Height];
            for (int i = 0; i < flat.Length; i++) flat[i] = Color.White.ToArgb();
            Check.True(!FontStyleDetector.IsBold(flat, Width, BlackOnWhite, FontPx), "no strokes");
        }

        /// Words placed one after another: each as wide as given, with the given space between them.
        static List<OcrWord> Row(float space, params KeyValuePair<string, float>[] words)
        {
            var row = new List<OcrWord>();
            float x = 0;
            foreach (var word in words)
            {
                row.Add(new OcrWord(word.Key, new RectangleF(x, 0, word.Value, 12)));
                x += word.Value + space;
            }
            return row;
        }

        static KeyValuePair<string, float> W(string text, float width)
        {
            return new KeyValuePair<string, float>(text, width);
        }

        const float Cell = 8f;

        static KeyValuePair<string, float> Mono(string text)
        {
            return W(text, text.Length * Cell - 1);
        }

        public static void EqualLetterCellsAreMonospace()
        {
            var words = Row(Cell + 1, Mono("install"), Mono("the"), Mono("package"), Mono("now"));
            Check.True(FontStyleDetector.IsMonospace(words), "same cell for every letter, a whole cell between words");
        }

        public static void OrdinaryFontIsNotMonospace()
        {
            var words = Row(4, W("million", 40), W("will", 16), W("woman", 44), W("it", 7));
            Check.True(!FontStyleDetector.IsMonospace(words), "letter widths differ");
        }

        public static void EvenWordsWithNarrowSpacesAreNotMonospace()
        {
            var words = Row(Cell * 0.5f, Mono("Clear"), Mono("browsing"), Mono("data"));
            Check.True(!FontStyleDetector.IsMonospace(words), "a space narrower than a letter cell means an ordinary font");
        }

        public static void TooFewWordsAreNotCalledMonospace()
        {
            Check.True(!FontStyleDetector.IsMonospace(Row(Cell + 1, Mono("install"), Mono("now"))), "two words");
        }
    }
}