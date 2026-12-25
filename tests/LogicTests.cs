using System;
using System.Collections.Generic;
using System.Drawing;

namespace ScreenTranslate.Tests
{
    public static class GestureLogicTests
    {
        public static void ClickWithoutMoveReplaysClick()
        {
            var g = new GestureLogic();
            var down = g.TriggerDown(new Point(100, 100));
            Check.True(down.Swallow, "down swallowed");
            Check.Equal(GestureSignal.None, down.Signal);
            var up = g.TriggerUp(new Point(100, 100));
            Check.True(up.Swallow, "up swallowed");
            Check.Equal(GestureSignal.ReplayClick, up.Signal);
        }

        public static void SmallJitterIsStillAClick()
        {
            var g = new GestureLogic();
            g.TriggerDown(new Point(100, 100));
            var move = g.Move(new Point(103, 102));
            Check.True(!move.Swallow, "moves are never swallowed");
            Check.Equal(GestureSignal.None, move.Signal);
            Check.Equal(GestureSignal.ReplayClick, g.TriggerUp(new Point(103, 102)).Signal);
        }

        public static void DragBeginsUpdatesAndCompletes()
        {
            var g = new GestureLogic();
            g.TriggerDown(new Point(100, 100));
            Check.Equal(GestureSignal.Begin, g.Move(new Point(120, 130)).Signal);
            Check.Equal(GestureSignal.Update, g.Move(new Point(200, 180)).Signal);
            Check.Equal(new Rectangle(100, 100, 100, 80), g.Selection);
            var up = g.TriggerUp(new Point(200, 180));
            Check.True(up.Swallow, "up swallowed");
            Check.Equal(GestureSignal.Complete, up.Signal);
            Check.Equal(new Rectangle(100, 100, 100, 80), g.Selection, "selection kept after completion");
        }

        public static void DragUpLeftGivesNormalizedRectangle()
        {
            var g = new GestureLogic();
            g.TriggerDown(new Point(200, 200));
            g.Move(new Point(150, 120));
            Check.Equal(new Rectangle(150, 120, 50, 80), g.Selection);
        }

        public static void TinySelectionIsCancelled()
        {
            var g = new GestureLogic();
            g.TriggerDown(new Point(100, 100));
            Check.Equal(GestureSignal.Begin, g.Move(new Point(110, 103)).Signal);
            Check.Equal(GestureSignal.Cancel, g.TriggerUp(new Point(110, 103)).Signal);
        }

        public static void IdleEventsPassThrough()
        {
            var g = new GestureLogic();
            var move = g.Move(new Point(5, 5));
            Check.True(!move.Swallow && move.Signal == GestureSignal.None, "idle move passes");
            var up = g.TriggerUp(new Point(5, 5));
            Check.True(!up.Swallow && up.Signal == GestureSignal.None, "idle up passes");
        }

        public static void ResetReturnsToIdle()
        {
            var g = new GestureLogic();
            g.TriggerDown(new Point(1, 1));
            g.Reset();
            Check.True(!g.TriggerUp(new Point(1, 1)).Swallow, "up after reset passes");
        }
    }

    public static class TextBlocksTests
    {
        static OcrLine Line(string text, float x, float y, float w, float h)
        {
            return new OcrLine(text, new RectangleF(x, y, w, h), h);
        }

        static OcrWord Word(string text, float x, float y, float w, float h)
        {
            return new OcrWord(text, new RectangleF(x, y, w, h));
        }

        public static void LabelsInOneRowAreSplitAtWideGaps()
        {
            var lines = TextBlocks.Lines(new[]
            {
                new[] { Word("File", 10, 10, 22, 10), Word("Edit", 50, 10, 22, 10), Word("View", 90, 10, 26, 10) },
            });
            Check.Equal(3, lines.Count);
            Check.Equal("Edit", lines[1].Text);
            Check.Equal(3, TextBlocks.Group(lines).Count, "blocks");
        }

