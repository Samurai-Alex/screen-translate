using System;
using System.Collections.Generic;
using System.Linq;

namespace ScreenTranslate
{
    /// What to read on the screen and what to translate it into, as the codes the translation services use.
    public struct LanguagePair
    {
        public readonly string Source;
        public readonly string Target;

        public LanguagePair(string source, string target)
        {
            Source = source;
            Target = target;
        }
    }

    public static class Languages
    {
        public const string DefaultSource = "en";
        public const string DefaultTarget = "ru";

        const string SimplifiedChinese = "zh-CN";
        const string TraditionalChinese = "zh-TW";
        const string Japanese = "ja";
        const char TagSeparator = '-';
        const int MaxCodeLength = 10;

        /// The languages offered for the translation, in the order of the list.
        public static readonly string[] Targets =
        {
            "ru", "uk", "en", "pl", "de", "fr", "es", "it", "pt", "cs", "tr", "be", "kk", SimplifiedChinese, Japanese, "ko",
        };

        static readonly Dictionary<string, string> Names = new Dictionary<string, string>
        {
            { "ru", "Русский" }, { "uk", "Украинский" }, { "en", "Английский" }, { "pl", "Польский" }, { "de", "Немецкий" },
            { "fr", "Французский" }, { "es", "Испанский" }, { "it", "Итальянский" }, { "pt", "Португальский" }, { "cs", "Чешский" },
            { "tr", "Турецкий" }, { "be", "Белорусский" }, { "kk", "Казахский" }, { SimplifiedChinese, "Китайский (упрощённый)" },
            { TraditionalChinese, "Китайский (традиционный)" }, { Japanese, "Японский" }, { "ko", "Корейский" },
            { "ar", "Арабский" }, { "bg", "Болгарский" }, { "hr", "Хорватский" }, { "da", "Датский" }, { "nl", "Нидерландский" },
            { "fi", "Финский" }, { "el", "Греческий" }, { "hu", "Венгерский" }, { "no", "Норвежский" }, { "ro", "Румынский" },
            { "sr", "Сербский" }, { "sk", "Словацкий" }, { "sl", "Словенский" }, { "sv", "Шведский" }, { "he", "Иврит" },
            { "lt", "Литовский" }, { "lv", "Латышский" }, { "et", "Эстонский" }, { "vi", "Вьетнамский" }, { "th", "Тайский" },
            { "hi", "Хинди" }, { "id", "Индонезийский" },
        };

        enum Alphabet { Latin, Cyrillic, Greek, Hebrew, Arabic, Devanagari, Thai, Korean, Chinese, Kana }

        /// Every language that is not listed here is written in Latin letters.
        static readonly Dictionary<string, Alphabet> Alphabets = new Dictionary<string, Alphabet>
        {
            { "ru", Alphabet.Cyrillic }, { "uk", Alphabet.Cyrillic }, { "be", Alphabet.Cyrillic }, { "kk", Alphabet.Cyrillic },
            { "bg", Alphabet.Cyrillic }, { "sr", Alphabet.Cyrillic }, { "el", Alphabet.Greek }, { "he", Alphabet.Hebrew },
            { "ar", Alphabet.Arabic }, { "hi", Alphabet.Devanagari }, { "th", Alphabet.Thai }, { "ko", Alphabet.Korean },
            { SimplifiedChinese, Alphabet.Chinese }, { TraditionalChinese, Alphabet.Chinese }, { Japanese, Alphabet.Kana },
        };

        /// Where the letters of each alphabet stand in Unicode: first and last sign of every range.
        static readonly Dictionary<Alphabet, char[]> LetterRanges = new Dictionary<Alphabet, char[]>
        {
            { Alphabet.Latin, new[] { 'A', '\u024F' } },
            { Alphabet.Cyrillic, new[] { '\u0400', '\u052F' } },
            { Alphabet.Greek, new[] { '\u0370', '\u03FF' } },
            { Alphabet.Hebrew, new[] { '\u0590', '\u05FF' } },
            { Alphabet.Arabic, new[] { '\u0600', '\u06FF' } },
            { Alphabet.Devanagari, new[] { '\u0900', '\u097F' } },
            { Alphabet.Thai, new[] { '\u0E00', '\u0E7F' } },
            { Alphabet.Korean, new[] { '\u1100', '\u11FF', '\uAC00', '\uD7AF' } },
            { Alphabet.Chinese, new[] { '\u3400', '\u9FFF' } },
            // Japanese mixes its own two alphabets with Chinese signs.
            { Alphabet.Kana, new[] { '\u3040', '\u30FF', '\u3400', '\u9FFF' } },
        };

        /// The Russian name of a language; an unknown code is shown as it is.
        public static string NameOf(string code)
        {
            string name;
            return Names.TryGetValue(code, out name) ? name : code;
        }

        /// Windows names its recognition languages differently ("en-GB", "zh-Hans-CN", "nb").
        public static string CodeOf(string recognizerTag)
        {
            string[] parts = recognizerTag.Split(TagSeparator);
            string language = parts[0].ToLowerInvariant();
            if (language == "zh")
            {
                bool traditional = parts.Skip(1).Any(p => new[] { "hant", "tw", "hk", "mo" }.Contains(p.ToLowerInvariant()));
                return traditional ? TraditionalChinese : SimplifiedChinese;
            }
            return language == "nb" ? "no" : language;
        }

        /// A code is only ever put into a web address, so anything but letters and a hyphen is refused.
        public static bool IsCode(string text)
        {
            return text.Length > 0 && text.Length <= MaxCodeLength && text.All(c => (c < 128 && char.IsLetter(c)) || c == TagSeparator);
        }

        /// Written without spaces between the words.
        public static bool IsSpaced(string code)
        {
            return code != SimplifiedChinese && code != TraditionalChinese && code != Japanese;
        }

        /// True for a letter of the alphabet the language is written in.
        public static bool Writes(string code, char letter)
        {
            if (!char.IsLetter(letter)) return false;
            char[] ranges = LetterRanges[AlphabetOf(code)];
            for (int i = 0; i < ranges.Length; i += 2)
                if (letter >= ranges[i] && letter <= ranges[i + 1]) return true;
            return false;
        }

        /// The recognition of one language cannot read the other: the alphabets differ. Only then is a line of the wrong
        /// language read as nonsense and can be told from a real one; the words must stand apart for that.
        public static bool WrittenApart(LanguagePair languages)
        {
            return AlphabetOf(languages.Source) != AlphabetOf(languages.Target) && IsSpaced(languages.Source) && IsSpaced(languages.Target);
        }

        static Alphabet AlphabetOf(string code)
        {
            Alphabet alphabet;
            return Alphabets.TryGetValue(code, out alphabet) ? alphabet : Alphabet.Latin;
        }

        /// The recognition language of Windows for a source code; null when its pack is not installed.
        public static string RecognizerFor(string source, IEnumerable<string> installedTags)
        {
            return installedTags.FirstOrDefault(tag => CodeOf(tag) == source);
        }

        /// The source list of the settings: what Windows can read, and the chosen language even when its pack is missing.
        public static List<string> SourceChoices(IEnumerable<string> installedTags, string chosen)
        {
            var codes = installedTags.Select(CodeOf).Distinct().ToList();
            if (!codes.Contains(chosen)) codes.Insert(0, chosen);
            return codes;
        }
    }
}
