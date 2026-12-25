using System;
using System.Diagnostics;
using System.Drawing;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// Keeps the translation over one area of the screen and follows the text there: subtitles, a chat, a game dialogue.
    sealed class PinnedArea : IDisposable
    {
        const int LookEveryMs = 1000;

        readonly Rectangle selection;
        readonly LanguagePair languages;
        readonly PinnedLogic logic = new PinnedLogic();
        readonly PinnedOverlay window = new PinnedOverlay();
        readonly Timer timer = new Timer { Interval = LookEveryMs };
        readonly Stopwatch clock = Stopwatch.StartNew();
        string[] translations;
        bool looking;
        bool closed;

        /// Raised when the user has unpinned the area.
        public event Action Unpinned;

        /// Gets the place of the area after a text was copied from its menu.
        public event Action<Rectangle> Copied;

        /// shown: the translation that is on the screen at the moment of pinning.
        public PinnedArea(Rectangle selection, LanguagePair languages, OverlayContent shown)
        {
            this.selection = selection;
            this.languages = languages;
            translations = shown.Translations;
            logic.Seed(shown.Original);
            window.Copied += () => { if (Copied != null) Copied(window.Bounds); };
            window.FormClosed += (s, e) =>
            {
                closed = true;
                timer.Stop();
                if (Unpinned != null) Unpinned();
            };
            window.Show(shown.WithoutBackground());
            timer.Tick += (s, e) => Look();
            timer.Start();
        }

        async void Look()
        {
            if (looking) return;
            looking = true;
            try
            {
                using (Bitmap capture = ScreenCapture.Grab(selection))
                {
                    long picture = PinnedLogic.Hash(ScreenCapture.ReadBytes(capture));
                    if (!logic.NeedsReading(picture)) return;
                    Reading reading = await Pipeline.ReadAsync(capture, languages.Source);
                    string text = reading.Original;
                    switch (logic.Decide(picture, text, clock.ElapsedMilliseconds))
                    {
                        case PinnedStep.Clear:
                            Show(OverlayContent.Empty(selection));
                            break;
                        case PinnedStep.Recompose:
                            Show(Pipeline.Compose(selection, capture, reading, translations, 0, false));
                            break;
                        case PinnedStep.Translate:
                            var asked = Stopwatch.StartNew();
                            translations = await Translator.TranslateAsync(reading.Texts, languages);
                            logic.Shown(picture, text);
                            Show(Pipeline.Compose(selection, capture, reading, translations, asked.ElapsedMilliseconds, false));
                            break;
                    }
                }
            }
            // A look that failed (no internet, the locked screen cannot be captured) keeps the old picture;
            // the next look tries again. An area pinned for hours must not end the program.
            catch (Exception) { }
            finally
            {
                looking = false;
            }
        }

        void Show(OverlayContent content)
        {
            // The answer may arrive after the area was unpinned.
            if (!closed) window.Show(content);
        }

        public void Dispose()
        {
            timer.Dispose();
            window.Close();
        }
    }
}
