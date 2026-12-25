using System;
using System.Collections.Generic;
using System.Text;
using System.Web.Script.Serialization;

namespace ScreenTranslate
{
    /// Reads the answers of the translation services. Any unexpected shape is a FormatException.
    public static class ResponseParsers
    {
        const int HttpOk = 200;
        const string ZeroWidthSpace = "\u200B";

        /// Google puts invisible spaces into some answers; they get in the way after copying.
        static string Tidy(string text)
        {
            return text.Replace(ZeroWidthSpace, "").Trim();
        }

        static object Read(string json)
        {
            try { return new JavaScriptSerializer().DeserializeObject(json); }
            catch (ArgumentException e) { throw new FormatException("not JSON", e); }
            catch (InvalidOperationException e) { throw new FormatException("not JSON", e); }
        }

        /// ["text", ...] or [["text", "en"], ...]: one entry per requested text.
        public static string[] ParseGoogleBatch(string json, int expectedCount)
        {
            var items = Read(json) as object[];
            if (items == null || items.Length != expectedCount) throw new FormatException("unexpected batch answer");
            var result = new string[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                var pair = items[i] as object[];
                result[i] = (pair != null && pair.Length > 0 ? pair[0] : items[i]) as string;
                if (result[i] == null) throw new FormatException("batch entry is not text");
                result[i] = Tidy(result[i]);
            }
            return result;
        }

        /// [[["translated sentence", "source sentence", ...], ...], ...]
        public static string ParseGoogleSingle(string json)
        {
            var root = Read(json) as object[];
            var sentences = root != null && root.Length > 0 ? root[0] as object[] : null;
            if (sentences == null) throw new FormatException("unexpected single answer");
            var text = new StringBuilder();
            foreach (var sentence in sentences)
            {
                var parts = sentence as object[];
                if (parts != null && parts.Length > 0 && parts[0] is string) text.Append((string)parts[0]);
            }
            if (text.Length == 0) throw new FormatException("single answer has no text");
            return Tidy(text.ToString());
        }

        /// {"responseData": {"translatedText": "..."}, "responseStatus": 200}
        public static string ParseMyMemory(string json)
        {
            var root = Read(json) as Dictionary<string, object>;
            object status = null, data = null, text = null;
            if (root == null || !root.TryGetValue("responseStatus", out status) || !root.TryGetValue("responseData", out data))
                throw new FormatException("unexpected MyMemory answer");
            int code;
            if (!int.TryParse(Convert.ToString(status), out code) || code != HttpOk)
                throw new FormatException("MyMemory status " + status);
            var fields = data as Dictionary<string, object>;
            if (fields == null || !fields.TryGetValue("translatedText", out text) || !(text is string))
                throw new FormatException("MyMemory answer has no text");
            return Tidy((string)text);
        }
    }
}
