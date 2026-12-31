using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NoNoStandalone
{
    internal static class HotspotsSelfTest
    {
        private sealed class Fixture : HttpMessageHandler
        {
            public readonly GitHubHotspotFixture GitHub = new GitHubHotspotFixture();
            public int Baidu, Zhihu, Bbc, Hn, Items, Peak;
            public volatile bool Offline, RateLimited, BadFeed, SlowFeed, PauseDomestic, MissingZhihu, NetworkDown;
            public volatile bool GatewayStarted;
            private int inProgress;
            protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
            {
                if (NetworkDown) throw new HttpRequestException("fixture network unavailable");
                if (request.RequestUri.Host == "api.github.com" || request.RequestUri.Host == "github.com")
                    return await GitHub.Respond(request, token);
                string path = request.RequestUri.AbsolutePath;
                if (path.EndsWith("/baidu"))
                {
                    Interlocked.Increment(ref Baidu);
                    if (PauseDomestic) await Task.Delay(180, token);
                    if (Offline) throw new HttpRequestException("fixture offline");
                    if (RateLimited)
                    {
                        var limited = Reply("", (HttpStatusCode)429);
                        limited.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(4));
                        return limited;
                    }
                    string title = GatewayStarted ? "网关启动后的百度样本" : "<b>百度样本</b>";
                    return Reply("{\"sourceId\":\"baidu\",\"items\":[{\"itemId\":\"a\",\"title\":\"" + title + "\",\"url\":\"https://example.com/a\",\"rank\":2},{\"itemId\":\"b\",\"title\":\"重复\",\"url\":\"https://example.com/a#fragment\",\"rank\":3},{\"itemId\":\"unsafe\",\"title\":\"非法地址\",\"url\":\"file:///local\"},{\"itemId\":\"c\",\"title\":\"第二条\",\"url\":\"https://example.com/c\",\"rank\":5}]}");
                }
                if (path.EndsWith("/zhihu"))
                {
                    Interlocked.Increment(ref Zhihu);
                    if (MissingZhihu)
                    {
                        var missing = Reply("", HttpStatusCode.ServiceUnavailable);
                        missing.Headers.Add("X-NoNo-Hotspot-Status", "unconfigured");
                        return missing;
                    }
                    return Reply("{\"sourceId\":\"zhihu\",\"items\":[{\"itemId\":\"z\",\"title\":\"知乎样本\",\"url\":\"https://example.com/z\",\"rank\":1}]}");
                }
                if (path.EndsWith("rss.xml"))
                {
                    Interlocked.Increment(ref Bbc);
                    if (SlowFeed) await Task.Delay(2000, token);
                    if (BadFeed) return Reply("<!DOCTYPE rss [<!ENTITY invalid SYSTEM 'http://localhost/entity'>]><rss>&invalid;</rss>");
                    return Reply("<rss version='2.0'><channel><lastBuildDate>Tue, 30 Dec 2025 08:00:00 GMT</lastBuildDate><item><title>Older</title><link>https://example.com/old</link><pubDate>Mon, 29 Dec 2025 05:00:00 GMT</pubDate></item><item><title>Latest</title><link>https://example.com/new</link><pubDate>Tue, 30 Dec 2025 08:00:00 GMT</pubDate></item></channel></rss>");
                }
                if (path.EndsWith("topstories.json"))
                {
                    Interlocked.Increment(ref Hn);
                    return Reply("[65,212,7,4,5,6,8,9,10,11,12,13,14,15,16,17,18,19,20,21]");
                }
                Interlocked.Increment(ref Items);
                int count = Interlocked.Increment(ref inProgress);
                lock (this) Peak = Math.Max(count, Peak);
                try
                {
                    await Task.Delay(20, token);
                    string id = Path.GetFileNameWithoutExtension(path);
                    if (id == "65") return Reply("{\"type\":\"story\",\"deleted\":true}");
                    return Reply("{\"type\":\"story\",\"title\":\"HN fixture " + id + "\"}");
                }
                finally { Interlocked.Decrement(ref inProgress); }
            }

            private static HttpResponseMessage Reply(string text, HttpStatusCode code = HttpStatusCode.OK) =>
                new HttpResponseMessage(code) { Content = new StringContent(text, Encoding.UTF8) };
        }

        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        private static string Root() => Path.Combine(Path.GetTempPath(), "NoNo-Hotspots-" + Guid.NewGuid().ToString("N"));
        private static string Report(string name) => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name);
        private static HotspotProvider Provider(HttpClient http, Func<DateTimeOffset> now, TimeSpan? budget = null) =>
            new HotspotProvider(http, new Uri("https://gateway.example/"), now, budget);

        public static int Run()
        {
            string root = Root();
            var report = new List<string>();
            int exit = 0;
            try
            {
                RunAsync(root, report).GetAwaiter().GetResult();
                GitHubHotspotsSelfTest.RunAsync(Path.Combine(root, "github"), report).GetAwaiter().GetResult();
            }
            catch (Exception ex) { report.Add("FAIL " + ex); exit = 21; }
            finally { File.WriteAllLines(Report("NoNo-Hotspots.selftest.log"), report); Clean(root); }
            return exit;
        }

        private static async Task RunAsync(string root, List<string> report)
        {
            DateTimeOffset now = DateTimeOffset.UtcNow;
            var fixture = new Fixture();
            using (var http = new HttpClient(fixture))
            {
                HotspotProvider provider = Provider(http, () => now);
                var service = new HotspotService(root, provider, () => now);
                var none = CancellationToken.None;
                Check(service.Read("baidu").status == "empty" && fixture.Baidu == 0, "Initial read did not stay offline");
                var data = await Task.WhenAll(HotspotData.LegacySources.Select(id => service.RefreshAsync(id, false, none)));
                var baidu = data[0];
                Check(baidu.items.Select(item => item.rank).SequenceEqual(new int?[] { 2, 5 }) &&
                    data[1].items[0].title == "知乎样本", "Domestic filtering, labels or ranks");
                Check(data[2].items.Select(item => item.title).SequenceEqual(new[] { "Latest", "Older" }),
                    "BBC timestamp order");
                Check(data[3].items.Length == 15 && data[3].items[0].rank == 2 &&
                    data[3].items[0].url.EndsWith("item?id=212") && fixture.Peak <= 4 && fixture.Peak > 1, "HN rank, fallback or concurrency");
                Check(baidu.items[0].publishedAt == null && HotspotConfig.Gateway("http://example.com") == null &&
                    HotspotData.WebUrl("https://name@example.com") == null &&
                    HotspotConfig.Gateway("http://127.0.0.1:8787/") != null &&
                    HotspotConfig.Gateway("http://localhost:8787/") == null &&
                    HotspotConfig.Gateway("http://127.0.0.1:8181/") == null &&
                    HotspotConfig.Gateway("http://127.0.0.1:8787/other") == null, "Gateway trust boundary or invented publish date");
                report.Add("PASS domestic/rank/dedup/URL, BBC publication order, HN rank/detail concurrency/discussion");

                var restored = new HotspotService(root, provider, () => now);
                Check(restored.Read("baidu").items.Length == 2, "Disk cache was not reloaded");
                await restored.RefreshAsync("baidu", false, none);
                Check(fixture.Baidu == 1, "Fresh auto-refresh fetched again");
                fixture.PauseDomestic = true;
                await Task.WhenAll(restored.RefreshAsync("baidu", true, none), restored.RefreshAsync("baidu", true, none));
                await restored.RefreshAsync("baidu", true, none);
                Check(fixture.Baidu == 2, "Concurrent single-flight or manual cooldown failed");
                int details = fixture.Items;
                await restored.RefreshAsync("hn", true, none);
                Check(fixture.Items == details, "HN detail cache not used");
                report.Add("PASS disk reload, 15-minute freshness, merged manual refresh, 60-second cooldown, HN item cache");

                now = now.AddMinutes(16);
                fixture.PauseDomestic = false;
                fixture.Offline = true;
                fixture.RateLimited = false;
                fixture.BadFeed = true;
                string bbcFile = Path.Combine(root, "bbc.json");
                string originalBbc = File.ReadAllText(bbcFile);
                var mixed = await Task.WhenAll(HotspotData.LegacySources.Take(3).Select(id => restored.RefreshAsync(id, false, none)));
                Check(mixed[0].status == "stale" && mixed[1].status == "ready" && mixed[2].status == "stale" &&
                    File.ReadAllText(bbcFile) == originalBbc, "Source isolation or malformed RSS overwrote cache");
                now = now.AddMinutes(2);
                fixture.Offline = false;
                fixture.RateLimited = true;
                var limit = await restored.RefreshAsync("baidu", true, none);
                int calls = fixture.Baidu;
                now = now.AddMinutes(2);
                await restored.RefreshAsync("baidu", true, none);
                Check(limit.retryAt != null && limit.items.Length == 2 && fixture.Baidu == calls, "Retry-After ignored");
                report.Add("PASS offline/invalid RSS retain old cache; unaffected board refreshes; 429 honors Retry-After");

                now = now.AddHours(25);
                File.WriteAllText(Path.Combine(root, "zhihu.json"), "{broken json");
                fixture.SlowFeed = true;
                fixture.BadFeed = false;
                fixture.MissingZhihu = true;
                var expired = new HotspotService(root, Provider(http, () => now, TimeSpan.FromMilliseconds(350)), () => now);
                Check(expired.Read("baidu").items.Length == 0 && expired.Read("zhihu").items.Length == 0, "Expiry/corrupt cache");
                var timeout = await expired.RefreshAsync("bbc", false, none);
                var missing = await expired.RefreshAsync("zhihu", false, none);
                Check(timeout.status == "unavailable" && timeout.items.Length == 0 &&
                    missing.status == "unconfigured", "Timeout or disabled source");
                fixture.PauseDomestic = true;
                using (var closed = new CancellationTokenSource())
                {
                    var flight = expired.RefreshAsync("baidu", false, closed.Token);
                    closed.CancelAfter(30);
                    try { await flight; throw new InvalidOperationException("Closed tab kept refreshing"); }
                    catch (OperationCanceledException) { }
                }
                Check(!Directory.EnumerateFiles(root, "*.tmp").Any(), "Cache temp files leaked");
                report.Add("PASS 24-hour expiry, corrupted cache, timeout, missing configuration, cancel-on-close, atomic cache");
            }
        }

        private sealed class ConfigurationFixture : IHotspotSettings
        {
            public readonly List<string> Edits = new List<string>();
            public int Starts { get; private set; }
            public int Stops { get; private set; }
            private readonly Fixture provider;
            public ConfigurationFixture(Fixture provider) { this.provider = provider; }
            public HotspotSettingsState Read() =>
                new HotspotSettingsState { baidu = true, zhihu = Edits.Contains("zhihu"),
                    running = provider.GatewayStarted, managed = provider.GatewayStarted };
            public Task<HotspotSettingsState> ReadGatewayAsync() => Task.FromResult(Read());
            public async Task<HotspotSettingsState> StartGatewayAsync()
            {
                Starts++;
                await Task.Delay(400);
                if (Starts == 1) throw new InvalidOperationException("测试：网关启动失败");
                provider.GatewayStarted = true;
                return Read();
            }
            public async Task<HotspotSettingsState> StopGatewayAsync()
            {
                Stops++;
                await Task.Delay(400);
                if (Stops == 1) throw new InvalidOperationException("测试：关闭网关失败");
                provider.GatewayStarted = false;
                return Read();
            }
            public Task<bool> EditAsync(string source)
            {
                Edits.Add(source);
                return Task.FromResult(source == "zhihu");
            }
        }

        public static int RunUi()
        {
            string root = Root();
            int exit = 22;
            var fixture = new Fixture();
            var configuration = new ConfigurationFixture(fixture);
            long timeShiftMs = 0;
            Func<DateTimeOffset> clock = () => DateTimeOffset.UtcNow.AddMilliseconds(Interlocked.Read(ref timeShiftMs));
            string log = Report("NoNo-Hotspots.ui-selftest.log");
            try
            {
                WindowNative.EnablePerMonitorDpiAwareness();
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Uri opened = null;
                int baiduBeforeResume = 0;
                using (var http = new HttpClient(fixture))
                using (var form = new PanelHost(null, null, null, null, null, null, null, null,
                    browserData: Path.Combine(root, "webview"),
                    hotspots: new HotspotService(Path.Combine(root, "cache"),
                        Provider(http, clock), clock),
                    openHotspot: url => opened = url, hotspotSettings: configuration))
                using (var timer = new System.Windows.Forms.Timer { Interval = 100 })
                {
                    DateTime deadline = DateTime.UtcNow.AddSeconds(45);
                    string message = "FAIL UI timeout";
                    int step = 0;
                    bool busy = false;
                    timer.Tick += async (sender, args) =>
                    {
                        if (busy) return;
                        if (DateTime.UtcNow > deadline) { timer.Stop(); form.Close(); return; }
                        if (!form.CanActivatePanel) return;
                        busy = true;
                        try
                        {
                            if (step == 0)
                            {
                                Check(fixture.Baidu == 0 && fixture.Bbc == 0 && fixture.GitHub.TopCalls == 0 &&
                                    fixture.GitHub.WeeklyCalls == 0, "Non-hotspot page made a request");
                                Check(await form.HotspotsUiTestScript("!!document.querySelector('#nav a[href=\"#hotspots\"]')") ==
                                    "true", "Hotspot sidebar missing");
                                form.ShowHotspots();
                                step++;
                            }
                            else if (step == 1 && await form.HotspotsUiTestScript(
                                "document.querySelector('.hot-title')?.textContent === '<b>百度样本</b>' && !document.querySelector('.hot-title b')" +
                                " && document.querySelector('[data-hot-key=\"start-gateway\"]')?.textContent === '启动网关'") == "true")
                            {
                                Check(await form.HotspotsUiTestScript(
                                    "document.querySelector('[data-hot-key=\"start-gateway\"]').click();" +
                                    "document.querySelector('[data-hot-key=\"start-gateway\"]').disabled && " +
                                    "document.querySelector('[data-hot-key=\"refresh\"]').disabled") == "true",
                                    "Gateway and Refresh buttons must be disabled during startup.");
                                step = 101;
                            }
                            else if (step == 101 && configuration.Starts == 1 && await form.HotspotsUiTestScript(
                                "document.querySelector('[data-hot-key=\"start-gateway\"]')?.disabled === false && " +
                                "document.querySelector('#toast').textContent.includes('测试：网关启动失败')") == "true")
                            {
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"start-gateway\"]').click()");
                                step = 102;
                            }
                            else if (step == 102 && configuration.Starts == 2 && await form.HotspotsUiTestScript(
                                "document.querySelector('.hot-title')?.textContent === '网关启动后的百度样本' && " +
                                "document.querySelector('[data-hot-key=\"stop-gateway\"]')?.disabled === false && " +
                                "document.querySelector('[data-hot-key=\"stop-gateway\"]').textContent === '关闭网关'") == "true")
                            {
                                Check(await form.HotspotsUiTestScript(
                                    "document.querySelector('[data-hot-key=\"stop-gateway\"]').click();" +
                                    "document.querySelector('[data-hot-key=\"stop-gateway\"]').disabled && " +
                                    "document.querySelector('[data-hot-key=\"refresh\"]').disabled") == "true",
                                    "Stop and Refresh buttons must be disabled during shutdown.");
                                step = 103;
                            }
                            else if (step == 103 && configuration.Stops == 1 && await form.HotspotsUiTestScript(
                                "document.querySelector('[data-hot-key=\"stop-gateway\"]')?.disabled === false && " +
                                "document.querySelector('#toast').textContent.includes('测试：关闭网关失败')") == "true")
                            {
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"stop-gateway\"]').click()");
                                step = 104;
                            }
                            else if (step == 104 && configuration.Stops == 2 && await form.HotspotsUiTestScript(
                                "document.querySelector('[data-hot-key=\"start-gateway\"]')?.disabled === false && " +
                                "document.querySelector('[data-hot-key=\"refresh\"]')?.disabled === true && " +
                                "document.querySelector('.hot-title')?.textContent === '网关启动后的百度样本' && " +
                                "document.querySelector('.hot-source [role=\"status\"]')?.textContent.startsWith('上次成功于 ')") == "true")
                            {
                                baiduBeforeResume = fixture.Baidu;
                                Interlocked.Add(ref timeShiftMs, 2 * 60 * 1000L);
                                await form.HotspotsUiTestScript(
                                    "request('hotspots',{action:'refresh',tab:'domestic',visit:-1})" +
                                    ".then(() => window.closedRefreshDone = true, () => window.closedRefreshDone = 'failed'); null");
                                step = 106;
                            }
                            else if (step == 106 && await form.HotspotsUiTestScript("!!window.closedRefreshDone") == "true")
                            {
                                Check(fixture.Baidu == baiduBeforeResume && await form.HotspotsUiTestScript(
                                    "window.closedRefreshDone === true") == "true", "Domestic refresh must be paused while closed.");
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"start-gateway\"]').click()");
                                step = 107;
                            }
                            else if (step == 107 && configuration.Starts == 3 && fixture.Baidu > baiduBeforeResume &&
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"stop-gateway\"]')?.disabled === false") == "true")
                            {
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"source:zhihu\"]').click()");
                                step = 2;
                            }
                            else if (step == 2 && await form.HotspotsUiTestScript(
                                "document.querySelector('.hot-title')?.textContent === '知乎样本'") == "true")
                            {
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"tab:world\"]').click()");
                                step++;
                            }
                            else if (step == 3 && await form.HotspotsUiTestScript(
                                "document.querySelector('.hot-title')?.textContent === 'Latest'") == "true")
                            {
                                Check(await form.HotspotsUiTestScript("!document.querySelector('[data-hot-key=\"start-gateway\"], [data-hot-key=\"stop-gateway\"]')") ==
                                    "true", "International news must not show local gateway actions.");
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"tab:tech\"]').click()");
                                step++;
                            }
                            else if (step == 4 && await form.HotspotsUiTestScript(
                                "document.querySelector('.hot-title')?.textContent === 'HN fixture 212'") == "true")
                            {
                                await form.HotspotsUiTestScript("document.querySelector('.hot-title').click()");
                                step++;
                            }
                            else if (step == 5 && opened != null)
                            {
                                Check(opened.AbsoluteUri == "https://news.ycombinator.com/item?id=212", "Selected link not routed");
                                Check(await form.HotspotsUiTestScript(
                                    "document.querySelector('[data-hot-key=\"edit-config\"]').nextElementSibling.dataset.hotKey === 'refresh'") ==
                                    "true", "Edit configuration is not next to Refresh");
                                await form.HotspotsUiTestScript("Promise.all(['start-gateway','stop-gateway'].map(action => " +
                                    "request('hotspot-config',{action}).then(() => 'success', error => error.message)))" +
                                    ".then(results => window.outsideActions = results); null");
                                step = 105;
                            }
                            else if (step == 105 && await form.HotspotsUiTestScript("!!window.outsideActions") == "true")
                            {
                                Check(configuration.Starts == 3 && configuration.Stops == 2 && await form.HotspotsUiTestScript(
                                    "window.outsideActions[0].includes('请在「国内热点」中启动网关') && " +
                                    "window.outsideActions[1].includes('请在「国内热点」中关闭网关')") == "true",
                                    "Native gateway actions must reject requests from the tech page.");
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"edit-config\"]').click()");
                                step = 6;
                            }
                            else if (step == 6 && await form.HotspotsUiTestScript(
                                "location.hash === '#settings/hotspots' && document.querySelector('[data-hot-key=\"edit:baidu\"]')?.disabled === false") == "true")
                            {
                                Check(await form.HotspotsUiTestScript("!!document.querySelector('#hotspot-config [data-hot-key=\"edit:zhihu\"]')" +
                                    " && !document.querySelector('#hotspot-config input')") == "true", "Settings provider actions or credential isolation missing");
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"edit:baidu\"]').click()");
                                step++;
                            }
                            else if (step == 7 && configuration.Edits.Count == 1 && await form.HotspotsUiTestScript(
                                "document.querySelector('[data-hot-key=\"edit:zhihu\"]')?.disabled === false") == "true")
                            {
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"edit:zhihu\"]').click()");
                                step++;
                            }
                            else if (step == 8 && configuration.Edits.Count == 2 && await form.HotspotsUiTestScript(
                                "document.querySelector('[data-hot-key=\"edit:zhihu\"]')?.getAttribute('aria-label') === '编辑知乎热榜'") == "true")
                            {
                                Check(configuration.Edits.SequenceEqual(new[] { "baidu", "zhihu" }), "Settings provider routing");
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"return-hotspots\"]').click()");
                                step++;
                            }
                            else if (step == 9 && await form.HotspotsUiTestScript(
                                "location.hash === '#hotspots/tech' && !!document.querySelector('[data-hot-key=\"refresh\"]')") == "true")
                            {
                                await form.HotspotsUiTestScript("location.hash = 'settings/general'");
                                step++;
                            }
                            else if (step == 10 && await form.HotspotsUiTestScript(
                                "location.hash === '#settings/general' && !!document.querySelector('[data-hot-key=\"settings-tab\"]')") == "true")
                            {
                                fixture.NetworkDown = true;
                                Interlocked.Add(ref timeShiftMs, 16 * 60 * 1000L);
                                await form.HotspotsUiTestScript("location.hash = 'hotspots/world'");
                                step++;
                            }
                            else if (step == 11 && await form.HotspotsUiTestScript(
                                "location.hash === '#hotspots/world' && document.querySelector('.hot-title')?.textContent === 'Latest'" +
                                " && (document.querySelector('.hot-source [role=\"status\"]')?.textContent?.includes('上次成功于') ?? false)") == "true")
                            {
                                Check(await form.HotspotsUiTestScript(
                                    "document.querySelector('.hot-source [role=\"status\"]').textContent.startsWith('上次成功于 ') && " +
                                    "document.querySelector('.hot-source [role=\"status\"]').textContent.includes('源更新')") == "true",
                                    "International news must preserve timestamps without the cache label.");
                                await form.HotspotsUiTestScript("location.hash = 'hotspots/tech'");
                                step++;
                            }
                            else if (step == 12 && await form.HotspotsUiTestScript(
                                "location.hash === '#hotspots/tech' && document.querySelector('.hot-title')?.textContent === 'HN fixture 212'" +
                                " && (document.querySelector('.hot-source [role=\"status\"]')?.textContent?.includes('上次成功于') ?? false)") == "true")
                            {
                                Check(await form.HotspotsUiTestScript(
                                    "document.querySelector('.hot-source [role=\"status\"]').textContent.startsWith('上次成功于 ')") == "true",
                                    "Tech trends must preserve the last successful time without the cache label.");
                                await form.HotspotsUiTestScript("location.hash = 'hotspots/domestic'");
                                step++;
                            }
                            else if (step == 13 && await form.HotspotsUiTestScript(
                                "location.hash === '#hotspots/domestic' && document.querySelector('.hot-title')?.textContent === '知乎样本'" +
                                " && (document.querySelector('.hot-source [role=\"status\"]')?.textContent?.includes('上次成功于') ?? false)") == "true")
                            {
                                Check(await form.HotspotsUiTestScript(
                                    "document.querySelector('.hot-source [role=\"status\"]').textContent.startsWith('上次成功于 ')") == "true",
                                    "Domestic hotspots must preserve the last successful time without the cache label.");
                                Check(fixture.GitHub.TopCalls == 0 && fixture.GitHub.WeeklyCalls == 0,
                                    "Domestic, international or technology tab fetched GitHub.");
                                fixture.NetworkDown = false;
                                opened = null;
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"tab:github\"]').click()");
                                step++;
                            }
                            else if (step == 14 && await form.HotspotsUiTestScript(
                                "location.hash === '#hotspots/github' && document.querySelectorAll('.hot-item').length === 50 && " +
                                "document.querySelector('.hot-item:last-child .hot-rank').textContent === '#50'") == "true")
                            {
                                Check(fixture.GitHub.TopCalls == 1 && fixture.GitHub.WeeklyCalls == 0 &&
                                    await form.HotspotsUiTestScript("document.querySelector('.hot-description').textContent === '<b>fixture description</b>' && " +
                                        "!document.querySelector('.hot-description b') && !!document.querySelector('.hot-meta')?.textContent.includes('累计')") == "true",
                                    "GitHub Top 50 source, rendering or plain-text description.");
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"source:github-weekly\"]').click()");
                                step++;
                            }
                            else if (step == 15 && await form.HotspotsUiTestScript(
                                "document.querySelectorAll('.hot-item').length === 13 && " +
                                "document.querySelector('.hot-title')?.textContent === 'fixture/week-a' && " +
                                "document.querySelector('[data-hot-key=\"github-sort:original\"]').getAttribute('aria-pressed') === 'true'") == "true")
                            {
                                Check(fixture.GitHub.TopCalls == 1 && fixture.GitHub.WeeklyCalls == 1, "GitHub source switching made extra requests.");
                                Check(await form.HotspotsUiTestScript(
                                    "window.weeklyStamp = document.querySelector('.hot-status').textContent;" +
                                    "document.querySelector('[data-hot-key=\"github-sort:surge\"]').focus();" +
                                    "document.querySelector('[data-hot-key=\"github-sort:surge\"]').click();" +
                                    "Array.from(document.querySelectorAll('.hot-title'), x=>x.textContent).join(',') === " +
                                    "'fixture/week-b,fixture/week-c,fixture/week-a,fixture/week-e' && " +
                                    "document.querySelector('.hot-rank').textContent === '#1' && " +
                                    "document.querySelector('.hot-meta').textContent.includes('GitHub #2 · 本周 +400 Star') && " +
                                    "document.querySelector('.hot-github-details').textContent.includes('仅统计 GitHub 周榜入选项目') && " +
                                    "document.querySelector('.hot-status').textContent === window.weeklyStamp && " +
                                    "document.activeElement.dataset.hotKey === 'github-sort:surge' && " +
                                    "document.activeElement.getAttribute('aria-pressed') === 'true'") == "true",
                                    "GitHub surge order/tie/unknown handling, original rank, focus or timestamp.");
                                await form.HotspotsUiTestScript("document.querySelector('.hot-title').click()");
                                step++;
                            }
                            else if (step == 16 && opened != null)
                            {
                                Check(opened.AbsoluteUri == "https://github.com/fixture/week-b" && fixture.GitHub.WeeklyCalls == 1,
                                    "Surge sorting changed item identity or fetched again.");
                                opened = null;
                                Check(await form.HotspotsUiTestScript(
                                    "document.querySelector('[data-hot-key=\"github-sort:original\"]').click();" +
                                    "document.querySelector('[data-hot-key=\"open-github-weekly\"]').click();" +
                                    "document.querySelectorAll('.hot-item').length === 13 && " +
                                    "document.querySelector('.hot-title').textContent === 'fixture/week-a' && " +
                                    "document.querySelector('.hot-status').textContent === window.weeklyStamp") == "true",
                                    "Switching back from surge did not preserve the original snapshot.");
                                step++;
                            }
                            else if (step == 17 && opened != null)
                            {
                                Check(opened.AbsoluteUri == GitHubHotspots.WeeklyUrl && fixture.GitHub.WeeklyCalls == 1,
                                    "Weekly source link or local-only sort.");
                                fixture.GitHub.WeeklyMode = "login";
                                await form.HotspotsUiTestScript("document.querySelector('[data-hot-key=\"refresh\"]').click()");
                                step++;
                            }
                            else if (step == 18 && await form.HotspotsUiTestScript(
                                "document.querySelector('.hot-status')?.textContent?.includes('上次成功于') && " +
                                "document.querySelector('.hot-status').textContent.includes('数据源暂不可用') && " +
                                "document.querySelectorAll('.hot-item').length === 13") == "true")
                            {
                                Check(fixture.GitHub.TopCalls == 1 && fixture.GitHub.WeeklyCalls == 2,
                                    "Manual GitHub refresh did not target only weekly.");
                                message = "PASS WebView2 legacy hotspots/gateway; GitHub tab, Top 50, Weekly, local surge order/focus/links, active-only refresh and stale fallback";
                                exit = 0;
                                timer.Stop();
                                form.Close();
                            }
                        }
                        catch (Exception ex) { message = "FAIL " + ex; timer.Stop(); form.Close(); }
                        finally { busy = false; }
                    };
                    timer.Start();
                    Application.Run(form);
                    File.WriteAllText(log, message);
                }
            }
            catch (Exception ex) { File.WriteAllText(log, "FAIL " + ex); }
            finally { Clean(root); }
            return exit;
        }

        private static void Clean(string folder)
        {
            try { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }
    }
}
