using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate
{
    public sealed class OcrWord
    {
        public readonly string Text;
        public readonly RectangleF Box;

        public OcrWord(string text, RectangleF box)
        {
            Text = text;
            Box = box;
        }
    }

    public sealed class OcrLine
    {
        public readonly string Text;
        public readonly RectangleF Box;
        public readonly float FontPx;
        public readonly bool Monospace;

        public OcrLine(string text, RectangleF box, float fontPx, bool monospace = false)
        {
            Text = text;
            Box = box;
            FontPx = fontPx;
            Monospace = monospace;
        }
    }

    public sealed class TextBlock
    {
        public string Text;
        public RectangleF Box;
        public float FontPx;
        /// Made of several lines of the original.
        public bool Wrapped;
        public bool Monospace;
    }

    /// Turns recognised words into blocks that are translated as one piece:
    /// a wrapped paragraph becomes one block, separate labels stay separate.
    public static class TextBlocks
    {
        // Share of the font size taken by the visible letters (typical for interface fonts).
        const float AscentPerEm = 0.72f;
        const float XHeightPerEm = 0.5f;
        const float DescentPerEm = 0.2f;
        const string Descenders = "gjpqy,;()[]{}|";
        const string TallLowercase = "bdfhklti";

        // Labels in one row (a menu bar) stand much further apart than words of a sentence.
        const float MaxWordGapPerFont = 1.0f;

        const float MaxLineGapPerFont = 0.9f;
        const float MaxLineOverlapPerFont = 0.4f;
        const float MinFontRatio = 0.75f;
        const float SameSizeTolerance = 1.2f;
        const int MinWordsBeforeLowercaseStart = 3;
        const int MinWordsInWrappedLine = 5;

        /// The font size a line was most likely written in, from the height of its letters.
        public static float EstimateFontPx(string text, float inkHeight)
        {
            bool tall = text.Any(c => char.IsUpper(c) || char.IsDigit(c) || TallLowercase.IndexOf(c) >= 0);
            bool low = text.Any(c => Descenders.IndexOf(c) >= 0);
            return inkHeight / ((tall ? AscentPerEm : XHeightPerEm) + (low ? DescentPerEm : 0));
        }

        /// Splits every recognised row at wide gaps, so that labels standing side by side stay apart.
        public static List<OcrLine> Lines(IEnumerable<IReadOnlyList<OcrWord>> rows)
        {
            var lines = new List<OcrLine>();
            foreach (var row in rows.Where(r => r.Count > 0))
            {
                float rowHeight = row.Max(w => w.Box.Bottom) - row.Min(w => w.Box.Top);
                float maxGap = EstimateFontPx(string.Concat(row.Select(w => w.Text)), rowHeight) * MaxWordGapPerFont;
                var part = new List<OcrWord>();
                foreach (var word in row)
                {
                    if (part.Count > 0 && word.Box.Left - part[part.Count - 1].Box.Right > maxGap)
                    {
                        lines.Add(ToLine(part));
                        part.Clear();
                    }
                    part.Add(word);
                }
                lines.Add(ToLine(part));
            }
            return lines;
        }

        static OcrLine ToLine(List<OcrWord> words)
        {
            string text = string.Join(" ", words.Select(w => w.Text));
            RectangleF box = words.Select(w => w.Box).Aggregate(RectangleF.Union);
            return new OcrLine(text, box, EstimateFontPx(text, box.Height), FontStyleDetector.IsMonospace(words));
        }

        /// Adds to the first reading the lines only the second reading found.
        public static List<OcrLine> MergePasses(IReadOnlyList<OcrLine> primary, IReadOnlyList<OcrLine> secondary)
        {
            var merged = new List<OcrLine>(primary);
            foreach (var line in secondary)
            {
                var centre = new PointF(line.Box.Left + line.Box.Width / 2, line.Box.Top + line.Box.Height / 2);
                if (!primary.Any(p => p.Box.Contains(centre))) merged.Add(line);
            }
            return merged;
        }

        public static List<TextBlock> Group(IReadOnlyList<OcrLine> lines)
        {
            var blocks = new List<TextBlock>();
            var members = new List<List<OcrLine>>();
            foreach (var line in lines.Where(l => l.Text.Any(char.IsLetter)))
            {
                int target = members.FindLastIndex(m => IsContinuation(m[m.Count - 1], line));
                if (target < 0)
                {
                    members.Add(new List<OcrLine> { line });
                    blocks.Add(new TextBlock { Text = line.Text.Trim(), Box = line.Box, FontPx = line.FontPx, Monospace = line.Monospace });
                    continue;
                }
                members[target].Add(line);
                TextBlock block = blocks[target];
                block.Text = Join(block.Text, line.Text);
                block.Box = RectangleF.Union(block.Box, line.Box);
                block.FontPx = members[target].Average(m => m.FontPx);
                block.Wrapped = true;
                block.Monospace = members[target].All(m => m.Monospace);
            }
            return blocks;
        }

        /// Letter heights are measured with an error of a pixel or so, which would give labels of
        /// one size slightly different fonts. Sizes that are close together are made the same.
        public static void UnifyFontSizes(IReadOnlyList<TextBlock> blocks)
        {
            var sorted = blocks.OrderBy(b => b.FontPx).ToList();
            for (int start = 0; start < sorted.Count;)
            {
                int end = start;
                while (end + 1 < sorted.Count && sorted[end + 1].FontPx <= sorted[start].FontPx * SameSizeTolerance) end++;
                float median = sorted[(start + end) / 2].FontPx;
                for (int i = start; i <= end; i++) sorted[i].FontPx = median;
                start = end + 1;
            }
        }

        static bool IsContinuation(OcrLine a, OcrLine b)
        {
            float gap = b.Box.Top - a.Box.Bottom;
            if (gap > a.FontPx * MaxLineGapPerFont || gap < -a.FontPx * MaxLineOverlapPerFont) return false;
            if (Math.Min(a.FontPx, b.FontPx) / Math.Max(a.FontPx, b.FontPx) < MinFontRatio) return false;
            if (b.Box.Left >= a.Box.Right || b.Box.Right <= a.Box.Left) return false;

            string first = a.Text.TrimEnd();
            string second = b.Text.TrimStart();
            int words = first.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Length;
            char last = first[first.Length - 1];
            if (char.IsLower(second[0]) && words >= MinWordsBeforeLowercaseStart) return true;
            if (last == ',' || last == ';' || last == '-') return true;
            if (last == '.' || last == '!' || last == '?' || last == ':') return false;
            return words >= MinWordsInWrappedLine;
        }

        static string Join(string text, string next)
        {
            next = next.Trim();
            bool hyphenated = text.Length > 1 && text[text.Length - 1] == '-'
                && char.IsLetter(text[text.Length - 2]) && char.IsLower(next[0]);
            return hyphenated ? text.Substring(0, text.Length - 1) + next : text + " " + next;
        }
    }
}
