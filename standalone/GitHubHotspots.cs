using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.RegularExpressions;
using HtmlAgilityPack;

namespace NoNoStandalone
{
    internal static class GitHubHotspots
    {
        internal const string Top = "github-top";
        internal const string Weekly = "github-weekly";
        internal const int TopCount = 50;
        internal const int WeeklyLimit = 100;
        internal const string TopUrl = "https://api.github.com/search/repositories?q=stars%3A%3E1&sort=stars&order=desc&per_page=50";
        internal const string WeeklyUrl = "https://github.com/trending?since=weekly";
        private const string RepositoryBase = "https://github.com";
        private static readonly Regex RepositoryPattern = new Regex(
            @"\Ahttps://github\.com(?::443)?/(?<name>[a-z0-9][a-z0-9-]{0,38}/[a-z0-9_.-]{1,100})\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        private static readonly Regex StarNumber = new Regex(@"\A(?:[0-9]+|[0-9]{1,3}(?:,[0-9]{3})+)\z", RegexOptions.CultureInvariant);
        private static readonly Regex WeeklyStar = new Regex(@"\A\s*([0-9][0-9,]*)\s+stars?\s+this\s+week\s*\z",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool IsSource(string id) => id == Top || id == Weekly;

        internal static Uri RepositoryUrl(string value)
        {
            if (value == null || value.Length > 200 || value.Any(ch => ch > 127)) return null;
            Match match = RepositoryPattern.Match(value);
            if (!match.Success) return null;
            string name = match.Groups["name"].Value;
            string slug = name.Substring(name.IndexOf('/') + 1);
            if (slug == "." || slug == "..") return null;
            return new Uri(RepositoryBase + "/" + name);
        }

        internal static string RepositoryName(Uri link) => link.AbsolutePath.Substring(1);

        internal static void SetHeaders(HttpRequestMessage request, string source)
        {
            var version = typeof(GitHubHotspots).Assembly.GetName().Version;
            request.Headers.UserAgent.ParseAdd("NoNo/" + version.ToString(3));
            request.Headers.Accept.ParseAdd(source == Top ? "application/vnd.github+json" : "text/html");
            request.Headers.AcceptLanguage.ParseAdd("en-US");
        }

        internal static bool QuotaExhausted(HttpResponseMessage response) =>
            response.Headers.TryGetValues("X-RateLimit-Remaining", out var values) && values.Any(value => value.Trim() == "0");

        internal static DateTimeOffset? QuotaReset(HttpResponseMessage response, DateTimeOffset now)
        {
            if (!response.Headers.TryGetValues("X-RateLimit-Reset", out var values)) return null;
            DateTimeOffset? latest = null;
            foreach (string text in values)
            {
                if (!long.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out long seconds) ||
                    seconds > 253402300799) continue;
                var reset = DateTimeOffset.FromUnixTimeSeconds(seconds);
                if (reset > now && (!latest.HasValue || reset > latest.Value)) latest = reset;
            }
            return latest;
        }

        internal static bool RateLimitMessage(string body)
        {
            try
            {
                var reply = HotspotData.Json().Deserialize<Dictionary<string, object>>(body);
                return reply != null && reply.TryGetValue("message", out object value) && value is string message &&
                    (message.IndexOf("API rate limit exceeded", StringComparison.OrdinalIgnoreCase) >= 0 ||
                     message.IndexOf("secondary rate limit", StringComparison.OrdinalIgnoreCase) >= 0);
            }
            catch (ArgumentException) { return false; }
            catch (InvalidOperationException) { return false; }
        }

        private sealed class SearchPage
        {
            public bool? incomplete_results { get; set; }
            public SearchRepo[] items { get; set; }
        }

        private sealed class SearchRepo
        {
            public long id { get; set; }
            public string full_name { get; set; }
            public string html_url { get; set; }
            public long? stargazers_count { get; set; }
            public string language { get; set; }
            public string description { get; set; }
        }

        internal static HotspotSnapshot ParseTop(string json)
        {
            var page = HotspotData.Json().Deserialize<SearchPage>(json);
            if (page?.incomplete_results != false || page.items?.Length != TopCount)
                throw new FormatException("GitHub search did not return a complete top 50.");
            return new HotspotSnapshot { sourceId = Top, items = page.items.Select((repo, index) => repo == null ? null :
                new HotspotItem { itemId = repo.id.ToString(CultureInfo.InvariantCulture), title = repo.full_name,
                    url = repo.html_url, rank = index + 1, starsTotal = repo.stargazers_count,
                    language = repo.language, description = repo.description }).ToArray() };
        }

        internal static HotspotSnapshot ParseWeekly(string html)
        {
            var document = new HtmlDocument { OptionMaxNestedChildNodes = 128 };
            document.LoadHtml(html);
            var root = document.DocumentNode;
            var rows = root.SelectNodes("//article[contains(concat(' ',normalize-space(@class),' '),' Box-row ')]");
            if (rows == null || rows.Count == 0) throw new FormatException("No GitHub trending repository rows.");

            // The active date control also distinguishes a real weekly page when all growth counts are missing.
            bool weekly = root.SelectNodes("//a[@aria-checked='true' and @href]|//summary//span")?.Any(node =>
                IsWeeklySelection(node)) == true;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var items = new List<HotspotItem>();
            bool truncated = false;
            for (int index = 0; index < rows.Count; ++index)
            {
                var row = rows[index];
                string href = row.SelectSingleNode(".//h2/a[@href]")?.GetAttributeValue("href", null);
                Uri repository = href != null && href.StartsWith("/", StringComparison.Ordinal)
                    ? RepositoryUrl(RepositoryBase + href) : null;
                if (repository == null) throw new FormatException("Invalid repository in GitHub trending.");
                string name = RepositoryName(repository);
                var totals = row.SelectNodes(".//a[@href]")?.FirstOrDefault(node =>
                    String.Equals(node.GetAttributeValue("href", ""), repository.AbsolutePath + "/stargazers",
                        StringComparison.OrdinalIgnoreCase));
                long? growth = null;
                var periodLabels = row.SelectNodes(".//span[contains(concat(' ',normalize-space(@class),' '),' float-sm-right ')]");
                if (periodLabels != null)
                {
                    foreach (var label in periodLabels)
                    {
                        Match match = WeeklyStar.Match(Text(label) ?? "");
                        if (!match.Success) continue;
                        weekly = true;
                        growth = ParseStars(match.Groups[1].Value);
                        break;
                    }
                }
                if (!seen.Add(name)) continue;
                if (items.Count == WeeklyLimit) { truncated = true; continue; }
                items.Add(new HotspotItem { itemId = name.ToLowerInvariant(), title = name,
                    url = repository.AbsoluteUri, rank = index + 1, starsTotal = ParseStars(Text(totals)),
                    starsThisWeek = growth, language = Text(row.SelectSingleNode(".//*[@itemprop='programmingLanguage']")),
                    description = Text(row.SelectSingleNode(".//p")) });
            }
            if (!weekly) throw new FormatException("GitHub Trending response is not the weekly view.");
            return new HotspotSnapshot { sourceId = Weekly, items = items.ToArray(), truncated = truncated };
        }

        private static bool IsWeeklySelection(HtmlNode node)
        {
            if (node.Name == "span")
                return String.Equals(Text(node), "This week", StringComparison.OrdinalIgnoreCase);
            string href = WebUtility.HtmlDecode(node.GetAttributeValue("href", ""));
            return href.StartsWith("/trending?", StringComparison.Ordinal) &&
                href.Substring(href.IndexOf('?') + 1).Split('&').Contains("since=weekly");
        }

        private static string Text(HtmlNode node) => node == null ? null : HtmlEntity.DeEntitize(node.InnerText).Trim();

        private static long? ParseStars(string text)
        {
            if (text == null || !StarNumber.IsMatch(text)) return null;
            return long.TryParse(text.Replace(",", ""), NumberStyles.None, CultureInfo.InvariantCulture, out long stars)
                ? stars : (long?)null;
        }
    }
}
