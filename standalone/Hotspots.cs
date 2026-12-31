using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Xml;
using System.Xml.Linq;

namespace NoNoStandalone
{
    internal sealed class HotspotItem
    {
        public string sourceId { get; set; }
        public string itemId { get; set; }
        public string title { get; set; }
        public string url { get; set; }
        public string linkType { get; set; }
        public int? rank { get; set; }
        public string publishedAt { get; set; }
        public string description { get; set; }
        public string language { get; set; }
        public long? starsTotal { get; set; }
        public long? starsThisWeek { get; set; }
    }

    internal sealed class HotspotSnapshot
    {
        public string sourceId { get; set; }
        public string fetchedAt { get; set; }
        public string updatedAt { get; set; }
        public string status { get; set; }
        public string retryAt { get; set; }
        public string failureReason { get; set; }
        public bool? truncated { get; set; }
        public HotspotItem[] items { get; set; }
    }

    internal static class HotspotData
    {
        public static readonly string[] LegacySources = { "baidu", "zhihu", "bbc", "hn" };
        public static readonly string[] Sources = LegacySources.Concat(new[] { GitHubHotspots.Top, GitHubHotspots.Weekly }).ToArray();
        public const int MaxBytes = 1024 * 1024;
        public const int CacheSize = 30;
        public const int DisplaySize = 15;
        public static readonly TimeSpan Freshness = TimeSpan.FromMinutes(15);
        public static readonly TimeSpan Retention = TimeSpan.FromHours(24);
        public static readonly TimeSpan Cooldown = TimeSpan.FromMinutes(1);
        public static int CacheLimit(string id) => id == GitHubHotspots.Top ? GitHubHotspots.TopCount :
            id == GitHubHotspots.Weekly ? GitHubHotspots.WeeklyLimit : CacheSize;
        public static int DisplayLimit(string id) => GitHubHotspots.IsSource(id) ? CacheLimit(id) : DisplaySize;
        public static TimeSpan FreshnessFor(string id) => id == GitHubHotspots.Top ? TimeSpan.FromHours(6) :
            id == GitHubHotspots.Weekly ? TimeSpan.FromHours(1) : Freshness;
        public static TimeSpan RetentionFor(string id) => id == GitHubHotspots.Top ? TimeSpan.FromHours(72) :
            id == GitHubHotspots.Weekly ? TimeSpan.FromHours(48) : Retention;

        public static bool IsDomestic(string id) => id == "baidu" || id == "zhihu";
        public static DateTimeOffset? Date(string value) =>
            DateTimeOffset.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal,
                out DateTimeOffset date) ? date.ToUniversalTime() : (DateTimeOffset?)null;

