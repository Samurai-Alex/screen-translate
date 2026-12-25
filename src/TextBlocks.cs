using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate
{
    public sealed class OcrLine
    {
        public readonly string Text;
        public readonly RectangleF Box;

        public OcrLine(string text, RectangleF box)
        {
            Text = text;
            Box = box;
        }
    }

    public sealed class TextBlock
    {
        public string Text;
        public RectangleF Box;
        public float LineHeight;
    }

    /// Joins recognised lines into blocks that are translated as one piece:
    /// a wrapped paragraph becomes one block, separate labels stay separate.
    public static class TextBlocks
    {
        const float MaxGapPerLineHeight = 0.8f;
        const float MaxOverlapPerLineHeight = 0.5f;
        const float MinHeightRatio = 0.7f;
        const int MinWordsBeforeLowercaseStart = 3;
        const int MinWordsInWrappedLine = 5;

        public static List<TextBlock> Group(IReadOnlyList<OcrLine> lines)
        {
            var blocks = new List<TextBlock>();
            var heights = new List<float>();
            OcrLine previous = null;
            foreach (var line in lines.Where(l => l.Text.Any(char.IsLetter)))
            {
                if (previous != null && IsContinuation(previous, line))
                {
                    var block = blocks[blocks.Count - 1];
                    block.Text = Join(block.Text, line.Text);
                    block.Box = RectangleF.Union(block.Box, line.Box);
                    heights.Add(line.Box.Height);
                    block.LineHeight = heights.Average();
                }
                else
                {
                    heights.Clear();
                    heights.Add(line.Box.Height);
                    blocks.Add(new TextBlock { Text = line.Text.Trim(), Box = line.Box, LineHeight = line.Box.Height });
                }
                previous = line;
            }
            return blocks;
        }

        static bool IsContinuation(OcrLine a, OcrLine b)
        {
            float gap = b.Box.Top - a.Box.Bottom;
            if (gap > a.Box.Height * MaxGapPerLineHeight || gap < -a.Box.Height * MaxOverlapPerLineHeight) return false;
            float ratio = Math.Min(a.Box.Height, b.Box.Height) / Math.Max(a.Box.Height, b.Box.Height);
            if (ratio < MinHeightRatio) return false;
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