        public static void WordsOfOnePhraseStayTogether()
        {
            var lines = TextBlocks.Lines(new[]
            {
                new[] { Word("Save", 10, 10, 26, 10), Word("changes", 40, 10, 44, 10) },
            });
            Check.Equal(1, lines.Count);
            Check.Equal("Save changes", lines[0].Text);
            Check.Equal(new RectangleF(10, 10, 74, 10), lines[0].Box);
        }

        public static void FontSizeDoesNotDependOnLettersBelowTheLine()
        {
            const float fontPx = 12f;
            float withTail = TextBlocks.EstimateFontPx("Advanced settings", fontPx * 0.92f);
            float withoutTail = TextBlocks.EstimateFontPx("Hardware acceleration", fontPx * 0.72f);
            float lowOnly = TextBlocks.EstimateFontPx("see more", fontPx * 0.5f);
            Check.True(Math.Abs(withTail - fontPx) < 0.01f, "with descenders: " + withTail);
            Check.True(Math.Abs(withoutTail - fontPx) < 0.01f, "without descenders: " + withoutTail);
            Check.True(Math.Abs(lowOnly - fontPx) < 0.01f, "small letters only: " + lowOnly);
        }

        public static void SecondReadingAddsOnlyNewLines()
        {
            var first = new[] { Line("Open recent files", 10, 10, 100, 12) };
            var second = new[] { Line("Open recent flles", 11, 11, 99, 11), Line("Cancel", 300, 10, 40, 12) };
            var merged = TextBlocks.MergePasses(first, second);
            Check.Equal(2, merged.Count);
            Check.Equal("Open recent files", merged[0].Text);
            Check.Equal("Cancel", merged[1].Text);
        }

