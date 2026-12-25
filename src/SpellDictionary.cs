using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;

namespace ScreenTranslate
{
    /// The spelling dictionaries of Windows. They are only asked whether a word exists; nothing is corrected and nothing leaves the PC.
    /// Call it from the thread pool only: an object of Windows must be used on the kind of thread that made it.
    static class SpellDictionary
    {
        const char WordSeparator = '\n';
        const int Found = 0;

        // A dictionary stays open once it was needed: opening one takes several times longer than reading the picture.
        static readonly Dictionary<string, ISpellChecker> Open = new Dictionary<string, ISpellChecker>();

        /// A function that picks the real words out of words in small letters; null when Windows has no dictionary for the language.
        public static Func<ICollection<string>, ISet<string>> For(string code)
        {
            ISpellChecker checker;
            lock (Open)
            {
                // A missing dictionary is looked for again every time: the user may install the language meanwhile.
                if (!Open.TryGetValue(code, out checker) && (checker = Create(code)) != null) Open[code] = checker;
            }
            if (checker == null) return null;
            return words =>
            {
                lock (Open) return RealWords(checker, words.ToList());
            };
        }

        static ISpellChecker Create(string code)
        {
            try
            {
                var factory = (ISpellCheckerFactory)new SpellCheckerFactory();
                IEnumString all = factory.SupportedLanguages;
                var one = new string[1];
                while (all.Next(1, one, IntPtr.Zero) == Found)
                    if (Languages.CodeOf(one[0]) == code) return factory.CreateSpellChecker(one[0]);
                return null;
            }
            // Windows without the spelling service: the same as no dictionary.
            catch (Exception e) when (e is COMException || e is InvalidCastException) { return null; }
        }

        static ISet<string> RealWords(ISpellChecker checker, List<string> words)
        {
            // All words go in one text: one question to Windows, not one per word.
            var starts = new List<int>();
            var text = new StringBuilder();
            foreach (string word in words)
            {
                starts.Add(text.Length);
                text.Append(word).Append(WordSeparator);
            }

            var real = new HashSet<string>(words);
            IEnumSpellingError errors = checker.Check(text.ToString());
            ISpellingError error;
            while (errors.Next(out error) == Found)
            {
                // The word the error starts in: the last one that begins at or before it.
                int index = starts.BinarySearch((int)error.StartIndex);
                real.Remove(words[index >= 0 ? index : ~index - 1]);
            }
            return real;
        }

        // Each interface is declared up to the last member that is called here, in the order Windows has them.
        [ComImport, Guid("8E018A9D-2415-4677-BF08-794EA61F94BB"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpellCheckerFactory
        {
            IEnumString SupportedLanguages { get; }
            [return: MarshalAs(UnmanagedType.Bool)]
            bool IsSupported([MarshalAs(UnmanagedType.LPWStr)] string languageTag);
            ISpellChecker CreateSpellChecker([MarshalAs(UnmanagedType.LPWStr)] string languageTag);
        }

        [ComImport, Guid("B6FD0B71-E2BC-4653-8D05-F197E412770B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpellChecker
        {
            string LanguageTag { [return: MarshalAs(UnmanagedType.LPWStr)] get; }
            IEnumSpellingError Check([MarshalAs(UnmanagedType.LPWStr)] string text);
        }

        [ComImport, Guid("803E3BD4-2828-4410-8290-418D1D73C762"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface IEnumSpellingError
        {
            [PreserveSig]
            int Next(out ISpellingError error);
        }

        [ComImport, Guid("B7C82D61-FBE8-4B47-9B27-6C0D2E0DE0A3"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        interface ISpellingError
        {
            uint StartIndex { get; }
        }

        [ComImport, Guid("7AB36653-1796-484B-BDFA-E74F1DB7C1DC")]
        class SpellCheckerFactory
        {
        }
    }
}
