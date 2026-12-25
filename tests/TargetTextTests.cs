using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate.Tests
{
    /// The readings in these tests are what the English and the Russian recognition of Windows really gave for one picture.
    public static class TargetTextTests
    {
        const float RowPx = 40, LineHeightPx = 16;

        static readonly HashSet<string> English = new HashSet<string>
        {
            "open", "the", "file", "menu", "and", "choose", "save", "keep", "your", "changes", "settings", "mope", "home", "copy", "esc",
        };

        static readonly HashSet<string> Russian = new HashSet<string>
        {
            "откройте", "меню", "файла", "выберите", "пункт", "чтобы", "сохранить", "изменения", "нажмите", "отмена", "море", "ноте", "сору", "или", "туре",
        };

        static WrittenLanguage Language(string code, HashSet<string> dictionary)
        {
            Func<ICollection<string>, ISet<string>> realWords = null;
            if (dictionary != null) realWords = words => new HashSet<string>(words.Where(dictionary.Contains));
            return new WrittenLanguage(letter => Languages.Writes(code, letter), realWords);
        }

        static OcrLine Line(int row, string text, float left = 20, float width = 400)
        {
            return new OcrLine(text, new RectangleF(left, row * RowPx, width, LineHeightPx), LineHeightPx);
        }

        static string Translated(IReadOnlyList<OcrLine> source, IReadOnlyList<OcrLine> target, bool dictionaries = true)
        {
            SplitLines split = TargetText.Split(source, target,
                Language("en", dictionaries ? English : null), Language("ru", dictionaries ? Russian : null));
            return string.Join("|", split.Translate.Select(l => l.Text));
        }

        public static void RussianSentenceReadAsLatinNonsenseIsLeftAlone()
        {
            var source = new[] { Line(0, "OTKpoVITe Mei-iHO Qanna", 20, 160), Line(0, "Bb16epMTe nyHKT, UT06bl coxpaHVITb \"3MeHeHV1ß.", 200, 330) };
            var target = new[] { Line(0, "Откройте меню файла и выберите пункт, чтобы сохранить изменения.", 20, 510) };
            Check.Equal("", Translated(source, target));
        }

        public static void EnglishSentenceIsTranslatedThoughSomeWordsLookRussian()
        {
            var source = new[] { Line(0, "Open the file menu and choose Save to keep your changes.") };
            var target = new[] { Line(0, "Ореп the file тепи and choose Save to Кеер your changes.") };
            Check.Equal(source[0].Text, Translated(source, target));
        }

        public static void RussianLineWithAnEnglishWordIsLeftAlone()
        {
            var source = new[] { Line(0, "HaxMMTe Save UT06bl coxpaHVITb") };
            var target = new[] { Line(0, "Нажмите Save чтобы сохранить") };
            Check.Equal("", Translated(source, target));
        }

        public static void UntouchedLinesAreGivenAsTheTargetRecognitionReadThem()
        {
            // The English recognition saw only the end of the Russian line; the place of the whole line is what must stay free.
            var source = new[] { Line(0, "Mei-iHO Qanna", 105, 160), Line(1, "Settings") };
            var target = new[] { Line(0, "Откройте меню файла", 20, 250), Line(1, "Settings") };
            SplitLines split = TargetText.Split(source, target, Language("en", English), Language("ru", Russian));
            Check.Equal("Откройте меню файла", string.Join("|", split.Untouched.Select(l => l.Text)));
            Check.Equal(20f, split.Untouched[0].Box.Left);
            Check.Equal("Settings", string.Join("|", split.Translate.Select(l => l.Text)));
        }

        public static void UnclearPiecesOfOnePlaceAreSettledTogether()
        {
            // "Ko" and "T" are the two pieces of "Кот"; each piece alone is nearer to another clear line.
            var source = new[] { Line(0, "Open the file menu", 20, 150), Line(1, "Ko", 20, 20), Line(1, "T", 300, 10), Line(2, "OTKpoVITe Mei-iHO Qanna", 300, 200) };
            var target = new[] { Line(0, "Ореп the file тепи", 20, 150), Line(1, "Кот", 20, 290), Line(2, "Откройте меню файла", 300, 200) };
            SplitLines split = TargetText.Split(source, target, Language("en", English), Language("ru", Russian));
            Check.True(split.Translate.Count == 1 || split.Translate.Count == 3, "both pieces go the same way: " + split.Translate.Count);
        }

        public static void EachLineIsJudgedOnItsOwn()
        {
            var source = new[] { Line(0, "Settings"), Line(1, "OTMeHa"), Line(2, "Open the file menu") };
            var target = new[] { Line(0, "Settings"), Line(1, "Отмена"), Line(2, "Ореп the file тепи") };
            Check.Equal("Settings|Open the file menu", Translated(source, target));
        }

        public static void EnglishLabelThatOnlyLooksRussianIsTranslated()
        {
            // "Ореп" is made of Russian letters but is no Russian word.
            Check.Equal("Open", Translated(new[] { Line(0, "Open") }, new[] { Line(0, "Ореп") }));
        }

        public static void WordThatIsRealInBothLanguagesFollowsTheNearestClearLine()
        {
            var russianAbove = new[] { Line(0, "OTKpoVITe Mei-iHO Qanna"), Line(1, "Mope"), Line(9, "Open the file menu") };
            var theirs = new[] { Line(0, "Откройте меню файла"), Line(1, "Море"), Line(9, "Ореп the file тепи") };
            Check.Equal("Open the file menu", Translated(russianAbove, theirs), "next to Russian text");

            var englishAbove = new[] { Line(0, "Open the file menu"), Line(1, "Home"), Line(9, "OTKpoVITe Mei-iHO Qanna") };
            theirs = new[] { Line(0, "Ореп the file тепи"), Line(1, "Ноте"), Line(9, "Откройте меню файла") };
            Check.Equal("Open the file menu|Home", Translated(englishAbove, theirs), "next to English text");
        }

        public static void UnclearLineWithNothingAroundIsTranslated()
        {
            Check.Equal("Copy", Translated(new[] { Line(0, "Copy") }, new[] { Line(0, "Сору") }), "real in both");
            Check.Equal("GitHub", Translated(new[] { Line(0, "GitHub") }, new[] { Line(0, "GitHub") }), "real in neither");
        }

        public static void ShortWordsProveNothing()
        {
            // Both recognitions make up one- and two-letter words: "Home" came out as "Ho me" and "но те".
            Check.Equal("Ho me", Translated(new[] { Line(0, "Ho me") }, new[] { Line(0, "но те") }));
        }

        public static void WordsAreLookedUpInSmallLetters()
        {
            Check.Equal("", Translated(new[] { Line(0, "OTMEHA") }, new[] { Line(0, "ОТМЕНА") }), "capitals");
            Check.Equal("SAVE", Translated(new[] { Line(0, "SAVE") }, new[] { Line(0, "SAVE") }), "capitals of the source");
        }

        public static void NameNoDictionaryKnowsIsTranslatedWhenBothReadItInSourceLetters()
        {
            // The Russian recognition writes Latin letters too, and it wrote them here: the line next to it does not matter.
            var source = new[] { Line(0, "OTKpoVITe Mei-iHO Qanna"), Line(1, "GitHub") };
            var target = new[] { Line(0, "Откройте меню файла"), Line(1, "GitHub") };
            Check.Equal("GitHub", Translated(source, target));
        }

        public static void PiecesOfOneLineAreJudgedTogether()
        {
            // The English recognition cut the Russian line in two, and "Esc" alone is an English word.
            var source = new[] { Line(0, "HaxMMTe Enter, UT06bl coxpaHVITb", 20, 300), Line(0, "Esc", 400, 30) };
            var target = new[] { Line(0, "Нажмите Enter, чтобы сохранить, или Esc", 20, 410) };
            Check.Equal("", Translated(source, target));
        }

        public static void WordBrokenIntoShortPiecesIsUnclear()
        {
            // "Type" was read as "Ty pe" and as the Russian word "Туре": the English reading is not worse, it is only cut.
            var source = new[] { Line(0, "Open the file menu"), Line(1, "Ty pe") };
            var target = new[] { Line(0, "Ореп the file тепи"), Line(1, "Туре") };
            Check.Equal("Open the file menu|Ty pe", Translated(source, target));
        }

        public static void DictionaryIsAskedOncePerLanguage()
        {
            // Opening a dictionary of Windows takes longer than reading the picture.
            int questions = 0;
            Func<ICollection<string>, ISet<string>> counting = words =>
            {
                questions++;
                return new HashSet<string>(words.Where(w => English.Contains(w) || Russian.Contains(w)));
            };
            var english = new WrittenLanguage(letter => Languages.Writes("en", letter), counting);
            var russian = new WrittenLanguage(letter => Languages.Writes("ru", letter), counting);
            var source = new[] { Line(0, "Settings"), Line(1, "OTMeHa"), Line(2, "Open the file menu") };
            var target = new[] { Line(0, "Settings"), Line(1, "Отмена"), Line(2, "Ореп the file тепи") };
            Check.Equal(2, TargetText.Split(source, target, english, russian).Translate.Count, "lines");
            Check.Equal(2, questions, "questions");
        }

        public static void DictionaryIsNotAskedAboutNothing()
        {
            // The dictionaries of Windows refuse an empty question.
            Func<ICollection<string>, ISet<string>> strict = words =>
            {
                if (words.Count == 0) throw new ArgumentException("no words");
                return new HashSet<string>(words.Where(English.Contains));
            };
            var english = new WrittenLanguage(letter => Languages.Writes("en", letter), strict);
            var russian = new WrittenLanguage(letter => Languages.Writes("ru", letter), strict);
            SplitLines split = TargetText.Split(new[] { Line(0, "Settings") }, new[] { Line(0, "Settings") }, english, russian);
            Check.Equal(1, split.Translate.Count);
        }

        public static void LineOnlyTheSourceRecognitionSawIsTranslated()
        {
            var source = new[] { Line(0, "Settings"), Line(1, "Save") };
            Check.Equal("Settings|Save", Translated(source, new[] { Line(0, "Settings") }));
        }

        public static void ReadingsAreMatchedByPlace()
        {
            // The Russian reading stands in another column of the same row, so it says nothing about this line.
            var source = new[] { Line(0, "Settings", 20, 100) };
            var target = new[] { Line(0, "Откройте меню файла", 300, 200) };
            Check.Equal("Settings", Translated(source, target));
        }

        public static void WithoutDictionariesTheLookOfTheWordsDecides()
        {
            var source = new[] { Line(0, "OTMeHa"), Line(1, "Settings"), Line(2, "HaxMMTe Save UT06bl coxpaHVITb") };
            var target = new[] { Line(0, "Отмена"), Line(1, "Settings"), Line(2, "Нажмите Save чтобы сохранить") };
            Check.Equal("Settings", Translated(source, target, false));
        }

        public static void OneMissingDictionaryMeansNoneIsUsed()
        {
            // The empty Russian dictionary would call every word unreal. It is not asked while the English one is missing:
            // both readings are judged the same way.
            SplitLines split = TargetText.Split(new[] { Line(0, "OTMeHa") }, new[] { Line(0, "Отмена") }, Language("en", null), Language("ru", new HashSet<string>()));
            Check.Equal(0, split.Translate.Count);
        }
    }
}