        public static string Iso(DateTimeOffset? value) => value?.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture);

        public static Uri WebUrl(string value)
        {
            if (String.IsNullOrWhiteSpace(value) || value.Length > 2048 || value.Any(Char.IsControl) ||
                !Uri.TryCreate(value.Trim(), UriKind.Absolute, out Uri uri) ||
                (uri.Scheme != Uri.UriSchemeHttps && uri.Scheme != Uri.UriSchemeHttp) ||
                String.IsNullOrEmpty(uri.Host) || !String.IsNullOrEmpty(uri.UserInfo))
                return null;
            return uri;
        }

        private static string Clean(string text, int max)
        {
            if (String.IsNullOrWhiteSpace(text)) return "";
            string value = text.Trim().Replace('\r', ' ').Replace('\n', ' ').Replace('\t', ' ');
            return value.Length <= max ? value : value.Substring(0, max);
        }

        public static HotspotItem[] Normalize(string id, IEnumerable<HotspotItem> input)
        {
            var seenIds = new HashSet<string>(StringComparer.Ordinal);
            bool github = GitHubHotspots.IsSource(id);
            var seenLinks = new HashSet<string>(github ? StringComparer.OrdinalIgnoreCase : StringComparer.Ordinal);
            var results = new List<HotspotItem>();
            foreach (HotspotItem item in input ?? Enumerable.Empty<HotspotItem>())
            {
                if (item == null) continue;
                Uri link = github ? GitHubHotspots.RepositoryUrl(item.url) : WebUrl(item.url);
                if (link == null) continue;
                string key = link.GetLeftPart(UriPartial.Query);
                string title = Clean(item.title, 300);
                string itemId = Clean(item.itemId, 300);
                if (title.Length == 0) continue;
                if (github)
                {
                    string name = GitHubHotspots.RepositoryName(link);
                    if (!String.Equals(name, title, StringComparison.OrdinalIgnoreCase) || !(item.rank > 0)) continue;
                    if (id == GitHubHotspots.Top)
                    {
                        if (!long.TryParse(itemId, NumberStyles.None, CultureInfo.InvariantCulture, out long numericId) ||
                            numericId <= 0 || !(item.starsTotal >= 0)) continue;
                        itemId = numericId.ToString(CultureInfo.InvariantCulture);
                    }
                    else itemId = name.ToLowerInvariant();
                }
                if (itemId.Length == 0) itemId = key;
                if (seenIds.Contains(itemId) || seenLinks.Contains(key)) continue;
                seenIds.Add(itemId);
                seenLinks.Add(key);
                results.Add(new HotspotItem { sourceId = id, itemId = itemId, title = title, url = link.AbsoluteUri,
                    linkType = item.linkType == "search" ? "search" : item.linkType == "discussion" ? "discussion" : "original",
                    rank = item.rank > 0 ? item.rank : null, publishedAt = github ? null : Iso(Date(item.publishedAt)),
                    description = github ? Clean(item.description, 300) : null,
                    language = github ? Clean(item.language, 50) : null,
                    starsTotal = github && item.starsTotal >= 0 ? item.starsTotal : null,
                    starsThisWeek = id == GitHubHotspots.Weekly && item.starsThisWeek >= 0 ? item.starsThisWeek : null });
                if (results.Count == CacheLimit(id)) break;
            }
            return results.ToArray();
        }

        public static JavaScriptSerializer Json() => new JavaScriptSerializer { MaxJsonLength = MaxBytes, RecursionLimit = 24 };

        public static HotspotSnapshot Require(HotspotSnapshot snapshot, string id)
        {
            if (snapshot == null || snapshot.sourceId != id) throw new FormatException("Invalid hotspot source.");
            if (id == GitHubHotspots.Top && snapshot.items?.Length != GitHubHotspots.TopCount)
                throw new FormatException("Invalid GitHub top 50 size.");
            if (id == GitHubHotspots.Weekly && snapshot.items?.Length > GitHubHotspots.WeeklyLimit)
                snapshot.truncated = true;
            snapshot.items = Normalize(id, snapshot.items);
            if (snapshot.items.Length == 0) throw new FormatException("No valid hotspot items.");
            if (id == GitHubHotspots.Top &&
                (snapshot.items.Length != GitHubHotspots.TopCount ||
                 snapshot.items.Where((item, index) => item.rank != index + 1 ||
                    (index > 0 && item.starsTotal > snapshot.items[index - 1].starsTotal)).Any()))
                throw new FormatException("Invalid GitHub top 50 order or identity.");
            if (id == GitHubHotspots.Weekly && snapshot.items.Where((item, index) =>
                index > 0 && item.rank <= snapshot.items[index - 1].rank).Any())
                throw new FormatException("Invalid GitHub weekly order.");
            snapshot.updatedAt = GitHubHotspots.IsSource(id) ? null : Iso(Date(snapshot.updatedAt));
            return snapshot;
        }
    }

    internal sealed class HotspotConfig
    {
        public static string AppDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "NoNoStandalone", "hotspots");

        public static Uri Gateway(string value)
        {
            Uri parsed = HotspotData.WebUrl(value?.Trim());
            if (parsed == null || parsed.Query.Length != 0 || parsed.Fragment.Length != 0) return null;
            return parsed.Scheme == Uri.UriSchemeHttps || IsLocalGateway(parsed)
                ? new Uri(parsed.AbsoluteUri.TrimEnd('/') + "/") : null;
        }

        public static bool IsLocalGateway(Uri uri) => uri != null && uri.Scheme == Uri.UriSchemeHttp &&
            uri.Host == "127.0.0.1" && uri.Port == 8787 && uri.AbsolutePath == "/";

        public static Uri ReadGateway(string folder)
        {
            try
            {
                string path = Path.Combine(folder, "gateway.txt");
                if (File.Exists(path)) return new FileInfo(path).Length < 4096 ? Gateway(File.ReadAllText(path)) : null;
                string env = Environment.GetEnvironmentVariable("NONO_HOTSPOTS_GATEWAY");
                if (!String.IsNullOrWhiteSpace(env)) return Gateway(env);
                using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("hotspots.gateway.txt"))
                    return stream == null ? null : Gateway(new StreamReader(stream, Encoding.UTF8).ReadToEnd());
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }
    }

    internal sealed class HotspotSourceException : Exception
    {
        public readonly DateTimeOffset? RetryAt;
        public readonly string Status;
        public HotspotSourceException(string status, DateTimeOffset? retryAt = null) : base(status)
        {
            Status = status;
            RetryAt = retryAt;
        }
    }

    internal sealed class HotspotProvider
    {
        internal const string BbcUrl = "https://feeds.bbci.co.uk/news/world/rss.xml";
        internal const string HnRoot = "https://hacker-news.firebaseio.com/v0/";
        private readonly HttpClient client;
        private readonly HttpClient localClient;
        internal readonly Uri Gateway;
        private readonly Func<DateTimeOffset> clock;
        private readonly Dictionary<int, Tuple<DateTimeOffset, HotspotItem>> stories =
            new Dictionary<int, Tuple<DateTimeOffset, HotspotItem>>();
        private readonly TimeSpan budget;

        public HotspotProvider(HttpClient client, Uri gateway, Func<DateTimeOffset> clock, TimeSpan? budget = null,
            HttpClient localClient = null)
        {
            this.client = client;
            this.localClient = localClient ?? client;
            Gateway = gateway;
            this.clock = clock;
            this.budget = budget ?? TimeSpan.FromSeconds(8);
        }

        public bool IsEnabled(string source) => !HotspotData.IsDomestic(source) || Gateway != null;

        public async Task<HotspotSnapshot> FetchAsync(string id, CancellationToken cancel)
        {
            using (var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel))
            {
                timeout.CancelAfter(budget);
                CancellationToken token = timeout.Token;
                HotspotSnapshot snapshot;
                if (id == "bbc") snapshot = ParseBbc(await GetAsync(new Uri(BbcUrl), token).ConfigureAwait(false));
                else if (id == "hn") snapshot = await FetchHnAsync(token).ConfigureAwait(false);
                else if (id == GitHubHotspots.Top)
                    snapshot = GitHubHotspots.ParseTop(await GetAsync(new Uri(GitHubHotspots.TopUrl), token, id).ConfigureAwait(false));
                else if (id == GitHubHotspots.Weekly)
                    snapshot = GitHubHotspots.ParseWeekly(await GetAsync(new Uri(GitHubHotspots.WeeklyUrl), token, id).ConfigureAwait(false));
                else
                {
                    if (!HotspotData.IsDomestic(id)) throw new ArgumentException("Unknown hotspot source.", nameof(id));
                    if (!IsEnabled(id)) throw new HotspotSourceException("unconfigured");
                    string payload = await GetAsync(new Uri(Gateway, "v1/hotspots/" + id), token).ConfigureAwait(false);
                    snapshot = HotspotData.Json().Deserialize<HotspotSnapshot>(payload);
                }
                token.ThrowIfCancellationRequested();
                return HotspotData.Require(snapshot, id);
            }
        }

        private async Task<string> GetAsync(Uri uri, CancellationToken token, string githubSource = null)
        {
            token.ThrowIfCancellationRequested();
            HttpClient network = HotspotConfig.IsLocalGateway(Gateway) && uri.IsLoopback &&
                uri.Scheme == Uri.UriSchemeHttp && uri.Port == Gateway.Port ? localClient : client;
            using (var request = new HttpRequestMessage(HttpMethod.Get, uri))
            {
                if (githubSource != null) GitHubHotspots.SetHeaders(request, githubSource);
                using (HttpResponseMessage response = await network.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, token).ConfigureAwait(false))
                {
                    var now = clock();
                    var retry = response.Headers.RetryAfter;
                    if (githubSource != null && (response.StatusCode == (HttpStatusCode)429 ||
                        response.StatusCode == HttpStatusCode.Forbidden))
                    {
                        var githubWait = GitHubRetryAfter(retry, now);
                        bool exhausted = githubSource == GitHubHotspots.Top && GitHubHotspots.QuotaExhausted(response);
                        if (exhausted)
                        {
                            var reset = GitHubHotspots.QuotaReset(response, now);
                            if (reset.HasValue && (!githubWait.HasValue || reset > githubWait)) githubWait = reset;
                        }
                        if (response.StatusCode == (HttpStatusCode)429 || exhausted || githubWait.HasValue ||
                            (githubSource == GitHubHotspots.Top && GitHubHotspots.RateLimitMessage(
                                await ReadResponseAsync(response, token).ConfigureAwait(false))))
                            throw new HotspotSourceException("rate-limited", githubWait ?? now.AddMinutes(15));
                    }
                    var wait = retry?.Date ?? (retry?.Delta is TimeSpan delta
                        ? now.Add(delta > HotspotData.Retention ? HotspotData.Retention : delta) : (DateTimeOffset?)null);
                    if (response.StatusCode == (HttpStatusCode)429)
                        throw new HotspotSourceException("rate-limited", wait);
                    if (response.StatusCode == HttpStatusCode.ServiceUnavailable &&
                        response.Headers.TryGetValues("X-NoNo-Hotspot-Status", out var values) && values.Contains("unconfigured"))
                        throw new HotspotSourceException("unconfigured");
                    if (response.StatusCode == HttpStatusCode.ServiceUnavailable && wait.HasValue)
                        throw new HotspotSourceException("unavailable", wait);
                    response.EnsureSuccessStatusCode();
                    return await ReadResponseAsync(response, token).ConfigureAwait(false);
                }
            }
        }

        private static DateTimeOffset? GitHubRetryAfter(RetryConditionHeaderValue retry, DateTimeOffset now)
        {
            if (retry?.Date > now) return retry.Date;
            if (retry?.Delta is TimeSpan delta && delta >= TimeSpan.Zero && delta <= DateTimeOffset.MaxValue - now)
                return now.Add(delta);
            return null;
        }

        private static async Task<string> ReadResponseAsync(HttpResponseMessage response, CancellationToken token)
        {
            if (response.Content == null) return "";
            if (response.Content.Headers.ContentLength > HotspotData.MaxBytes)
                throw new FormatException("Hotspot response is too large.");
            using (Stream input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
            using (var output = new MemoryStream())
            using (token.Register(() => input.Dispose()))
            {
                byte[] buffer = new byte[8192];
                int count;
                while ((count = await input.ReadAsync(buffer, 0, buffer.Length, token).ConfigureAwait(false)) > 0)
                {
                    if (output.Length + count > HotspotData.MaxBytes)
                        throw new FormatException("Hotspot response is too large.");
                    output.Write(buffer, 0, count);
                }
                output.Position = 0;
                using (var reader = new StreamReader(output, Encoding.UTF8, true))
                    return reader.ReadToEnd();
            }
        }

        internal static HotspotSnapshot ParseBbc(string text)
        {
            using (var reader = XmlReader.Create(new StringReader(text), new XmlReaderSettings {
                DtdProcessing = DtdProcessing.Prohibit, XmlResolver = null, MaxCharactersInDocument = HotspotData.MaxBytes }))
            {
                XElement channel = XDocument.Load(reader).Root?.Element("channel");
                if (channel == null) throw new FormatException("Invalid BBC RSS channel.");
                var items = channel.Elements("item").Select(item => new HotspotItem {
                    itemId = (string)item.Element("guid"), title = (string)item.Element("title"),
                    url = (string)item.Element("link"), publishedAt = HotspotData.Iso(HotspotData.Date((string)item.Element("pubDate")))
                }).OrderByDescending(item => HotspotData.Date(item.publishedAt));
                return new HotspotSnapshot { sourceId = "bbc", items = HotspotData.Normalize("bbc", items),
                    updatedAt = HotspotData.Iso(HotspotData.Date((string)channel.Element("lastBuildDate"))) };
            }
        }

        private sealed class HnStory
        {
            public string title { get; set; }
            public string url { get; set; }
            public string type { get; set; }
            public bool deleted { get; set; }
            public bool dead { get; set; }
            public long time { get; set; }
        }

        private async Task<HotspotSnapshot> FetchHnAsync(CancellationToken token)
        {
            int[] raw = HotspotData.Json().Deserialize<int[]>(
                await GetAsync(new Uri(HnRoot + "topstories.json"), token).ConfigureAwait(false));
            if (raw == null) throw new FormatException("Invalid HN ranking.");
            var indexed = raw.Take(30).Select((id, index) => new { id, rank = index + 1 })
                .Where(item => item.id > 0).GroupBy(item => item.id).Select(group => group.First()).ToArray();
            var items = new List<HotspotItem>();
            for (int i = 0; i < indexed.Length; i += 4)
            {
                token.ThrowIfCancellationRequested();
                HotspotItem[] batch = await Task.WhenAll(indexed.Skip(i).Take(4)
                    .Select(entry => HnItemAsync(entry.id, entry.rank, token))).ConfigureAwait(false);
                items.AddRange(batch.Where(item => item != null));
                if (HotspotData.Normalize("hn", items).Length >= HotspotData.DisplaySize) break;
            }
            return new HotspotSnapshot { sourceId = "hn", items = items.ToArray() };
        }

        private async Task<HotspotItem> HnItemAsync(int id, int rank, CancellationToken token)
        {
            token.ThrowIfCancellationRequested();
            HotspotItem item = null;
            bool cached = false;
            lock (stories)
            {
                if (stories.TryGetValue(id, out var entry) && clock() - entry.Item1 < HotspotData.Freshness)
                {
                    item = entry.Item2;
                    cached = true;
                }
            }
            if (!cached)
            {
                string key = id.ToString(CultureInfo.InvariantCulture);
                HnStory detail = HotspotData.Json().Deserialize<HnStory>(
                    await GetAsync(new Uri(HnRoot + "item/" + key + ".json"), token).ConfigureAwait(false));
                if (detail != null && !detail.dead && !detail.deleted && detail.type == "story" &&
                    !String.IsNullOrWhiteSpace(detail.title))
                {
                    Uri original = HotspotData.WebUrl(detail.url);
                    item = new HotspotItem {
                        itemId = key, title = detail.title, url = original?.AbsoluteUri ?? "https://news.ycombinator.com/item?id=" + key,
                        linkType = original == null ? "discussion" : "original",
                        publishedAt = detail.time > 0 && detail.time < 253402300800L
                            ? HotspotData.Iso(DateTimeOffset.FromUnixTimeSeconds(detail.time)) : null
                    };
                }
                lock (stories)
                {
                    if (stories.Count >= 150)
                        stories.Remove(stories.OrderBy(value => value.Value.Item1).First().Key);
                    stories[id] = Tuple.Create(clock(), item);
                }
            }
            if (item == null) return null;
            return new HotspotItem { itemId = item.itemId, title = item.title, url = item.url, linkType = item.linkType,
                rank = rank, publishedAt = item.publishedAt };
        }
    }

    internal sealed class HotspotService
    {
        private sealed class Slot
        {
            public bool Loaded;
            public HotspotSnapshot Data;
            public DateTimeOffset RetryAt;
            public DateTimeOffset ManualAt;
            public string Failure;
            public Task<HotspotSnapshot> Flight;
            public CancellationToken FlightToken;
        }

        private static readonly HttpClient Network = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, MaxConnectionsPerServer = 6,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        }) { Timeout = Timeout.InfiniteTimeSpan };
        private static readonly HttpClient LocalNetwork = new HttpClient(new HttpClientHandler {
            AllowAutoRedirect = false, UseCookies = false, UseProxy = false
        }) { Timeout = Timeout.InfiniteTimeSpan };
        private static Lazy<HotspotService> shared = NewDefault();
        private static Lazy<HotspotService> NewDefault() => new Lazy<HotspotService>(() =>
            {
                string path = HotspotConfig.AppDirectory;
                return new HotspotService(path, new HotspotProvider(Network, HotspotConfig.ReadGateway(path),
                    () => DateTimeOffset.UtcNow, localClient: LocalNetwork), () => DateTimeOffset.UtcNow);
            });
        public static HotspotService Default => Volatile.Read(ref shared).Value;
        internal static void ResetDefault() => Interlocked.Exchange(ref shared, NewDefault());
        private readonly HotspotProvider provider;
        private readonly string folder;
        private readonly Func<DateTimeOffset> clock;
        private readonly Dictionary<string, Slot> slots = HotspotData.Sources.ToDictionary(id => id, id => new Slot());

        public HotspotService(string folder, HotspotProvider provider, Func<DateTimeOffset> clock)
        {
            this.folder = folder;
            this.provider = provider;
            this.clock = clock;
        }

        public HotspotSnapshot Read(string source)
        {
            Slot slot = slots[source];
            lock (slot)
            {
                Load(slot, source);
                return View(slot, source);
            }
        }

        public Task<HotspotSnapshot> RefreshAsync(string source, bool manual, CancellationToken token)
        {
            Slot slot = slots[source];
            return Task.Run(async () =>
            {
                Task<HotspotSnapshot> job;
                lock (slot)
                {
                    token.ThrowIfCancellationRequested();
                    Load(slot, source);
                    if (slot.Flight != null && !slot.Flight.IsCompleted && !slot.FlightToken.IsCancellationRequested)
                        job = slot.Flight;
                    else
                    {
                        DateTimeOffset now = clock();
                        bool fresh = HotspotData.Date(slot.Data?.fetchedAt) is DateTimeOffset fetched &&
                            now - fetched < HotspotData.FreshnessFor(source) && slot.Failure == null;
                        if (!provider.IsEnabled(source) || now < slot.RetryAt ||
                            (manual ? now < slot.ManualAt : fresh))
                            return View(slot, source);
                        if (manual) slot.ManualAt = now.Add(HotspotData.Cooldown);
                        slot.FlightToken = token;
                        slot.Flight = job = Task.Run(() => FetchAsync(slot, source, token), token);
                    }
                }
                return await job.ConfigureAwait(false);
            }, token);
        }

        private async Task<HotspotSnapshot> FetchAsync(Slot slot, string source, CancellationToken token)
        {
            HotspotSnapshot snapshot = null;
            string failure = null;
            DateTimeOffset? retry = null;
            try
            {
                snapshot = await provider.FetchAsync(source, token).ConfigureAwait(false);
            }
            catch (HotspotSourceException error) { failure = error.Status; retry = error.RetryAt; }
            catch (OperationCanceledException) { failure = "unavailable"; }
            catch (Exception error) when (error is HttpRequestException || error is IOException ||
                error is ObjectDisposedException || error is XmlException || error is FormatException ||
                error is InvalidOperationException || error is ArgumentException)
            { failure = "unavailable"; }
            token.ThrowIfCancellationRequested();
            lock (slot)
            {
                token.ThrowIfCancellationRequested();
                if (snapshot != null)
                {
                    // A stale gateway response retains its original age and stays visibly stale.
                    bool stale = snapshot.status == "stale";
                    snapshot.fetchedAt = HotspotData.Iso(stale ? HotspotData.Date(snapshot.fetchedAt) : clock());
                    if (!stale || (HotspotData.Date(snapshot.fetchedAt) is DateTimeOffset age &&
                        age <= clock() && clock() - age < HotspotData.RetentionFor(source) &&
                        (!HotspotData.Date(slot.Data?.fetchedAt).HasValue || age >= HotspotData.Date(slot.Data.fetchedAt).Value)))
                    {
                        slot.Data = snapshot;
                        Save(snapshot);
                    }
                    slot.RetryAt = stale ? clock().Add(HotspotData.Cooldown) : DateTimeOffset.MinValue;
                    slot.Failure = stale ? "unavailable" : null;
                }
                else
                {
                    slot.Failure = failure ?? "unavailable";
                    DateTimeOffset earliest = clock().Add(HotspotData.Cooldown);
                    slot.RetryAt = retry > earliest ? retry.Value : earliest;
                }
                return View(slot, source);
            }
        }

        private HotspotSnapshot View(Slot slot, string source)
        {
            DateTimeOffset now = clock();
            DateTimeOffset? age = HotspotData.Date(slot.Data?.fetchedAt);
            bool cached = age.HasValue && age <= now && now - age.Value < HotspotData.RetentionFor(source);
            string status = !provider.IsEnabled(source) ? "unconfigured" :
                cached ? (slot.Failure != null || slot.Data.status == "stale" ||
                    now - age.Value >= HotspotData.FreshnessFor(source) ? "stale" : "ready") :
                slot.Failure ?? "empty";
            DateTimeOffset next = slot.ManualAt > slot.RetryAt ? slot.ManualAt : slot.RetryAt;
            return new HotspotSnapshot { sourceId = source, fetchedAt = cached ? slot.Data.fetchedAt : null,
                updatedAt = cached ? slot.Data.updatedAt : null, status = status, retryAt = next > now ? HotspotData.Iso(next) : null,
                failureReason = GitHubHotspots.IsSource(source) ? slot.Failure : null,
                truncated = cached ? slot.Data.truncated : null,
                items = cached ? slot.Data.items.Take(HotspotData.DisplayLimit(source)).ToArray() : new HotspotItem[0] };
        }

        private string PathFor(string source) => Path.Combine(folder, source + ".json");

        private void Load(Slot slot, string source)
        {
            if (slot.Loaded) return;
            slot.Loaded = true;
            try
            {
                string file = PathFor(source);
                var info = new FileInfo(file);
                if (!info.Exists) return;
                if (info.Length > HotspotData.MaxBytes || clock().UtcDateTime - info.LastWriteTimeUtc >= HotspotData.RetentionFor(source))
                { File.Delete(file); return; }
                var cache = HotspotData.Require(HotspotData.Json().Deserialize<HotspotSnapshot>(File.ReadAllText(file)), source);
                if (HotspotData.Date(cache.fetchedAt) is DateTimeOffset age && age <= clock() && clock() - age < HotspotData.RetentionFor(source))
                    slot.Data = cache;
                else File.Delete(file);
            }
            catch (Exception error) when (error is IOException || error is UnauthorizedAccessException ||
                error is ArgumentException || error is InvalidOperationException || error is FormatException) { }
        }

        private void Save(HotspotSnapshot value)
        {
            string file = PathFor(value.sourceId);
            string temporary = file + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(folder);
                File.WriteAllText(temporary, HotspotData.Json().Serialize(value), new UTF8Encoding(false));
                if (File.Exists(file)) File.Replace(temporary, file, null);
                else File.Move(temporary, file);
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            finally
            {
                try { File.Delete(temporary); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
        }
    }
}
