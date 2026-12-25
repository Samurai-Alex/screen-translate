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
