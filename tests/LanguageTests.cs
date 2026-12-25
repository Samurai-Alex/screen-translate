using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace ScreenTranslate.Tests
{
    public static class LanguageTests
    {
        static void Near(float expected, float actual, string what)
        {
            Check.True(Math.Abs(expected - actual) < 0.01f, what + ": " + actual);
        }

        public static void RecognizerTagsBecomeTranslatorCodes()
        {
            Check.Equal("en", Languages.CodeOf("en-GB"));
            Check.Equal("ru", Languages.CodeOf("ru"));
            Check.Equal("zh-CN", Languages.CodeOf("zh-Hans-CN"));
            Check.Equal("zh-TW", Languages.CodeOf("zh-Hant-TW"));
            Check.Equal("zh-TW", Languages.CodeOf("zh-HK"));
            Check.Equal("sr", Languages.CodeOf("sr-Cyrl-RS"));
            Check.Equal("no", Languages.CodeOf("nb"));
        }

        public static void EveryTargetHasARussianName()
        {
            foreach (string code in Languages.Targets)
                Check.True(Languages.NameOf(code) != code, "name of " + code);
            Check.True(Languages.Targets.Contains(Languages.DefaultTarget), "default target is in the list");
            Check.Equal("xx", Languages.NameOf("xx"), "an unknown code is shown as it is");
        }

        public static void SourceChoicesAreTheInstalledOnesWithoutRepeats()
        {
            var choices = Languages.SourceChoices(new[] { "en-GB", "en-US", "pl", "ru" }, "en");
            Check.Equal("en,pl,ru", string.Join(",", choices));
        }

        public static void ChosenSourceStaysInTheListWhenItsPackIsMissing()
        {
            var choices = Languages.SourceChoices(new[] { "pl" }, "en");
            Check.Equal("en,pl", string.Join(",", choices));
        }

        public static void RecognizerIsFoundByTheSourceCode()
        {
            Check.Equal("en-GB", Languages.RecognizerFor("en", new[] { "pl", "en-GB", "en-US" }));
            Check.Equal(null, Languages.RecognizerFor("ja", new[] { "pl", "en-GB" }));
        }

        public static void SettingsKeepTheLanguages()
        {
            var s = Settings.Parse("");
            Check.Equal("en", s.Source);
            Check.Equal("ru", s.Target);
            s.Source = "pl";
            s.Target = "uk";
            var parsed = Settings.Parse(s.Serialize());
            Check.Equal("pl", parsed.Source);
            Check.Equal("uk", parsed.Target);
        }

        public static void SettingsIgnoreBrokenLanguages()
        {
            var s = Settings.Parse("source=<script>\r\ntarget=klingon\r\n");
            Check.Equal("en", s.Source);
            Check.Equal("ru", s.Target);
        }

        public static void CyrillicTailsAndTallLettersCountForTheFontSize()
        {
            const float fontPx = 20f;
            // "р" and "у" hang below the line like "p" and "y"; "б" is as tall as "b".
            Near(fontPx, TextBlocks.EstimateFontPx("сорока", fontPx * 0.7f), "tail only");
            Near(fontPx, TextBlocks.EstimateFontPx("собака", fontPx * 0.72f), "tall only");
            Near(fontPx, TextBlocks.EstimateFontPx("сосна", fontPx * 0.5f), "neither");
        }

        public static void AccentedLettersAreTall()
        {
            const float fontPx = 20f;
            Near(fontPx, TextBlocks.EstimateFontPx("móc", fontPx * 0.72f), "accent above");
            Near(fontPx, TextBlocks.EstimateFontPx("są", fontPx * 0.7f), "hook below");
        }

        public static void HieroglyphsFillTheirSquare()
        {
            const float fontPx = 20f;
            Near(fontPx, TextBlocks.EstimateFontPx("設定", fontPx * 0.88f), "hieroglyphs");
        }

        public static void WordsOfSpacelessLanguagesJoinWithoutSpaces()
        {
            var row = new List<OcrWord>
            {
                new OcrWord("設", new RectangleF(0, 0, 20, 20)),
                new OcrWord("定", new RectangleF(22, 0, 20, 20)),
            };
            Check.Equal("設定", TextBlocks.Lines(new[] { row }, false)[0].Text);
            Check.Equal("設 定", TextBlocks.Lines(new[] { row })[0].Text);
        }

        public static void WrappedSpacelessLinesJoinWithoutSpaces()
        {
            var blocks = TextBlocks.Group(new[]
            {
                new OcrLine("これは長い文章の", new RectangleF(0, 0, 200, 20), 20),
                new OcrLine("続きです。", new RectangleF(0, 24, 120, 20), 20),
                new OcrLine("別の行", new RectangleF(0, 48, 80, 20), 20),
            }, false);
            Check.Equal(2, blocks.Count, "blocks");
            Check.Equal("これは長い文章の続きです。", blocks[0].Text);
        }

        public static void EveryLanguageKnowsItsOwnLetters()
        {
            Check.True(Languages.Writes("ru", 'я') && Languages.Writes("uk", 'ї') && Languages.Writes("en", 'q') && Languages.Writes("pl", 'ł'), "own letters");
            Check.True(!Languages.Writes("ru", 'q') && !Languages.Writes("en", 'я') && !Languages.Writes("en", '7') && !Languages.Writes("ru", '-'), "foreign letters, digits and marks");
            Check.True(Languages.Writes("el", 'λ') && Languages.Writes("ja", 'の') && Languages.Writes("ja", '語') && Languages.Writes("ko", '한'), "other alphabets");
        }

        public static void LanguagesAreToldApartOnlyByDifferentAlphabetsWithSpaces()
        {
            Check.True(Languages.WrittenApart(new LanguagePair("en", "ru")), "Latin and Cyrillic");
            Check.True(Languages.WrittenApart(new LanguagePair("ru", "en")), "Cyrillic and Latin");
            Check.True(!Languages.WrittenApart(new LanguagePair("en", "pl")), "both Latin");
            Check.True(!Languages.WrittenApart(new LanguagePair("ru", "uk")), "both Cyrillic");
            Check.True(!Languages.WrittenApart(new LanguagePair("ja", "ru")), "no spaces between the words");
        }
    }
}
