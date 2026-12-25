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

        const int BitsPerChannel = 4;
        const int Shift = 8 - BitsPerChannel;
        const int BucketCount = 1 << (BitsPerChannel * 3);
        const int MinSharePercent = 1;
        const double LightBackgroundLuminance = 0.4;

        static readonly Color DarkText = Color.FromArgb(30, 28, 26);
        static readonly Color LightText = Color.FromArgb(240, 236, 228);

        public static BlockColors Pick(int[] argbPixels)
        {
            var count = new int[BucketCount];
            var sumR = new long[BucketCount];
            var sumG = new long[BucketCount];
            var sumB = new long[BucketCount];
            foreach (int pixel in argbPixels)
            {
                int r = (pixel >> 16) & 0xFF, g = (pixel >> 8) & 0xFF, b = pixel & 0xFF;
                int bucket = ((r >> Shift) << (BitsPerChannel * 2)) | ((g >> Shift) << BitsPerChannel) | (b >> Shift);
                count[bucket]++;
                sumR[bucket] += r;
                sumG[bucket] += g;
                sumB[bucket] += b;
            }

            int top = 0;
            for (int i = 1; i < BucketCount; i++)
                if (count[i] > count[top]) top = i;

            var colors = new BlockColors();
            colors.Background = count[top] == 0 ? Color.White : Average(top, count, sumR, sumG, sumB);

            int minCount = Math.Max(1, argbPixels.Length * MinSharePercent / 100);
            double best = 0;
            for (int i = 0; i < BucketCount; i++)
            {
                if (i == top || count[i] < minCount) continue;
                Color candidate = Average(i, count, sumR, sumG, sumB);
                double contrast = Contrast(colors.Background, candidate);
                if (contrast > best)
                {
                    best = contrast;
                    colors.Foreground = candidate;
                }
            }
            if (best < MinContrast)
                colors.Foreground = Luminance(colors.Background) > LightBackgroundLuminance ? DarkText : LightText;
            return colors;
        }

        /// WCAG contrast ratio, 1 (same) to 21 (black on white).
        public static double Contrast(Color a, Color b)
        {
            double la = Luminance(a), lb = Luminance(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        static Color Average(int bucket, int[] count, long[] r, long[] g, long[] b)
        {
            int n = count[bucket];
            return Color.FromArgb((int)(r[bucket] / n), (int)(g[bucket] / n), (int)(b[bucket] / n));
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
