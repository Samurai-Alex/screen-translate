using System;

namespace ScreenTranslate.Tests
{
    public static class UpdateTests
    {
        const string Page = "https://github.com/someone/screen-translate/releases/tag/v1.2.0";

        static string Answer(string tag, string page)
        {
            return "{\"url\":\"https://api.github.com/x\",\"tag_name\":\"" + tag + "\",\"html_url\":\"" + page + "\",\"assets\":[]}";
        }

        public static void ReleaseGivesVersionAndPage()
        {
            Release release = UpdateInfo.Parse(Answer("v1.2.0", Page));
            Check.Equal(new Version(1, 2, 0, 0), release.Version);
            Check.Equal(Page, release.Page);
            Check.Equal("1.2.0", UpdateInfo.Label(release.Version));
        }

        public static void ShortTagsAreFilledWithZeros()
        {
            Check.Equal(new Version(1, 2, 0, 0), UpdateInfo.Parse(Answer("1.2", Page)).Version);
            Check.Equal(new Version(2, 0, 0, 0), UpdateInfo.Parse(Answer("V2", Page)).Version);
            Check.Equal(new Version(1, 2, 3, 4), UpdateInfo.Parse(Answer("v1.2.3.4", Page)).Version);
        }

        public static void OnlyAGitHubPageIsOffered()
        {
            foreach (string foreign in new[] { "https://evil.example/download", "http://github.com/a/b", "https://github.com.evil.example/a", "file:///C:/x.exe", "" })
                Check.True(UpdateInfo.Parse(Answer("v9.0", foreign)) == null, foreign);
        }

        public static void AnswersThatAreNotAReleaseGiveNothing()
        {
            foreach (string answer in new[] { "", "not json", "[]", "{\"message\":\"Not Found\"}", Answer("latest", Page), Answer("v1.x", Page), "{\"tag_name\":5,\"html_url\":7}" })
                Check.True(UpdateInfo.Parse(answer) == null, answer);
        }

        public static void OnlyAHigherVersionIsNewer()
        {
            var current = new Version(1, 1, 0, 0);
            Check.True(UpdateInfo.IsNewer(new Version(1, 2, 0, 0), current), "1.2 over 1.1");
            Check.True(UpdateInfo.IsNewer(new Version(1, 1, 1, 0), current), "1.1.1 over 1.1");
            Check.True(!UpdateInfo.IsNewer(new Version(1, 1, 0, 0), current), "the same");
            Check.True(!UpdateInfo.IsNewer(new Version(1, 0, 9, 0), current), "older");
            Check.True(!UpdateInfo.IsNewer(UpdateInfo.Parse(Answer("v1.1", Page)).Version, current), "short tag of the same version");
        }
    }
}
