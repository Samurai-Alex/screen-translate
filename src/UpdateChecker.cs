using System;
using System.Net.Http;
using System.Reflection;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace ScreenTranslate
{
    /// Asks GitHub soon after the start and then once a day whether a newer version has been published.
    /// Nothing about the user or the texts is sent: it is one request for a public page.
    sealed class UpdateChecker : IDisposable
    {
        const string LatestReleaseUrl = "https://api.github.com/repos/Samurai-Alex/screen-translate/releases/latest";
        const string UserAgent = "ScreenTranslate";
        const int TimeoutSeconds = 10;
        // Not at once: right after the start of Windows the network is often not ready yet.
        const int FirstCheckMs = 60 * 1000;
        const int NextCheckMs = 24 * 60 * 60 * 1000;

        static readonly HttpClient Http = CreateClient();
        static readonly Version Current = Assembly.GetExecutingAssembly().GetName().Version;

        readonly Timer timer = new Timer { Interval = FirstCheckMs };
        Version offered = Current;

        /// Gets each release that is newer than this program and than the one offered before.
        public event Action<Release> Found;

        public UpdateChecker()
        {
            timer.Tick += (s, e) =>
            {
                timer.Interval = NextCheckMs;
                Check();
            };
            timer.Start();
        }

        static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(TimeoutSeconds) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
            return client;
        }

        /// Null when there is no answer or no release: no internet, no published version yet.
        public static async Task<Release> LatestAsync(string address)
        {
            try { return UpdateInfo.Parse(await Http.GetStringAsync(address)); }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException) { return null; }
        }

        async void Check()
        {
            Release latest = await LatestAsync(LatestReleaseUrl);
            if (latest == null || !UpdateInfo.IsNewer(latest.Version, offered)) return;
            offered = latest.Version;
            if (Found != null) Found(latest);
        }

        public void Dispose()
        {
            timer.Dispose();
        }
    }
}
