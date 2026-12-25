using System;
using System.Linq;

namespace ScreenTranslate.Tests
{
    public static class HistoryTests
    {
        static readonly DateTime Noon = new DateTime(2026, 12, 25, 12, 0, 0);

        public static void NewestComesFirst()
        {
            var store = new HistoryStore();
            Check.True(store.Add("one", "odin", Noon), "first added");
            Check.True(store.Add("two", "dva", Noon.AddMinutes(1)), "second added");
            Check.Equal("two|one", string.Join("|", store.Entries.Select(e => e.Original)));
        }

        public static void SameTextTwiceInARowIsKeptOnce()
        {
            var store = new HistoryStore();
            store.Add("one", "odin", Noon);
            Check.True(!store.Add("one", "odin", Noon.AddMinutes(1)), "repeat skipped");
            Check.True(store.Add("one", "jeden", Noon.AddMinutes(2)), "same text into another language is new");
            Check.Equal(2, store.Entries.Count);
        }

        public static void OnlyTheLastThirtyAreKept()
        {
            var store = new HistoryStore();
            for (int i = 0; i < HistoryStore.MaxEntries + 5; i++) store.Add("text " + i, "t", Noon);
            Check.Equal(HistoryStore.MaxEntries, store.Entries.Count);
            Check.Equal("text 34", store.Entries[0].Original);
            Check.Equal("text 5", store.Entries[HistoryStore.MaxEntries - 1].Original);
        }

        public static void RoundTripKeepsQuotesLineBreaksAndCyrillic()
        {
            var store = new HistoryStore();
            store.Add("He said \"hi\"\r\nsecond line", "Он сказал «привет»\r\nвторая строка", Noon);
            var read = HistoryStore.Parse(store.Serialize());
            Check.Equal(1, read.Entries.Count);
            Check.Equal("He said \"hi\"\r\nsecond line", read.Entries[0].Original);
            Check.Equal("Он сказал «привет»\r\nвторая строка", read.Entries[0].Translation);
            Check.Equal("12:00", HistoryStore.ShortTime(read.Entries[0], Noon.AddHours(3)));
        }

        public static void BrokenFileGivesAnEmptyHistory()
        {
            foreach (string broken in new[] { "", "not json", "{\"a\":1}", "[1,2]", "[{\"Original\":null}]", "[null]" })
                Check.Equal(0, HistoryStore.Parse(broken).Entries.Count, broken);
        }

        public static void ClearEmptiesIt()
        {
            var store = new HistoryStore();
            store.Add("one", "odin", Noon);
            store.Clear();
            Check.Equal(0, store.Entries.Count);
        }

        public static void TimeIsShortForTodayAndADateBefore()
        {
            var store = new HistoryStore();
            store.Add("one", "odin", new DateTime(2026, 12, 24, 23, 59, 0));
            Check.Equal("24.12", HistoryStore.ShortTime(store.Entries[0], Noon));
            Check.Equal("", HistoryStore.ShortTime(new HistoryEntry { Time = "yesterday" }, Noon), "unreadable time");
        }

        public static void TextIsShownOnOneLine()
        {
            Check.Equal("first second third", HistoryStore.OneLine("first\r\nsecond\n  third "));
        }
    }
}
