using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;

namespace ScreenTranslate
{
    /// Translation through free services that need no key.
    /// The text is sent over the internet; the services are tried in order until one answers.
    static class Translator
    {
        const int TimeoutSeconds = 8;
        const int MyMemoryMaxChars = 500;
        const string UserAgent = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 (KHTML, like Gecko) Chrome/131.0 Safari/537.36";
        const string GoogleBatchUrl = "https://clients5.google.com/translate_a/t?client=dict-chrome-ex&sl={0}&tl={1}";
        const string GoogleSingleUrl = "https://translate.googleapis.com/translate_a/single?client=gtx&dt=t&sl={0}&tl={1}&q=";
        const string MyMemoryUrl = "https://api.mymemory.translated.net/get?langpair={0}|{1}&q=";

        static readonly HttpClient Http = CreateClient();

        static readonly Func<IReadOnlyList<string>, LanguagePair, Task<string[]>>[] Services = { GoogleBatchAsync, GoogleSingleAsync, MyMemoryAsync };

        public static async Task<string[]> TranslateAsync(IReadOnlyList<string> texts, LanguagePair languages)
        {
            Exception last = null;
            foreach (var service in Services)
            {
                try { return await service(texts, languages); }
                catch (Exception e) { last = e; }
            }
            throw new PipelineException(Texts.TranslatorUnavailable, last);
        }

        static HttpClient CreateClient()
        {
            var client = new HttpClient { Timeout = TimeSpan.FromSeconds(TimeoutSeconds) };
            client.DefaultRequestHeaders.TryAddWithoutValidation("User-Agent", UserAgent);
            return client;
        }

        static string Address(string format, LanguagePair languages)
        {
            return string.Format(format, languages.Source, languages.Target);
        }

        static async Task<string[]> GoogleBatchAsync(IReadOnlyList<string> texts, LanguagePair languages)
        {
            var form = new FormUrlEncodedContent(texts.Select(t => new KeyValuePair<string, string>("q", t)));
            using (var response = await Http.PostAsync(Address(GoogleBatchUrl, languages), form))
            {
                response.EnsureSuccessStatusCode();
                return ResponseParsers.ParseGoogleBatch(await response.Content.ReadAsStringAsync(), texts.Count);
            }
        }

        static Task<string[]> GoogleSingleAsync(IReadOnlyList<string> texts, LanguagePair languages)
        {
            string address = Address(GoogleSingleUrl, languages);
            return Task.WhenAll(texts.Select(async t =>
                ResponseParsers.ParseGoogleSingle(await Http.GetStringAsync(address + Uri.EscapeDataString(t)))));
        }

        static Task<string[]> MyMemoryAsync(IReadOnlyList<string> texts, LanguagePair languages)
        {
            if (texts.Any(t => t.Length > MyMemoryMaxChars)) throw new NotSupportedException("text too long for MyMemory");
            string address = Address(MyMemoryUrl, languages);
            return Task.WhenAll(texts.Select(async t =>
                ResponseParsers.ParseMyMemory(await Http.GetStringAsync(address + Uri.EscapeDataString(t)))));
        }
    }
}
