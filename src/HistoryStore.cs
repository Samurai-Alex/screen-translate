using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Web.Script.Serialization;

namespace ScreenTranslate
{
    public sealed class HistoryEntry
    {
        public string Original = "";
        public string Translation = "";
        /// Local time in the sortable form: 2026-12-25T11:42:07.
        public string Time = "";
    }

    /// The last translations, newest first. Kept in a file on this computer only.
    public sealed class HistoryStore
    {
        public const int MaxEntries = 30;
        const string StoredTimeFormat = "s";
        const string TodayFormat = "HH:mm";
        const string EarlierFormat = "dd.MM";
        static readonly char[] LineBreaks = { '\r', '\n' };

        readonly List<HistoryEntry> entries = new List<HistoryEntry>();

        public IReadOnlyList<HistoryEntry> Entries { get { return entries; } }

        /// False when this is the same text as the newest entry, which is then not added again.
        public bool Add(string original, string translation, DateTime when)
        {
            if (entries.Count > 0 && entries[0].Original == original && entries[0].Translation == translation) return false;
            entries.Insert(0, new HistoryEntry
            {
                Original = original,
                Translation = translation,
                Time = when.ToString(StoredTimeFormat, CultureInfo.InvariantCulture),
            });
            if (entries.Count > MaxEntries) entries.RemoveRange(MaxEntries, entries.Count - MaxEntries);
            return true;
        }

        public void Clear()
        {
            entries.Clear();
        }

        /// "11:42" for today, "24.12" for an earlier day.
        public static string ShortTime(HistoryEntry entry, DateTime now)
        {
            DateTime when;
            if (!DateTime.TryParseExact(entry.Time, StoredTimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out when)) return "";
            return when.ToString(when.Date == now.Date ? TodayFormat : EarlierFormat, CultureInfo.InvariantCulture);
        }

        /// A text of several lines as one line for a list row.
        public static string OneLine(string text)
        {
            return string.Join(" ", text.Split(LineBreaks, StringSplitOptions.RemoveEmptyEntries).Select(line => line.Trim()));
        }

        /// A file that cannot be read gives an empty history: it is not worth an error message.
        public static HistoryStore Parse(string json)
        {
            var store = new HistoryStore();
            try
            {
                var read = new JavaScriptSerializer().Deserialize<List<HistoryEntry>>(json);
                if (read != null)
                    store.entries.AddRange(read.Where(IsWhole).Take(MaxEntries));
            }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { }
            return store;
        }

        static bool IsWhole(HistoryEntry entry)
        {
            return entry != null && !string.IsNullOrEmpty(entry.Original) && entry.Translation != null && entry.Time != null;
        }

        public string Serialize()
        {
            return new JavaScriptSerializer().Serialize(entries);
        }

        public static HistoryStore Load(string path)
        {
            return File.Exists(path) ? Parse(File.ReadAllText(path)) : new HistoryStore();
        }

        public void Save(string path)
        {
            File.WriteAllText(path, Serialize());
        }
    }
}
