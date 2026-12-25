namespace ScreenTranslate
{
    public enum PinnedStep { Skip, Recompose, Translate, Clear }

    /// Decides what a pinned area does after each look at the screen, so that it reads and translates only when needed.
    public sealed class PinnedLogic
    {
        /// The translation services are free and unpaid: they are not asked more often than this.
        public const int MinTranslateGapMs = 1500;
        const ulong HashStart = 14695981039346656037;
        const ulong HashPrime = 1099511628211;

        long? settledPicture;
        long? lastAskedMs;
        string shownText;

        /// Tells the logic which text is already translated on the screen when the area gets pinned.
        public void Seed(string text)
        {
            shownText = text;
        }

        /// False while the picture is the one that was dealt with at the last look.
        public bool NeedsReading(long picture)
        {
            return settledPicture != picture;
        }

        /// text: what was read in the picture, empty when there is no text.
        public PinnedStep Decide(long picture, string text, long nowMs)
        {
            if (text == shownText || text.Length == 0)
            {
                bool wasEmpty = string.IsNullOrEmpty(shownText);
                settledPicture = picture;
                shownText = text;
                if (text.Length > 0) return PinnedStep.Recompose;
                return wasEmpty ? PinnedStep.Skip : PinnedStep.Clear;
            }
            // The picture stays unsettled, so the next look reads it again: after the pause, or after a failed request.
            if (lastAskedMs.HasValue && nowMs - lastAskedMs.Value < MinTranslateGapMs) return PinnedStep.Skip;
            lastAskedMs = nowMs;
            return PinnedStep.Translate;
        }

        /// The translation of this text has arrived and is on the screen.
        public void Shown(long picture, string text)
        {
            settledPicture = picture;
            shownText = text;
        }

        /// A number that is the same for the same pixels (FNV-1a).
        public static long Hash(byte[] bytes)
        {
            ulong hash = HashStart;
            foreach (byte one in bytes) hash = unchecked((hash ^ one) * HashPrime);
            return unchecked((long)hash);
        }
    }
}
