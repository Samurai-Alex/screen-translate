using System;
using System.Drawing;

namespace ScreenTranslate
{
    public struct BlockColors
    {
        public Color Background;
        public Color Foreground;
    }

    /// Finds the background and text colours of a piece of the screenshot,
    /// so the translation can be drawn in the same colours as the original.
    public static class ColorPicker
    {
        public const double MinContrast = 3.0;
        /// The piece must reach this far past the letters: its outer ring is read as pure background.
        public const int RingPx = 2;

        const int BitsPerChannel = 4;
        const int Shift = 8 - BitsPerChannel;
        const int BucketCount = 1 << (BitsPerChannel * 3);
        const int MinTextSharePercent = 1;
        const int MinCoreSharePermille = 3;
        const int FlatBackgroundSharePercent = 50;
        const double LightBackgroundLuminance = 0.4;

        static readonly Color DarkText = Color.FromArgb(30, 28, 26);
        static readonly Color LightText = Color.FromArgb(240, 236, 228);

        sealed class Histogram
        {
            public readonly int[] Count = new int[BucketCount];
            readonly long[] r = new long[BucketCount], g = new long[BucketCount], b = new long[BucketCount];
            public int Total;

            public void Add(int argb)
            {
                int red = (argb >> 16) & 0xFF, green = (argb >> 8) & 0xFF, blue = argb & 0xFF;
                int bucket = ((red >> Shift) << (BitsPerChannel * 2)) | ((green >> Shift) << BitsPerChannel) | (blue >> Shift);
                Count[bucket]++;
                r[bucket] += red;
                g[bucket] += green;
                b[bucket] += blue;
                Total++;
            }

            public Color Average(int bucket)
            {
                int n = Count[bucket];
                return Color.FromArgb((int)(r[bucket] / n), (int)(g[bucket] / n), (int)(b[bucket] / n));
            }

            public Color AverageOfAll()
            {
                return Color.FromArgb((int)(Sum(r) / Total), (int)(Sum(g) / Total), (int)(Sum(b) / Total));
            }

            static long Sum(long[] values)
            {
                long sum = 0;
                foreach (long v in values) sum += v;
                return sum;
            }
        }

        /// Pixels are ARGB numbers row by row; width is the length of a row.
        public static BlockColors Pick(int[] argbPixels, int width)
        {
            var colors = new BlockColors { Background = Color.White, Foreground = DarkText };
            if (argbPixels.Length == 0 || width <= 0) return colors;

            int height = argbPixels.Length / width;
            var all = new Histogram();
            var ring = new Histogram();
            for (int i = 0; i < argbPixels.Length; i++)
            {
                int x = i % width, y = i / width;
                all.Add(argbPixels[i]);
                if (x < RingPx || y < RingPx || x >= width - RingPx || y >= height - RingPx) ring.Add(argbPixels[i]);
            }

            // On a flat panel the commonest ring colour is the background; on a picture there is
            // no such colour, and the average of the ring is the calmest fill.
            int top = IndexOfMax(ring.Count);
            bool flat = ring.Count[top] * 100 >= ring.Total * FlatBackgroundSharePercent;
            colors.Background = flat ? ring.Average(top) : ring.AverageOfAll();

            colors.Foreground = FindTextColour(all, colors.Background)
                ?? (Luminance(colors.Background) > LightBackgroundLuminance ? DarkText : LightText);
            return colors;
        }

        static Color? FindTextColour(Histogram all, Color background)
        {
            // The letters are the largest area that stands out from the background. This tells
            // whether the text is lighter or darker than it (a shadow under the letters is the opposite).
            double backgroundLuminance = Luminance(background);
            int minCount = Math.Max(1, all.Total * MinTextSharePercent / 100);
            double bestWeight = 0;
            bool textIsLighter = false;
            for (int i = 0; i < BucketCount; i++)
            {
                if (all.Count[i] < minCount) continue;
                Color colour = all.Average(i);
                double contrast = Contrast(background, colour);
                if (contrast < MinContrast || contrast * all.Count[i] <= bestWeight) continue;
                bestWeight = contrast * all.Count[i];
                textIsLighter = Luminance(colour) > backgroundLuminance;
            }
            if (bestWeight == 0) return null;

            // Smoothed letters have coloured edges; the true colour is in their core, the pixels
            // that differ from the background most.
            int coreCount = Math.Max(1, all.Total * MinCoreSharePermille / 1000);
            int core = -1;
            double coreContrast = 0;
            for (int i = 0; i < BucketCount; i++)
            {
                if (all.Count[i] < coreCount) continue;
                Color colour = all.Average(i);
                double contrast = Contrast(background, colour);
                if (Luminance(colour) > backgroundLuminance == textIsLighter && contrast > coreContrast)
                {
                    coreContrast = contrast;
                    core = i;
                }
            }
            return all.Average(core);
        }

        /// WCAG contrast ratio, 1 (same) to 21 (black on white).
        public static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        static int IndexOfMax(int[] values)
        {
            int top = 0;
            for (int i = 1; i < values.Length; i++)
                if (values[i] > values[top]) top = i;
            return top;
        }

        static double Luminance(Color c)
        {
            return 0.2126 * Linear(c.R) + 0.7152 * Linear(c.G) + 0.0722 * Linear(c.B);
        }

        static double Linear(byte channel)
        {
            double v = channel / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }
    }
}
