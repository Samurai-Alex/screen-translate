using System;
using System.Collections.Generic;
using System.Web.Script.Serialization;

namespace ScreenTranslate
{
    public sealed class Release
    {
        public Version Version;
        /// The page where the release can be downloaded.
        public string Page;
    }

    /// Reads what GitHub answers about the latest release of the program.
    public static class UpdateInfo
    {
        const string TagKey = "tag_name";
        const string PageKey = "html_url";
        // The page is opened in the browser, so nothing but GitHub itself is accepted.
        const string TrustedPagePrefix = "https://github.com/";
        const int LabelParts = 3;
        static readonly char[] TagPrefix = { 'v', 'V' };

        /// Null when the answer is not a release this program can offer.
        public static Release Parse(string json)
        {
            Dictionary<string, object> answer;
            try { answer = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(json); }
            catch (Exception e) when (e is ArgumentException || e is InvalidOperationException) { return null; }
            if (answer == null) return null;
            object tag, page;
            answer.TryGetValue(TagKey, out tag);
            answer.TryGetValue(PageKey, out page);
            Version version;
            var address = page as string;
            if (!TryReadVersion(tag as string, out version)) return null;
            if (address == null || !address.StartsWith(TrustedPagePrefix, StringComparison.Ordinal)) return null;
            return new Release { Version = version, Page = address };
        }

        /// "v1.2" gives 1.2.0.0.
        static bool TryReadVersion(string tag, out Version version)
        {
            version = null;
            if (tag == null) return false;
            string numbers = tag.TrimStart(TagPrefix);
            int major;
            Version read;
            if (int.TryParse(numbers, out major) && major >= 0) read = new Version(major, 0);
            else if (!Version.TryParse(numbers, out read)) return false;
            // A part that was not written counts as zero, or "1.2" would be older than "1.2.0".
            version = new Version(read.Major, read.Minor, Math.Max(read.Build, 0), Math.Max(read.Revision, 0));
            return true;
        }

        public static bool IsNewer(Version offered, Version current)
        {
            return offered > current;
        }

        /// The version as the user reads it: "1.2.0".
        public static string Label(Version version)
        {
            return version.ToString(LabelParts);
        }
    }
}
