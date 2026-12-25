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
            return new OcrLine(text, new RectangleF(x, y, w, h));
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
            Check.Equal(14f, blocks[0].LineHeight);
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
        static int[] Pixels(params KeyValuePair<Color, int>[] parts)
        {
            var list = new List<int>();
            foreach (var part in parts)
                for (int i = 0; i < part.Value; i++) list.Add(part.Key.ToArgb());
            return list.ToArray();
        }

        static KeyValuePair<Color, int> Of(Color c, int count)
        {
            return new KeyValuePair<Color, int>(c, count);
        }

        public static void DarkTextOnLightBackground()
        {
            var colors = ColorPicker.Pick(Pixels(Of(Color.White, 800), Of(Color.FromArgb(128, 128, 128), 50), Of(Color.Black, 150)));
            Check.Equal(Color.White.ToArgb(), colors.Background.ToArgb());
            Check.Equal(Color.Black.ToArgb(), colors.Foreground.ToArgb());
        }

        public static void LightTextOnDarkBackground()
        {
            var dark = Color.FromArgb(32, 32, 32);
            var light = Color.FromArgb(224, 224, 224);
            var colors = ColorPicker.Pick(Pixels(Of(dark, 900), Of(light, 100)));
            Check.Equal(dark.ToArgb(), colors.Background.ToArgb());
            Check.Equal(light.ToArgb(), colors.Foreground.ToArgb());
        }

        public static void UniformAreaGetsReadableFallback()
        {
            var colors = ColorPicker.Pick(Pixels(Of(Color.White, 100)));
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "fallback contrast on white");
            colors = ColorPicker.Pick(Pixels(Of(Color.Black, 100)));
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "fallback contrast on black");
        }

        public static void RareSpeckIsNotTextColour()
        {
            var colors = ColorPicker.Pick(Pixels(Of(Color.White, 995), Of(Color.Black, 2), Of(Color.FromArgb(200, 200, 200), 3)));
            Check.True(colors.Foreground.ToArgb() != Color.Black.ToArgb(), "two stray pixels are not the text colour");
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "still readable");
        }

        public static void EmptyAreaDoesNotThrow()
        {
            var colors = ColorPicker.Pick(new int[0]);
            Check.True(ColorPicker.Contrast(colors.Background, colors.Foreground) >= ColorPicker.MinContrast, "defaults readable");
        }
    }

    public static class OverlayLayoutTests
    {
        const float CharWidthPerFont = 0.5f;
        const float LineSpacingPerFont = 1.2f;

        static SizeF Measure(string text, float fontPx, float maxWidth)
        {
            float total = text.Length * fontPx * CharWidthPerFont;
            int lines = Math.Max(1, (int)Math.Ceiling(total / maxWidth));
            return new SizeF(Math.Min(total, maxWidth), lines * fontPx * LineSpacingPerFont);
        }

        static LayoutInput Block(string text, float x, float y, float w, float h, float lineHeight)
        {
            return new LayoutInput { Text = text, Box = new RectangleF(x, y, w, h), LineHeight = lineHeight };
        }

        public static void ShortTextKeepsPlaceAndSize()
        {
            var result = OverlayLayout.Arrange(300, 100, new[] { Block("Сохранить", 10, 20, 100, 20, 20) }, Measure, 1f);
            var placed = result.Blocks[0];
            Check.Equal(20f * OverlayLayout.FontPerLineHeight, placed.FontPx);
            Check.Equal(10f, placed.Rect.Left);
            float boxCentre = 20 + 20 / 2f;
            Check.True(Math.Abs(placed.Rect.Top + placed.Rect.Height / 2 - boxCentre) < 0.01f, "centred on the original line");
            Check.Equal(new SizeF(300, 100), result.Size);
        }

        public static void LongTextShrinksToMinimumFontAndGrowsDown()
        {
            var result = OverlayLayout.Arrange(200, 30, new[] { Block(new string('я', 200), 0, 0, 200, 14, 14) }, Measure, 1f);
            var placed = result.Blocks[0];
            Check.Equal(OverlayLayout.MinFontPx, placed.FontPx);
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

        public static void NeighbourOnTheSameRowLimitsWidth()
        {
            var result = OverlayLayout.Arrange(400, 30, new[]
            {
                Block(new string('я', 60), 0, 0, 50, 14, 14),
                Block("Да", 150, 0, 30, 14, 14),
            }, Measure, 1f);
            Check.True(result.Blocks[0].Rect.Right <= 150, "first block stops before its neighbour");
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
            Check.Equal(TriggerButton.Back, s.Button);
            Check.True(s.Autostart, "autostart on by default");
        }

        public static void RoundTrip()
        {
            var s = new Settings { Button = TriggerButton.Forward, Autostart = false };
            var parsed = Settings.Parse(s.Serialize());
            Check.Equal(TriggerButton.Forward, parsed.Button);
            Check.True(!parsed.Autostart, "autostart off kept");
        }

        public static void UnknownAndBrokenLinesAreIgnored()
        {
            var s = Settings.Parse("colour=green\r\nbutton=sideways\r\nnonsense\r\nautostart=off\r\n");
            Check.Equal(TriggerButton.Back, s.Button);
            Check.True(!s.Autostart, "valid line still applied");
        }
    }
}
