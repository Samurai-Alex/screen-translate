using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate
{
    /// What is known about one of the two languages of a translation when lines are told apart.
    public sealed class WrittenLanguage
    {
        /// True for a letter of the alphabet of the language.
        public readonly Func<char, bool> HasLetter;
        /// Picks the real words of the language out of words in small letters; null when there is no dictionary.
        public readonly Func<ICollection<string>, ISet<string>> RealWords;

        public WrittenLanguage(Func<char, bool> hasLetter, Func<ICollection<string>, ISet<string>> realWords)
        {
            HasLetter = hasLetter;
            RealWords = realWords;
        }
    }

    /// Finds the lines that are already in the language the user translates into, so that they are left as they are.
    /// The recognition of the source language reads such a line as nonsense in its own letters ("Отмена" as "OTMeHa"),
    /// and the translation of nonsense is nonsense. So the same picture is also read by the recognition of the target
    /// language, and in every place the reading with the larger share of real words wins.
    public static class TargetText
    {
        enum Verdict { Unclear, Source, Target }

        /// One place of the picture as both recognitions read it.
        sealed class Place
        {
            public readonly List<int> SourceLines = new List<int>();
            public readonly List<OcrLine> TargetLines = new List<OcrLine>();
            public string SourceText, TargetText;
        }

        /// How much of a reading speaks for its language.
        struct Proof
        {
            /// Letters in the words that are long enough to prove something, and those of them in real words.
            public int Letters, RealLetters;
            /// All letters of the reading, and those of them in the alphabet of the language.
            public int AllLetters, OwnLetters;

            public float RealShare { get { return (float)RealLetters / Letters; } }
            /// Most letters belong to the other alphabet: the recognition itself did not see its language here.
            public bool Foreign { get { return OwnLetters * 2 < AllLetters; } }
        }

        // Shorter words prove nothing: both recognitions make them up easily ("Ho", "Ha", "но", "те").
        const int MinProofLetters = 3;
        // Two readings are of the same line when they share at least this much of the lower one's height.
        const float MinSharedHeight = 0.5f;
        const string MarksInsideWords = "-'’";
        const string WordSeparator = " ";

        /// The lines of the source reading that are to be translated, in their order.
        /// sourceLines, targetLines: one picture as read by the recognition of each language.
        public static List<OcrLine> ToTranslate(IReadOnlyList<OcrLine> sourceLines, IReadOnlyList<OcrLine> targetLines,
            WrittenLanguage source, WrittenLanguage target)
        {
            List<Place> places = Places(sourceLines, targetLines);
            // Both readings are judged the same way: a dictionary is stricter than the look of the words.
            bool byDictionary = source.RealWords != null && target.RealWords != null;
            Func<string, bool> realInSource = RealWordTest(places.Select(p => p.SourceText), source, byDictionary);
            Func<string, bool> realInTarget = RealWordTest(places.Select(p => p.TargetText), target, byDictionary);

            var verdicts = new Verdict[sourceLines.Count];
            foreach (Place place in places)
            {
                Verdict verdict = place.TargetLines.Count == 0 ? Verdict.Source
                    : Judge(Weigh(place.SourceText, source, realInSource), Weigh(place.TargetText, target, realInTarget));
                foreach (int line in place.SourceLines) verdicts[line] = verdict;
            }

            var clear = Enumerable.Range(0, verdicts.Length).Where(i => verdicts[i] != Verdict.Unclear).ToList();
            var kept = new List<OcrLine>();
            for (int i = 0; i < verdicts.Length; i++)
            {
                Verdict verdict = verdicts[i];
                // A word that is real in both languages ("Mope" and "Море"), or in neither, goes with the text next to it.
                if (verdict == Verdict.Unclear && clear.Count > 0)
                    verdict = verdicts[clear.OrderBy(j => Distance(sourceLines[j].Box, sourceLines[i].Box)).First()];
                if (verdict != Verdict.Target) kept.Add(sourceLines[i]);
            }
            return kept;
        }

        static Verdict Judge(Proof asSource, Proof asTarget)
        {
            // A reading without one long word says nothing: a short word broken in two ("Ty pe") looks like that.
            if (asSource.Letters > 0 && asTarget.Letters > 0 && asSource.RealShare != asTarget.RealShare)
                return asTarget.RealShare > asSource.RealShare ? Verdict.Target : Verdict.Source;
            // Names no dictionary knows ("GitHub"): the recognition that can write both alphabets shows which one it is.
            if (asTarget.Foreign) return Verdict.Source;
            if (asSource.Foreign) return Verdict.Target;
            return Verdict.Unclear;
        }

        /// Puts together the lines both recognitions found in one place: they often cut one line into different pieces.
        static List<Place> Places(IReadOnlyList<OcrLine> sourceLines, IReadOnlyList<OcrLine> targetLines)
        {
            var placeOf = sourceLines.Select(line => new Place()).ToArray();
            foreach (OcrLine other in targetLines)
            {
                var touched = Enumerable.Range(0, sourceLines.Count).Where(i => SameLine(sourceLines[i].Box, other.Box)).ToList();
                if (touched.Count == 0) continue;
                Place joined = placeOf[touched[0]];
                foreach (Place merged in touched.Select(i => placeOf[i]).Where(p => p != joined).Distinct().ToList())
                {
                    joined.TargetLines.AddRange(merged.TargetLines);
                    for (int i = 0; i < placeOf.Length; i++)
                        if (placeOf[i] == merged) placeOf[i] = joined;
                }
                joined.TargetLines.Add(other);
            }

            for (int i = 0; i < placeOf.Length; i++) placeOf[i].SourceLines.Add(i);
            var places = placeOf.Distinct().ToList();
            foreach (Place place in places)
            {
                place.SourceText = InReadingOrder(place.SourceLines.Select(i => sourceLines[i]));
                place.TargetText = InReadingOrder(place.TargetLines);
            }
            return places;
        }

        static string InReadingOrder(IEnumerable<OcrLine> lines)
        {
            return string.Join(WordSeparator, lines.OrderBy(line => line.Box.Left).Select(line => line.Text));
        }

        /// One question to the dictionary for all the readings: it is slow to open.
        static Func<string, bool> RealWordTest(IEnumerable<string> texts, WrittenLanguage language, bool byDictionary)
        {
            if (!byDictionary) return LooksWritten;
            var asked = texts.SelectMany(ProofWords).Where(word => IsOwn(word, language)).Select(word => word.ToLowerInvariant()).Distinct().ToList();
            ISet<string> real = asked.Count == 0 ? new HashSet<string>() : language.RealWords(asked);
            return word => real.Contains(word.ToLowerInvariant());
        }

        static Proof Weigh(string text, WrittenLanguage language, Func<string, bool> isReal)
        {
            var proof = new Proof { AllLetters = text.Count(char.IsLetter), OwnLetters = text.Count(language.HasLetter) };
            foreach (string word in ProofWords(text))
            {
                int letters = word.Count(char.IsLetter);
                proof.Letters += letters;
                if (IsOwn(word, language) && isReal(word)) proof.RealLetters += letters;
            }
            return proof;
        }

        static IEnumerable<string> ProofWords(string text)
        {
            return text.Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(TrimMarks)
                .Where(word => word.Count(char.IsLetter) >= MinProofLetters);
        }

        static string TrimMarks(string word)
        {
            int start = 0, end = word.Length;
            while (start < end && !char.IsLetterOrDigit(word[start])) start++;
            while (end > start && !char.IsLetterOrDigit(word[end - 1])) end--;
            return word.Substring(start, end - start);
        }

        /// Written only in the letters of the language: a digit or a foreign letter inside makes it a misread word.
        static bool IsOwn(string word, WrittenLanguage language)
        {
            return word.All(c => language.HasLetter(c) || MarksInsideWords.IndexOf(c) >= 0);
        }

        /// A misread word has capitals in the middle of small letters: "coxpaHVITb".
        static bool LooksWritten(string word)
        {
            return !(word.Skip(1).Any(char.IsUpper) && word.Any(char.IsLower));
        }

        static bool SameLine(RectangleF a, RectangleF b)
        {
            float sharedHeight = Math.Min(a.Bottom, b.Bottom) - Math.Max(a.Top, b.Top);
            return a.Left < b.Right && a.Right > b.Left && sharedHeight >= Math.Min(a.Height, b.Height) * MinSharedHeight;
        }

        /// The gap between two boxes; zero when they touch or overlap.
        static float Distance(RectangleF a, RectangleF b)
        {
            float across = Math.Max(0, Math.Max(a.Left, b.Left) - Math.Min(a.Right, b.Right));
            float down = Math.Max(0, Math.Max(a.Top, b.Top) - Math.Min(a.Bottom, b.Bottom));
            return (float)Math.Sqrt(across * across + down * down);
        }
    }
}
