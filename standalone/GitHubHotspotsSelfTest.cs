using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace NoNoStandalone
{
    internal sealed class GitHubHotspotFixture : HttpMessageHandler
    {
        public int TopCalls, WeeklyCalls;
        public volatile string TopMode, WeeklyMode;
        public DateTimeOffset ResetAt;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token) =>
            Respond(request, token);

        internal async Task<HttpResponseMessage> Respond(HttpRequestMessage request, CancellationToken token)
        {
            bool top = request.RequestUri.Host == "api.github.com";
            string expected = top ? GitHubHotspots.TopUrl : GitHubHotspots.WeeklyUrl;
            if (request.Method != HttpMethod.Get || request.RequestUri.AbsoluteUri != expected ||
                request.Headers.Authorization != null || !request.Headers.UserAgent.ToString().StartsWith("NoNo/") ||
                request.Headers.Accept.ToString() != (top ? "application/vnd.github+json" : "text/html"))
                throw new Exception("Incorrect anonymous GitHub request.");
            if (top) Interlocked.Increment(ref TopCalls); else Interlocked.Increment(ref WeeklyCalls);
            string mode = top ? TopMode : WeeklyMode;
            switch (mode)
            {
                case "offline": throw new HttpRequestException("Fixture offline.");
                case "slow": await Task.Delay(1500, token); break;
                case "429":
                    var limit = Reply("", (HttpStatusCode)429);
                    limit.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(3));
                    return limit;
                case "429-no-header": return Reply("", (HttpStatusCode)429);
                case "quota":
                    var quota = Reply("", HttpStatusCode.Forbidden);
                    quota.Headers.RetryAfter = new RetryConditionHeaderValue(TimeSpan.FromMinutes(2));
                    quota.Headers.Add("X-RateLimit-Remaining", "0");
                    quota.Headers.Add("X-RateLimit-Reset", ResetAt.ToUnixTimeSeconds().ToString(CultureInfo.InvariantCulture));
                    return quota;
                case "secondary":
                    return Reply("{\"message\":\"You have exceeded a secondary rate limit.\"}", HttpStatusCode.Forbidden);
                case "forbidden":
                    return Reply("{\"message\":\"Access forbidden.\"}", HttpStatusCode.Forbidden);
                case "oversized":
                    return Reply(new string('x', HotspotData.MaxBytes + 1));
                case "login":
                    return Reply("<html><main><h1>Sign in to GitHub</h1></main></html>");
            }
            return Reply(top ? TopJson(mode) : WeeklyHtml(mode));
        }

        private static HttpResponseMessage Reply(string data, HttpStatusCode code = HttpStatusCode.OK) =>
            new HttpResponseMessage(code) { Content = new StringContent(data, Encoding.UTF8) };

        internal static string TopJson(string mode)
        {
            return HotspotData.Json().Serialize(new {
                incomplete_results = mode == "incomplete",
                items = Enumerable.Range(1, mode == "short" ? 49 : 50).Select(n => new {
                    id = mode == "duplicate" && n == 50 ? 1 : n,
                    full_name = "fixture/top-" + n,
                    html_url = (mode == "unsafe" && n == 50 ? "https://github.com.example/" : "https://github.com/") + "fixture/top-" + n,
                    stargazers_count = mode == "bad-sort" && n == 50 ? 100000 : 10000L - n,
                    language = "C#",
                    description = "<b>fixture description</b>"
                }).ToArray()
            });
        }

        internal static string WeeklyHtml(string mode = null)
        {
            var html = new StringBuilder("<html><body><main><div class='Box'>");
            if (mode != "daily") html.Append("<a aria-checked='true' href='/trending?since=weekly&amp;spoken_language_code='>This week</a>");
            for (int n = 0; n < (mode == "truncated" ? 105 : 13); n++)
            {
                string slug = "week-" + (char)('a' + n);
                if (n >= 26) slug = "week-" + n;
                string path = "/fixture/" + (mode == "duplicate" && n == 1 ? "week-a" : slug);
                html.Append("<article class='Box-row'><h2><a href='").Append(path).Append("'>fixture / ")
                    .Append(slug).Append("</a></h2><p>Weekly &amp; fixture</p>")
                    .Append("<span itemprop='programmingLanguage'>C#</span><a href='").Append(path)
                    .Append("/stargazers'><svg></svg> 1,234 </a>");
                if (mode != "all-missing" && n < 5 && n != 3)
                {
                    int count = new[] { 120, 400, 400, 0, 0 }[n];
                    html.Append("<span class='d-inline-block float-sm-right'>").Append(count)
                        .Append(mode == "daily" ? " stars today</span>" : " stars this week</span>");
                }
                html.Append("</article>");
            }
            return html.Append("</div></main></body></html>").ToString();
        }
    }

    internal static class GitHubHotspotsSelfTest
    {
        private static void Check(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        internal static async Task RunAsync(string root, List<string> report)
        {
            string top = GitHubHotspots.Top, week = GitHubHotspots.Weekly;
            var now = DateTimeOffset.UtcNow;
            var token = CancellationToken.None;
            var fixture = new GitHubHotspotFixture();
            using (var http = new HttpClient(fixture))
            {
                var provider = new HotspotProvider(http, null, () => now);
                var service = new HotspotService(root, provider, () => now);
                Check(service.Read(top).status == "empty" && service.Read(week).status == "empty" &&
                    fixture.TopCalls == 0 && fixture.WeeklyCalls == 0, "GitHub disk-only read.");
                var results = await Task.WhenAll(Enumerable.Range(0, 3).Select(_ => service.RefreshAsync(top, true, token)));
                Check(results.All(result => result.items.Length == 50 && result.items.Last().rank == 50 &&
                    result.items[0].starsTotal == 9999 && result.items[0].language == "C#") &&
                    fixture.TopCalls == 1 && fixture.WeeklyCalls == 0, "GitHub 50 entries, single flight or source isolation.");
                var weekly = await service.RefreshAsync(week, false, token);
                Check(weekly.items.Length == 13 && weekly.items.Take(5).Select(item => item.starsThisWeek)
                    .SequenceEqual(new long?[] { 120, 400, 400, null, 0 }) && weekly.items.All(item => item.starsTotal == 1234) &&
                    weekly.items[0].description == "Weekly & fixture" && weekly.updatedAt == null, "GitHub weekly HTML fields.");
                Check(GitHubHotspots.ParseWeekly(GitHubHotspotFixture.WeeklyHtml("all-missing")).items.All(item => item.starsThisWeek == null) &&
                    GitHubHotspots.ParseWeekly(GitHubHotspotFixture.WeeklyHtml("duplicate")).items[1].rank == 3 &&
                    GitHubHotspots.ParseWeekly(GitHubHotspotFixture.WeeklyHtml("truncated")).truncated == true, "GitHub optional fields or duplicate/truncated ranks.");
                foreach (string value in new[] { "https://github.com.example/a/b", "https://user@github.com/a/b", "http://github.com/a/b",
                    "https://github.com:99/a/b", "https://github.com/a/b/wiki", "https://github.com/a/b?k=x", "https://github.com/a/b#test",
                    "https://github.com/a/%2E%2E", "https://github.com/a/..", "https://github.com/a/b/" })
                    Check(GitHubHotspots.RepositoryUrl(value) == null, "Unsafe GitHub repository URL: " + value);
                var restored = new HotspotService(root, provider, () => now);
                Check(restored.Read(top).items.Length == 50 && restored.Read(week).items.Length == 13 &&
                    File.Exists(Path.Combine(root, top + ".json")) && File.Exists(Path.Combine(root, week + ".json")), "GitHub disk restart lost entries.");
                report.Add("PASS GitHub anonymous requests, Top 50 single-flight/disk restart, weekly ranks/star counts, URL validation");

                now = now.AddMinutes(61);
                await restored.RefreshAsync(top, false, token);
                await restored.RefreshAsync(week, false, token);
                Check(fixture.TopCalls == 1 && fixture.WeeklyCalls == 2, "GitHub independent six-hour / one-hour freshness.");
                string topPath = Path.Combine(root, top + ".json");
                string initialTop = File.ReadAllText(topPath);
                foreach (string mode in new[] { "short", "duplicate", "unsafe", "bad-sort", "incomplete", "oversized" })
                {
                    fixture.TopMode = mode;
                    now = now.AddMinutes(2);
                    var failed = await restored.RefreshAsync(top, true, token);
                    Check(failed.status == "stale" && failed.failureReason == "unavailable" && failed.items.Length == 50 &&
                        File.ReadAllText(topPath) == initialTop, "Corrupt GitHub search replaced complete cache: " + mode);
                }
                string weekPath = Path.Combine(root, week + ".json");
                string initialWeek = File.ReadAllText(weekPath);
                foreach (string mode in new[] { "login", "daily", "offline" })
                {
                    fixture.WeeklyMode = mode;
                    now = now.AddMinutes(2);
                    var failed = await restored.RefreshAsync(week, true, token);
                    Check(failed.failureReason == "unavailable" && failed.items.Length == 13 &&
                        File.ReadAllText(weekPath) == initialWeek, "Bad GitHub Weekly replaced valid cache: " + mode);
                }
                fixture.TopMode = null;
                now = now.AddMinutes(2);
                Check((await restored.RefreshAsync(top, true, token)).status == "ready" &&
                    restored.Read(week).failureReason == "unavailable", "GitHub failures were not isolated.");
                report.Add("PASS GitHub 6h/1h freshness and no overwrite for partial, duplicate, unsafe or failed responses");

                now = now.AddMinutes(2);
                fixture.TopMode = "quota";
                fixture.ResetAt = now.AddMinutes(8);
                fixture.WeeklyMode = "429";
                var quota = await restored.RefreshAsync(top, true, token);
                var wait = await restored.RefreshAsync(week, true, token);
                Check(quota.failureReason == "rate-limited" && HotspotData.Date(quota.retryAt) == DateTimeOffset.FromUnixTimeSeconds(fixture.ResetAt.ToUnixTimeSeconds()) &&
                    wait.failureReason == "rate-limited" && HotspotData.Date(wait.retryAt) == now.AddMinutes(3),
                    "GitHub Retry-After / rate reset not honored.");
                int requests = fixture.TopCalls;
                now = now.AddMinutes(4);
                fixture.WeeklyMode = null;
                await restored.RefreshAsync(top, true, token);
                Check(fixture.TopCalls == requests && (await restored.RefreshAsync(week, true, token)).status == "ready",
                    "GitHub top quota bypassed or blocked weekly.");
                now = now.AddMinutes(5);
                fixture.TopMode = "forbidden";
                fixture.WeeklyMode = "429-no-header";
                Check((await restored.RefreshAsync(top, true, token)).failureReason == "unavailable" &&
                    HotspotData.Date((await restored.RefreshAsync(week, true, token)).retryAt) == now.AddMinutes(15),
                    "GitHub ordinary 403 or fallback 429 classification.");
                now = now.AddMinutes(2);
                fixture.TopMode = "secondary";
                Check(HotspotData.Date((await restored.RefreshAsync(top, true, token)).retryAt) == now.AddMinutes(15),
                    "GitHub secondary rate-limit classification.");
                now = now.AddHours(50);
                Check(restored.Read(week).items.Length == 0 && restored.Read(top).items.Length == 50, "GitHub 48h/72h retention.");
                now = now.AddHours(23);
                Check(restored.Read(top).items.Length == 0, "GitHub 72h expiry.");
                File.WriteAllText(weekPath, "{bad cache");
                fixture.WeeklyMode = "slow";
                var shortBudget = new HotspotService(root, new HotspotProvider(http, null, () => now,
                    TimeSpan.FromMilliseconds(200)), () => now);
                Check(shortBudget.Read(week).items.Length == 0 &&
                    (await shortBudget.RefreshAsync(week, false, token)).status == "unavailable", "GitHub corrupt cache / request timeout.");
                using (var cancel = new CancellationTokenSource(30))
                {
                    try { await new HotspotService(root, provider, () => now).RefreshAsync(week, false, cancel.Token); }
                    catch (OperationCanceledException) { report.Add("PASS GitHub Retry-After, quota isolation, 48h/72h expiry, timeout and cancellation"); return; }
                }
                throw new InvalidOperationException("GitHub request did not cancel.");
            }
        }
    }
}
