namespace ScreenTranslate.Tests
{
    public static class PinnedTests
    {
        const long PictureA = 11, PictureB = 22, PictureC = 33;
        const long Gap = PinnedLogic.MinTranslateGapMs;

        public static void SamePictureIsNotReadAgain()
        {
            var logic = new PinnedLogic();
            logic.Seed("hello");
            Check.True(logic.NeedsReading(PictureA), "first look");
            Check.Equal(PinnedStep.Recompose, logic.Decide(PictureA, "hello", 0));
            Check.True(!logic.NeedsReading(PictureA), "nothing moved");
            Check.True(logic.NeedsReading(PictureB), "the picture changed");
        }

        public static void NewTextIsTranslatedAndRetriedUntilItIsShown()
        {
            var logic = new PinnedLogic();
            logic.Seed("hello");
            Check.Equal(PinnedStep.Translate, logic.Decide(PictureA, "goodbye", 0));
            Check.True(logic.NeedsReading(PictureA), "the translation has not arrived yet");
            Check.Equal(PinnedStep.Skip, logic.Decide(PictureA, "goodbye", Gap - 1), "too soon to ask again");
            Check.Equal(PinnedStep.Translate, logic.Decide(PictureA, "goodbye", Gap), "asked again after a failure");
            logic.Shown(PictureA, "goodbye");
            Check.True(!logic.NeedsReading(PictureA), "shown");
            Check.Equal(PinnedStep.Recompose, logic.Decide(PictureB, "goodbye", Gap + 1));
        }

        public static void TranslationsAreNotAskedTooOften()
        {
            var logic = new PinnedLogic();
            Check.Equal(PinnedStep.Translate, logic.Decide(PictureA, "one", 5000), "nothing was asked before");
            logic.Shown(PictureA, "one");
            Check.Equal(PinnedStep.Skip, logic.Decide(PictureB, "two", 5000 + Gap - 1));
            Check.True(logic.NeedsReading(PictureB), "the skipped picture is looked at again");
            Check.Equal(PinnedStep.Translate, logic.Decide(PictureB, "two", 5000 + Gap));
        }

        public static void TextThatWentAwayClearsTheAreaOnce()
        {
            var logic = new PinnedLogic();
            logic.Seed("hello");
            Check.Equal(PinnedStep.Clear, logic.Decide(PictureA, "", 0));
            Check.True(!logic.NeedsReading(PictureA), "empty picture is settled");
            Check.Equal(PinnedStep.Skip, logic.Decide(PictureB, "", 10), "already empty");
            Check.Equal(PinnedStep.Translate, logic.Decide(PictureC, "hello", 20), "the text came back");
        }

        public static void HashTellsPicturesApart()
        {
            var a = new byte[] { 1, 2, 3, 4 };
            var b = new byte[] { 1, 2, 3, 5 };
            var swapped = new byte[] { 2, 1, 3, 4 };
            Check.Equal(PinnedLogic.Hash(a), PinnedLogic.Hash(new byte[] { 1, 2, 3, 4 }));
            Check.True(PinnedLogic.Hash(a) != PinnedLogic.Hash(b), "one byte differs");
            Check.True(PinnedLogic.Hash(a) != PinnedLogic.Hash(swapped), "the order matters");
        }
    }
}