        public static void MenuItemsStaySeparate()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("File", 10, 10, 30, 12),
                Line("Open recent", 10, 27, 80, 12),
                Line("Settings", 10, 44, 60, 12),
            });
            Check.Equal(3, blocks.Count);
            Check.Equal("Open recent", blocks[1].Text);
        }

        public static void WrappedParagraphMerges()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("The quick brown fox jumps over", 10, 10, 300, 14),
                Line("the lazy dog and keeps running.", 10, 30, 290, 14),
            });
            Check.Equal(1, blocks.Count);
            Check.Equal("The quick brown fox jumps over the lazy dog and keeps running.", blocks[0].Text);
            Check.Equal(new RectangleF(10, 10, 300, 34), blocks[0].Box);
            Check.Equal(14f, blocks[0].FontPx);
        }

        public static void ParagraphSurvivesALabelBesideIt()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("The quick brown fox jumps over", 10, 10, 300, 14),
                Line("Cancel", 500, 10, 50, 14),
                Line("the lazy dog and keeps running.", 10, 30, 290, 14),
            });
            Check.Equal(2, blocks.Count);
            Check.Equal("The quick brown fox jumps over the lazy dog and keeps running.", blocks[0].Text);
        }

        public static void NearlyEqualFontSizesBecomeEqual()
        {
            var blocks = new List<TextBlock>
            {
                new TextBlock { Text = "a", FontPx = 11.4f },
                new TextBlock { Text = "b", FontPx = 15f },
                new TextBlock { Text = "c", FontPx = 12.6f },
                new TextBlock { Text = "d", FontPx = 12f },
                new TextBlock { Text = "e", FontPx = 34f },
            };
            TextBlocks.UnifyFontSizes(blocks);
            Check.Equal(12f, blocks[0].FontPx);
            Check.Equal(12f, blocks[2].FontPx);
            Check.Equal(12f, blocks[3].FontPx);
            Check.Equal(15f, blocks[1].FontPx);
            Check.Equal(34f, blocks[4].FontPx);
        }

        public static void MergedBlockKnowsItWasWrapped()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("The quick brown fox jumps over", 10, 10, 300, 14),
                Line("the lazy dog and keeps running.", 10, 30, 290, 14),
                Line("Cancel", 10, 90, 50, 14),
            });
            Check.True(blocks[0].Wrapped, "paragraph");
            Check.True(!blocks[1].Wrapped, "single label");
        }

        public static void LongLineContinuesIntoCapitalisedLine()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("Please save all of your work before", 10, 10, 300, 14),
                Line("Windows restarts the computer.", 10, 30, 260, 14),
            });
            Check.Equal(1, blocks.Count);
        }

        public static void SentenceEndStartsNewBlock()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("This is the first full sentence.", 10, 10, 300, 14),
                Line("Another one starts here now.", 10, 30, 280, 14),
            });
            Check.Equal(2, blocks.Count);
        }

        public static void HyphenatedWordIsJoined()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("This option enables auto-", 10, 10, 300, 14),
                Line("matic updates for all users", 10, 30, 280, 14),
            });
            Check.Equal(1, blocks.Count);
            Check.Equal("This option enables automatic updates for all users", blocks[0].Text);
        }

        public static void DifferentTextSizesSplit()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("Welcome back to the new settings page", 10, 10, 500, 30),
                Line("choose what you want to change", 10, 50, 250, 12),
            });
            Check.Equal(2, blocks.Count);
        }

        public static void FarApartLinesSplit()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("The quick brown fox jumps over", 10, 10, 300, 14),
                Line("the lazy dog and keeps running.", 10, 60, 290, 14),
            });
            Check.Equal(2, blocks.Count);
        }

        public static void LinesWithoutLettersAreDropped()
        {
            var blocks = TextBlocks.Group(new[]
            {
                Line("12:45", 10, 10, 40, 12),
                Line("100 %", 10, 30, 40, 12),
            });
            Check.Equal(0, blocks.Count);
        }
    }

    public static class ResponseParsersTests
    {
        public static void GoogleBatchReturnsOneTextPerRequest()
        {
            var result = ResponseParsers.ParseGoogleBatch("[\"Файл\",\"Открыть недавнее\"]", 2);
            Check.Equal(2, result.Length);
            Check.Equal("Открыть недавнее", result[1]);
        }

        public static void GoogleBatchAcceptsTextWithDetectedLanguage()
        {
            var result = ResponseParsers.ParseGoogleBatch("[[\"Файл\",\"en\"]]", 1);
            Check.Equal("Файл", result[0]);
        }

        public static void InvisibleSpacesAreRemoved()
        {
            var result = ResponseParsers.ParseGoogleBatch("[\"не исчезнет, \u200b\u200bперезагрузите \"]", 1);
            Check.Equal("не исчезнет, перезагрузите", result[0]);
        }

        public static void GoogleBatchRejectsWrongCount()
        {
            Check.Throws(() => ResponseParsers.ParseGoogleBatch("[\"Файл\"]", 2), "count mismatch");
            Check.Throws(() => ResponseParsers.ParseGoogleBatch("{\"error\":1}", 1), "not an array");
        }

        public static void GoogleSingleJoinsSentences()
        {
            string json = "[[[\"Привет. \",\"Hello. \",null,null,10],[\"Мир\",\"World\",null,null,10]],null,\"en\"]";
            Check.Equal("Привет. Мир", ResponseParsers.ParseGoogleSingle(json));
        }

        public static void GoogleSingleRejectsOtherShapes()
        {
            Check.Throws(() => ResponseParsers.ParseGoogleSingle("[]"), "empty array");
        }

        public static void MyMemoryReturnsText()
        {
            string json = "{\"responseData\":{\"translatedText\":\"Сохранить\",\"match\":1},\"responseStatus\":200}";
            Check.Equal("Сохранить", ResponseParsers.ParseMyMemory(json));
        }

        public static void MyMemoryRejectsErrorStatus()
        {
            string json = "{\"responseData\":{\"translatedText\":\"LIMIT REACHED\"},\"responseStatus\":429}";
            Check.Throws(() => ResponseParsers.ParseMyMemory(json), "status 429");
            string textStatus = "{\"responseData\":{\"translatedText\":\"INVALID\"},\"responseStatus\":\"403\"}";
            Check.Throws(() => ResponseParsers.ParseMyMemory(textStatus), "status as text");
        }
    }

    public static class ColorPickerTests
    {
        const int Width = 40;
        const int Height = 20;
        const int InnerLeft = 5;
        const int InnerTop = 5;
        const int InnerWidth = 30;

        /// A background with "letters" inside: the given counts of pixels in the given colours.
        static int[] Picture(Func<int, Color> background, params KeyValuePair<Color, int>[] letters)
        {
            var pixels = new int[Width * Height];
            for (int i = 0; i < pixels.Length; i++) pixels[i] = background(i).ToArgb();
            int n = 0;
            foreach (var part in letters)
                for (int i = 0; i < part.Value; i++, n++)
                    pixels[(InnerTop + n / InnerWidth) * Width + InnerLeft + n % InnerWidth] = part.Key.ToArgb();
            return pixels;
        }

        static KeyValuePair<Color, int> Of(Color c, int count)
        {
            return new KeyValuePair<Color, int>(c, count);
        }

        public static void DarkTextOnLightBackground()
        {
            var colors = ColorPicker.Pick(Picture(i => Color.White, Of(Color.Black, 150), Of(Color.FromArgb(128, 128, 128), 50)), Width);
            Check.Equal(Color.White.ToArgb(), colors.Background.ToArgb());
            Check.Equal(Color.Black.ToArgb(), colors.Foreground.ToArgb());
        }

        public static void LightTextOnDarkBackground()
        {
            var dark = Color.FromArgb(32, 32, 32);
            var light = Color.FromArgb(224, 224, 224);
            var colors = ColorPicker.Pick(Picture(i => dark, Of(light, 100)), Width);
            Check.Equal(dark.ToArgb(), colors.Background.ToArgb());
            Check.Equal(light.ToArgb(), colors.Foreground.ToArgb());
        }

        public static void ColouredEdgesOfSmoothedLettersDoNotTintTheText()
        {
            var colors = ColorPicker.Pick(Picture(i => Color.White,
                Of(Color.FromArgb(150, 30, 30), 40), Of(Color.FromArgb(30, 30, 150), 40), Of(Color.Black, 20)), Width);
            Check.Equal(Color.Black.ToArgb(), colors.Foreground.ToArgb());
        }

        public static void ShadowUnderLightTextIsNotTheTextColour()
        {
            var mid = Color.FromArgb(120, 110, 90);
            var colors = ColorPicker.Pick(Picture(i => mid, Of(Color.White, 200), Of(Color.Black, 60)), Width);
            Check.Equal(Color.White.ToArgb(), colors.Foreground.ToArgb());
        }

        public static void WhiteTextOnAPictureIsNotTakenForBackground()
        {
            Func<int, Color> photo = i => Color.FromArgb(100 + i * 7 % 100, 60 + i * 13 % 80, 40 + i * 5 % 60);
            var colors = ColorPicker.Pick(Picture(photo, Of(Color.White, 250)), Width);
            Check.Equal(Color.White.ToArgb(), colors.Foreground.ToArgb());
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "readable on the picture");
        }

        public static void UniformAreaGetsReadableFallback()
        {
            var colors = ColorPicker.Pick(Picture(i => Color.White), Width);
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "fallback contrast on white");
            colors = ColorPicker.Pick(Picture(i => Color.Black), Width);
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "fallback contrast on black");
        }

        public static void RareSpeckIsNotTextColour()
        {
            var colors = ColorPicker.Pick(Picture(i => Color.White, Of(Color.Black, 2)), Width);
            Check.True(colors.Foreground.ToArgb() != Color.Black.ToArgb(), "two stray pixels are not the text colour");
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "still readable");
        }

        public static void EmptyAreaDoesNotThrow()
        {
            var colors = ColorPicker.Pick(new int[0], 0);
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "defaults readable");
        }
    }

    public static class OverlayLayoutTests
    {
        const float CharWidthPerFont = 0.5f;
        const float LineSpacingPerFont = 1.2f;

        static SizeF Measure(LayoutInput block, float fontPx, float maxWidth)
        {
            float total = block.Text.Length * fontPx * CharWidthPerFont;
            int lines = Math.Max(1, (int)Math.Ceiling(total / maxWidth));
            return new SizeF(Math.Min(total, maxWidth), lines * fontPx * LineSpacingPerFont);
        }

        static LayoutInput Block(string text, float x, float y, float w, float h, float fontPx)
        {
            return new LayoutInput { Text = text, Box = new RectangleF(x, y, w, h), FontPx = fontPx };
        }

        public static void ShortTextKeepsPlaceAndSize()
        {
            var result = OverlayLayout.Arrange(300, 100, new[] { Block("Сохранить", 10, 20, 100, 20, 20) }, Measure, 1f);
            var placed = result.Blocks[0];
            Check.Equal(20f, placed.FontPx);
            Check.Equal(10f, placed.Rect.Left);
            float boxCentre = 20 + 20 / 2f;
            Check.True(Math.Abs(placed.Rect.Top + placed.Rect.Height / 2 - boxCentre) < 0.01f, "centred on the original line");
            Check.Equal(new SizeF(300, 100), result.Size);
        }

        public static void LongTextShrinksOnlyALittleAndGrowsDown()
        {
            var result = OverlayLayout.Arrange(200, 30, new[] { Block(new string('я', 200), 0, 0, 200, 14, 14) }, Measure, 1f);
            var placed = result.Blocks[0];
            Check.Equal(14f * OverlayLayout.MaxShrink, placed.FontPx);
            Check.True(placed.Rect.Height > 14, "text grew below the original box");
            Check.True(result.Size.Height >= placed.Rect.Bottom, "window covers the text");
        }

        public static void MinimumFontScalesWithDpi()
        {
            var result = OverlayLayout.Arrange(200, 30, new[] { Block(new string('я', 200), 0, 0, 200, 14, 14) }, Measure, 1.5f);
            Check.Equal(OverlayLayout.MinFontPx * 1.5f, result.Blocks[0].FontPx);
        }

        public static void OverflowPushesNextBlockDown()
        {
            var result = OverlayLayout.Arrange(200, 60, new[]
            {
                Block(new string('я', 200), 0, 0, 200, 14, 14),
                Block("Да", 0, 20, 30, 14, 14),
            }, Measure, 1f);
            Check.True(result.Blocks[1].Rect.Top >= result.Blocks[0].Rect.Bottom, "second block starts below the first");
            Check.Equal(1, result.Blocks[1].SourceIndex);
        }

        public static void LabelShrinksALittleToStayBeforeItsNeighbour()
        {
            var result = OverlayLayout.Arrange(400, 30, new[]
            {
                Block(new string('я', 22), 0, 0, 50, 14, 14),
                Block("Да", 150, 0, 30, 14, 14),
            }, Measure, 1f);
            Check.True(result.Blocks[0].FontPx < 14f, "font reduced");
            Check.True(result.Blocks[0].Rect.Right <= 150, "first label ends before its neighbour");
            Check.Equal(150f, result.Blocks[1].Rect.Left, "neighbour stays in place");
        }

        public static void LabelThatCannotFitPushesItsNeighbourRight()
        {
            var result = OverlayLayout.Arrange(400, 30, new[]
            {
                Block("Да", 150, 0, 30, 14, 14),
                Block(new string('я', 60), 0, 0, 50, 14, 14),
            }, Measure, 1f);
            PlacedBlock longLabel = result.Blocks.Find(b => b.SourceIndex == 1);
            PlacedBlock neighbour = result.Blocks.Find(b => b.SourceIndex == 0);
            Check.Equal(14f * OverlayLayout.MaxShrink * LineSpacingPerFont, longLabel.Rect.Height, "stays on one line");
            Check.True(neighbour.Rect.Left >= longLabel.Rect.Right, "neighbour moved to the right of it");
            Check.True(result.Size.Width >= neighbour.Rect.Right, "window covers the moved label");
        }

        public static void ParagraphKeepsItsOriginalWidth()
        {
            var paragraph = Block(new string('я', 100), 10, 10, 200, 60, 14);
            paragraph.Wrapped = true;
            var result = OverlayLayout.Arrange(600, 100, new[] { paragraph }, Measure, 1f);
            Check.True(result.Blocks[0].Rect.Width <= 200, "not wider than the original paragraph");
        }

        static LayoutInput Untouched(float x, float y, float w, float h)
        {
            return new LayoutInput { Text = "", Box = new RectangleF(x, y, w, h), FontPx = h, Untouched = true };
        }

        /// An untouched line is a piece of the picture: it has no text to measure.
        static SizeF MeasureTexts(LayoutInput block, float fontPx, float maxWidth)
        {
            if (block.Untouched) throw new Exception("an untouched line was measured");
            return Measure(block, fontPx, maxWidth);
        }

        public static void UntouchedLineKeepsItsPlaceAndSize()
        {
            var result = OverlayLayout.Arrange(400, 30, new[] { Block("Да", 0, 0, 30, 14, 14), Untouched(150, 0, 80, 14) }, MeasureTexts, 1f);
            Check.Equal(new RectangleF(150, 0, 80, 14), result.Blocks.Find(b => b.SourceIndex == 1).Rect);
        }

        public static void LabelThatCannotFitMovesTheUntouchedLineBesideIt()
        {
            var result = OverlayLayout.Arrange(400, 30, new[] { Untouched(150, 0, 80, 14), Block(new string('я', 60), 0, 0, 50, 14, 14) }, MeasureTexts, 1f);
            PlacedBlock untouched = result.Blocks.Find(b => b.SourceIndex == 0);
            Check.True(untouched.Rect.Left >= result.Blocks.Find(b => b.SourceIndex == 1).Rect.Right, "moved to the right of the label");
            Check.Equal(new SizeF(80, 14), untouched.Rect.Size, "keeps its size");
            Check.Equal(new RectangleF(150, 0, 80, 14), untouched.SourceBox, "remembers where it was");
        }

        public static void ParagraphThatGrewMovesTheUntouchedLineBelowIt()
        {
            var result = OverlayLayout.Arrange(200, 60, new[] { Block(new string('я', 200), 0, 0, 200, 14, 14), Untouched(0, 20, 120, 14) }, MeasureTexts, 1f);
            Check.True(result.Blocks[1].Rect.Top >= result.Blocks[0].Rect.Bottom, "moved below the paragraph");
            Check.Equal(new SizeF(120, 14), result.Blocks[1].Rect.Size, "keeps its size");
        }

        public static void BlocksAreOrderedTopToBottom()
        {
            var result = OverlayLayout.Arrange(400, 100, new[]
            {
                Block("Низ", 0, 60, 50, 14, 14),
                Block("Верх", 0, 10, 50, 14, 14),
            }, Measure, 1f);
            Check.Equal(1, result.Blocks[0].SourceIndex);
            Check.Equal(0, result.Blocks[1].SourceIndex);
        }
    }

    public static class SettingsTests
    {
        public static void DefaultsWhenEmpty()
        {
            var s = Settings.Parse("");
            Check.Equal(Trigger.Default, s.Trigger);
            Check.Equal(TriggerButton.Back, s.Trigger.Button);
            Check.True(s.Autostart, "autostart on by default");
        }

        public static void RoundTrip()
        {
            var s = new Settings { Trigger = new Trigger(TriggerButton.Forward), Autostart = false };
            var parsed = Settings.Parse(s.Serialize());
            Check.Equal(TriggerButton.Forward, parsed.Trigger.Button);
            Check.True(!parsed.Autostart, "autostart off kept");
        }

        public static void KeyTriggerRoundTrip()
        {
            var s = new Settings { Trigger = new Trigger(KeyQ, KeyModifiers.Ctrl | KeyModifiers.Alt) };
            Check.Equal(s.Trigger, Settings.Parse(s.Serialize()).Trigger);
        }

        public static void UnknownAndBrokenLinesAreIgnored()
        {
            var s = Settings.Parse("colour=green\r\ntrigger=sideways\r\nnonsense\r\nautostart=off\r\n");
            Check.Equal(Trigger.Default, s.Trigger);
            Check.True(!s.Autostart, "valid line still applied");
        }

        const int KeyQ = 0x51;
    }

    public static class TriggerTests
    {
        const int KeyQ = 0x51, KeyF8 = 0x77, LeftCtrl = 0xA2, LeftWin = 0x5B;

        static Trigger Parsed(string text)
        {
            Trigger t;
            Check.True(Trigger.TryParse(text, out t), "parses: " + text);
            return t;
        }

        static void Rejected(string text)
        {
            Trigger t;
            Check.True(!Trigger.TryParse(text, out t), "rejected: " + text);
            Check.Equal(Trigger.Default, t, "default left after: " + text);
        }

        public static void MouseButtonsParse()
        {
            Check.Equal(TriggerButton.Back, Parsed("back").Button);
            Check.Equal(TriggerButton.Forward, Parsed("Forward").Button);
            Check.Equal(TriggerButton.Middle, Parsed("middle").Button);
            Check.Equal("middle", new Trigger(TriggerButton.Middle).ToString());
        }

        public static void KeysAndModifiersParse()
        {
            Check.Equal(new Trigger(KeyF8, KeyModifiers.None), Parsed("119"));
            Check.Equal(new Trigger(KeyQ, KeyModifiers.Ctrl | KeyModifiers.Shift), Parsed("shift+ctrl+81"));
            Check.Equal(new Trigger(0, KeyModifiers.Ctrl | KeyModifiers.Alt), Parsed("ctrl+alt"));
            Check.Equal("ctrl+alt+81", new Trigger(KeyQ, KeyModifiers.Alt | KeyModifiers.Ctrl).ToString());
        }

        public static void BadValuesAreRejected()
        {
            foreach (string text in new[] { "", "none", "3", "back, forward", "ctrl", "ctrl+", "ctrl+none", "81+82", "ctrl+0", "999", "1" })
                Rejected(text);
        }

        public static void OneModifierAloneIsNotATrigger()
        {
            Check.True(!new Trigger(0, KeyModifiers.Alt).IsValid, "alt alone");
            Check.True(new Trigger(0, KeyModifiers.Alt | KeyModifiers.Shift).IsValid, "two modifiers");
        }

        public static void ModifierWindowsAndEscapeKeysCannotBeTheKey()
        {
            Check.True(!new Trigger(LeftCtrl, KeyModifiers.Alt).IsValid, "ctrl as the key");
            Check.True(!new Trigger(LeftWin, KeyModifiers.None).IsValid, "windows key");
            Check.True(!new Trigger(VirtualKeys.Escape, KeyModifiers.Ctrl).IsValid, "escape");
        }
    }

    public static class KeyTriggerLogicTests
    {
        const int KeyQ = 0x51, KeyW = 0x57, LeftCtrl = 0xA2, RightCtrl = 0xA3, LeftAlt = 0xA4, LeftShift = 0xA0;
        const KeyModifiers CtrlAlt = KeyModifiers.Ctrl | KeyModifiers.Alt;

        static void Expect(bool swallow, KeySignal signal, KeyResult actual, string what)
        {
            Check.Equal(signal, actual.Signal, what);
            Check.Equal(swallow, actual.Swallow, what + " swallow");
        }

        public static void KeyWithModifiersIsHeldBackFromDownToUp()
        {
            var logic = new KeyTriggerLogic(new Trigger(KeyQ, KeyModifiers.Ctrl));
            Expect(false, KeySignal.None, logic.Down(LeftCtrl, KeyModifiers.None), "modifier passes");
            Expect(true, KeySignal.TriggerDown, logic.Down(KeyQ, KeyModifiers.Ctrl), "key down");
            Expect(true, KeySignal.None, logic.Down(KeyQ, KeyModifiers.Ctrl), "repeat");
            Expect(false, KeySignal.None, logic.Up(LeftCtrl), "modifier released first");
            Expect(true, KeySignal.TriggerUp, logic.Up(KeyQ), "key up");
            Expect(false, KeySignal.None, logic.Up(KeyQ), "stray up");
        }

        public static void KeyWithOtherModifiersIsNotTheTrigger()
        {
            var logic = new KeyTriggerLogic(new Trigger(KeyQ, KeyModifiers.Ctrl));
            Expect(false, KeySignal.None, logic.Down(KeyQ, KeyModifiers.None), "no modifier");
            Expect(false, KeySignal.None, logic.Down(KeyQ, KeyModifiers.Ctrl | KeyModifiers.Shift), "extra modifier");
            Expect(false, KeySignal.None, logic.Down(KeyW, KeyModifiers.Ctrl), "other key");
            Expect(false, KeySignal.None, logic.Up(KeyQ), "up of a passed key");
        }

        public static void ModifiersAloneStartWhenTheLastOneGoesDown()
        {
            var logic = new KeyTriggerLogic(new Trigger(0, CtrlAlt));
            Expect(false, KeySignal.None, logic.Down(LeftCtrl, KeyModifiers.None), "first modifier");
            Expect(false, KeySignal.TriggerDown, logic.Down(LeftAlt, KeyModifiers.Ctrl), "second modifier");
            Expect(false, KeySignal.None, logic.Down(LeftAlt, CtrlAlt), "repeat");
            Expect(false, KeySignal.TriggerUp, logic.Up(LeftCtrl), "either one released");
            Expect(false, KeySignal.None, logic.Up(LeftAlt), "the other released");
        }

        public static void ModifiersAloneNeedExactlyTheSet()
        {
            var logic = new KeyTriggerLogic(new Trigger(0, CtrlAlt));
            Expect(false, KeySignal.None, logic.Down(LeftAlt, KeyModifiers.Ctrl | KeyModifiers.Shift), "extra modifier held");
            Expect(false, KeySignal.None, logic.Down(RightCtrl, CtrlAlt), "already complete before");
        }

        public static void AnotherKeyWithModifiersAloneCancelsUntilRelease()
        {
            var logic = new KeyTriggerLogic(new Trigger(0, CtrlAlt));
            logic.Down(LeftAlt, KeyModifiers.Ctrl);
            Expect(false, KeySignal.Cancel, logic.Down(KeyQ, CtrlAlt), "shortcut key");
            Expect(false, KeySignal.None, logic.Down(KeyW, CtrlAlt), "second key");
            Expect(false, KeySignal.None, logic.Down(LeftAlt, CtrlAlt), "repeat does not start again");
            Expect(false, KeySignal.None, logic.Up(LeftAlt), "release after cancel");
            Expect(false, KeySignal.TriggerDown, logic.Down(LeftAlt, KeyModifiers.Ctrl), "fresh press works again");
        }

        public static void ExtraModifierCancelsModifiersAlone()
        {
            var logic = new KeyTriggerLogic(new Trigger(0, CtrlAlt));
            logic.Down(LeftAlt, KeyModifiers.Ctrl);
            Expect(false, KeySignal.Cancel, logic.Down(LeftShift, CtrlAlt), "third modifier");
        }

        public static void CancelKeepsTheKeyHiddenButEndsWithoutSignal()
        {
            var logic = new KeyTriggerLogic(new Trigger(KeyQ, KeyModifiers.None));
            logic.Down(KeyQ, KeyModifiers.None);
            logic.Cancel();
            Expect(true, KeySignal.None, logic.Down(KeyQ, KeyModifiers.None), "repeat after cancel");
            Expect(true, KeySignal.None, logic.Up(KeyQ), "up after cancel");
            Expect(true, KeySignal.TriggerDown, logic.Down(KeyQ, KeyModifiers.None), "next press");
        }

        public static void CancelWhenNothingIsHeldChangesNothing()
        {
            var logic = new KeyTriggerLogic(new Trigger(KeyQ, KeyModifiers.None));
            logic.Cancel();
            Expect(true, KeySignal.TriggerDown, logic.Down(KeyQ, KeyModifiers.None), "press");
        }
    }
}
