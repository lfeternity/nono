import { createServer } from "node:http";
import { pathToFileURL } from "node:url";

const QIANFAN_WEB_SEARCH = "https://qianfan.baidubce.com/v2/ai_search/web_search";
const ZHIHU_HOT_LIST = "https://developer.zhihu.com/api/v1/content/hot_list";
const maxHeadlineAge = 48 * 60 * 60_000;
const chinaOffset = 8 * 60 * 60_000;
const minimumHeadlines = 8;
const sourceIds = new Set(["baidu", "zhihu"]);
const byteLimit = 1024 * 1024;
const itemLimit = 30;
const cacheMs = 15 * 60_000;
const staleMs = 24 * 60 * 60_000;
const minimumRetryMs = 60_000;

class UpstreamError extends Error {
  constructor(code, delay = minimumRetryMs) {
    super(code);
    this.code = code;
    this.delay = delay;
  }
}

function text(value, max = 300) {
  return typeof value === "string" ? value.trim().replace(/[\r\n\t]/g, " ").slice(0, max) : "";
}

function httpUrl(value, httpsOnly = false) {
  try {
    if (typeof value !== "string" || value.length > 2048 || /[\u0000-\u001f\u007f]/.test(value)) return null;
    const url = new URL(value);
    return ((url.protocol === "https:" || (!httpsOnly && url.protocol === "http:")) &&
      !url.username && !url.password) ? url : null;
  } catch {
    return null;
  }
}

function iso(input) {
  return typeof input === "string" && Number.isFinite(Date.parse(input)) ? new Date(input).toISOString() : null;
}

function chinaDay(now, offset = 0) {
  return new Date(now + chinaOffset + offset * 86_400_000);
}

function chinaDayStart(day) {
  return Date.UTC(day.getUTCFullYear(), day.getUTCMonth(), day.getUTCDate()) - chinaOffset;
}

function chinaDate(year, month, day) {
  const utc = Date.UTC(+year, +month - 1, +day);
  const calendar = new Date(utc);
  return calendar.getUTCFullYear() === +year && calendar.getUTCMonth() === +month - 1 &&
    calendar.getUTCDate() === +day ? utc - chinaOffset : null;
}

function publication(value) {
  if (typeof value !== "string") return null;
  const local = /^(20\d{2})[-/](\d{1,2})[-/](\d{1,2})(?:[ T](\d{1,2}):(\d{2})(?::(\d{2}))?)?$/.exec(value.trim());
  if (local) {
    const [, year, month, day, clock, minute, second = "0"] = local;
    const start = chinaDate(year, month, day);
    if (start === null || +clock >= 24 || +minute >= 60 || +second >= 60) return null;
    return { ms: start + ((+clock || 0) * 3600 + (+minute || 0) * 60 + +second) * 1000, timed: clock !== undefined };
  }
  if (!/T\d{2}:\d{2}.*(?:Z|[+-]\d{2}:?\d{2})$/i.test(value)) return null;
  const ms = Date.parse(value);
  return Number.isFinite(ms) ? { ms, timed: true } : null;
}

function articlePath(url) {
  const host = url.hostname.toLowerCase();
  const at = domain => host === domain || host.endsWith("." + domain);
  const path = url.pathname;
  if (url.port || /^\/(?:m\/)?(?:gj|world|international|worldnews)\//i.test(path)) return false;
  if (at("chinanews.com.cn") || at("chinanews.com")) return /\/20\d{2}\/\d{2}-\d{2}\/\d{6,}\.shtml$/i.test(path);
  if (at("news.cn") || at("xinhuanet.com")) {
    return /\/20\d{6}\/[0-9a-f]{20,}\/c\.html$/i.test(path) || /\/20\d{2}-\d{2}\/\d{2}\/c_\d{6,}\.htm[l]?$/i.test(path);
  }
  if (at("cctv.com") || at("cctv.cn")) return /\/20\d{2}\/\d{2}\/\d{2}\/ARTI[a-z0-9]{8,}\.shtml$/i.test(path);
  if (at("people.com.cn")) return /\/20\d{2}\/\d{4}\/c\d{3,}-\d{6,}\.html$/i.test(path);
  if (at("thepaper.cn")) return /\/newsDetail_forward_\d{6,}\/?$/.test(path);
  return false;
}

function pathDate(path) {
  const date = /\/(20\d{2})[-/]?(\d{2})[-/]?(\d{2})\//.exec(path);
  return date ? chinaDate(date[1], date[2], date[3]) : null;
}

function canonicalArticle(url) {
  url.hash = "";
  for (const key of [...url.searchParams.keys()]) {
    if (/^(?:utm_.+|spm|from|source|share_.+|share|wfr)$/i.test(key)) url.searchParams.delete(key);
  }
  return url.href;
}

function newsCandidates(results, now) {
  const recentDay = chinaDayStart(chinaDay(now, -1));
  return results.flatMap(entry => {
    const url = httpUrl(entry?.url);
    if (!url || !articlePath(url)) return [];
    const pathDay = pathDate(url.pathname);
    const published = publication(entry?.date) ?? publication(entry?.publishedAt);
    if (pathDay !== null && (pathDay < recentDay || pathDay > chinaDayStart(chinaDay(now)))) return [];
    if (published && (published.ms > now + 60 * 60_000 || now - published.ms > maxHeadlineAge)) return [];
    if (!published && pathDay === null) return [];
    const title = text(entry?.title).replace(/<\/?(?:em|strong|b)(?:\s[^>]*)?>/gi, "")
      .replace(/\s*(?:_|\||｜|[-－—]\s*)\s*(?:中国新闻网|中新网|新华网|新华社|央视网(?:\(cctv\.com\))?|人民网|澎湃新闻)$/u, "").trim();
    const signature = title.normalize("NFKC").toLowerCase().replace(/[^\p{L}\p{N}]+/gu, "");
    if (signature.length < 6 || /(?:^|[_｜|])(新闻频道|新闻中心|今日热点|此刻热榜|梳理天下新闻|实时新闻滚动更新)(?:$|[_｜|])/u.test(title)) return [];
    return [{ title, signature, url: canonicalArticle(url), sortTime: published?.ms ?? pathDay,
      publishedAt: published?.timed ? new Date(published.ms).toISOString() : null }];
  });
}

function selectHeadlines(candidates) {
  const titles = new Set(), links = new Set();
  return candidates.sort((a, b) => b.sortTime - a.sortTime).filter(item => {
    if (titles.has(item.signature) || links.has(item.url)) return false;
    titles.add(item.signature);
    links.add(item.url);
    return true;
  }).slice(0, 15);
}

function dateQuery(day) {
  return (day.getUTCMonth() + 1) + "月" + day.getUTCDate() + "日";
}

function retryDelay(input, now) {
  if (!input) return minimumRetryMs;
  if (/^\d+$/.test(input)) return Math.min(Number(input) * 1000, staleMs);
  const time = Date.parse(input);
  return Number.isFinite(time) ? Math.max(0, time - now) : minimumRetryMs;
}

async function jsonResponse(response, now) {
  if (!response.ok) {
    await response.body?.cancel().catch(() => {});
    if (response.status === 429) throw new UpstreamError("rate-limited", retryDelay(response.headers.get("retry-after"), now));
    throw new UpstreamError("unavailable", retryDelay(response.headers.get("retry-after"), now));
  }
  if (Number(response.headers.get("content-length")) > byteLimit || !response.body) {
    await response.body?.cancel().catch(() => {});
    throw new UpstreamError("invalid-response");
  }
  const reader = response.body.getReader();
  const chunks = [];
  let size = 0;
  try {
    for (;;) {
      const { done, value } = await reader.read();
      if (done) break;
      size += value.byteLength;
      if (size > byteLimit) throw new UpstreamError("invalid-response");
      chunks.push(value);
    }
    return JSON.parse(Buffer.concat(chunks, size).toString("utf8"));
  } finally {
    await reader.cancel().catch(() => {});
  }
}

function normalize(sourceId, list) {
  if (!Array.isArray(list)) throw new UpstreamError("invalid-response");
  const items = [], ids = new Set(), urls = new Set();
  for (const record of list) {
    const title = text(record?.title);
    const url = httpUrl(record?.url);
    if (!title || !url) continue;
    const key = new URL(url);
    key.hash = "";
    const itemId = text(record?.itemId) || key.href;
    if (ids.has(itemId) || urls.has(key.href)) continue;
    ids.add(itemId);
    urls.add(key.href);
    items.push({
      sourceId, itemId, title, url: url.href,
      linkType: record.linkType === "search" ? "search" : "original",
      rank: Number.isSafeInteger(record.rank) && record.rank > 0 && record.rank < 2147483648 ? record.rank : null,
      publishedAt: iso(record.publishedAt),
    });
    if (items.length === itemLimit) break;
  }
  if (!items.length) throw new UpstreamError("invalid-response");
  return items;
}

export function createGateway({ env = process.env, fetchImpl = fetch, now = Date.now,
  freshFor = cacheMs, staleFor = staleMs } = {}) {
  const key = env.QIANFAN_API_KEY?.trim();
  const baiduQuery = text(env.NONO_BAIDU_SEARCH_QUERY, 200);
  const zhihuKey = env.ZHIHU_ACCESS_SECRET?.trim();
  const zhihu = httpUrl(env.NONO_ZHIHU_FEED_URL, true);
  const zhihuToken = env.NONO_ZHIHU_FEED_TOKEN?.trim();
  const configured = { baidu: Boolean(key), zhihu: Boolean(zhihuKey || zhihu) };
  const slots = new Map([...sourceIds].map(id => [id, { retry: 0 }]));

  async function requestJson(url, extra = {}, payload = undefined, timeout = 5500) {
    const headers = { Accept: "application/json", ...extra };
    if (payload !== undefined) headers["Content-Type"] = "application/json";
    return jsonResponse(await fetchImpl(url, { headers, redirect: "error",
      method: payload === undefined ? "GET" : "POST",
      body: payload === undefined ? undefined : JSON.stringify(payload),
      signal: AbortSignal.timeout(timeout) }), now());
  }

  async function qianfan(query, timeout) {
    const data = await requestJson(new URL(QIANFAN_WEB_SEARCH), { Authorization: "Bearer " + key }, {
      messages: [{ role: "user", content: query }],
      search_source: "baidu_search_v2",
      resource_type_filter: [{ type: "web", top_k: 20 }],
      search_recency_filter: "day",
    }, timeout);
    const results = Array.isArray(data?.references) ? data.references : data?.search_results;
    if (!Array.isArray(results)) throw new UpstreamError("invalid-response");
    return newsCandidates(results, now());
  }

  function qianfanQuery() {
    const day = chinaDay(now());
    const firstDay = day.getUTCHours() < 6 ? chinaDay(now(), -1) : day;
    const date = dateQuery(firstDay);
    return { first: baiduQuery || "site:chinanews.com.cn " + date + " 中新网 电", date };
  }

  async function upstream(sourceId) {
    if (sourceId === "baidu") {
      const { first, date } = qianfanQuery();
      let headlines = selectHeadlines(await qianfan(first, baiduQuery ? 5500 : 3900));
      if (!baiduQuery && headlines.length < minimumHeadlines) {
        try {
          const other = await qianfan("site:news.cn " + date + " 新华社 电", 2600);
          headlines = selectHeadlines([...headlines, ...other]);
        } catch (error) {
          if (!headlines.length) throw error;
        }
      }
      if (!headlines.length) throw new UpstreamError("no-current-headlines");
      return { items: normalize(sourceId, headlines), updatedAt: null };
    }
    if (zhihuKey) {
      const url = new URL(ZHIHU_HOT_LIST);
      url.searchParams.set("Limit", String(itemLimit));
      const data = await requestJson(url, {
        Authorization: "Bearer " + zhihuKey,
        "X-Request-Timestamp": String(Math.floor(now() / 1000)),
        "Content-Type": "application/json",
      });
      if (data?.Code === 30001) throw new UpstreamError("rate-limited");
      if (data?.Code !== 0 || !Array.isArray(data.Data?.Items)) throw new UpstreamError("unavailable");
      const list = data.Data.Items.map((entry, index) => ({
        title: entry?.Title, url: entry?.Url, rank: index + 1,
      }));
      return { items: normalize(sourceId, list), updatedAt: null };
    }
    const data = await requestJson(zhihu, zhihuToken ? { Authorization: "Bearer " + zhihuToken } : {});
    return { items: normalize(sourceId, data?.items), updatedAt: iso(data?.updatedAt) };
  }

  async function load(sourceId) {
    const slot = slots.get(sourceId);
    if (slot.data && now() - slot.at < freshFor) return slot.data;
    if (slot.data && now() - slot.at >= staleFor) slot.data = undefined;
    if (slot.flight) return slot.flight;
    if (now() < slot.retry) {
      if (slot.data) return { ...slot.data, status: "stale" };
      throw new UpstreamError(slot.code, slot.retry - now());
    }
    slot.flight = (async () => {
      try {
        const value = await upstream(sourceId);
        slot.at = now();
        slot.retry = 0;
        return slot.data = { sourceId, fetchedAt: new Date(slot.at).toISOString(), status: "ready", ...value };
      } catch (error) {
        slot.code = error instanceof UpstreamError ? error.code : "unavailable";
        slot.retry = now() + Math.max(minimumRetryMs, error instanceof UpstreamError ? error.delay : 0);
        if (slot.data && now() - slot.at < staleFor) return { ...slot.data, status: "stale" };
        throw new UpstreamError(slot.code, slot.retry - now());
      } finally {
        slot.flight = undefined;
      }
    })();
    return slot.flight;
  }

  function send(res, status, body, extra = {}) {
    res.writeHead(status, { "Content-Type": "application/json; charset=utf-8",
      "Cache-Control": "no-store", "X-Content-Type-Options": "nosniff", ...extra });
    res.end(JSON.stringify(body));
  }

  const server = createServer(async (req, res) => {
    if (req.method !== "GET") return send(res, 405, { error: "method-not-allowed" }, { Allow: "GET" });
    if (req.url === "/healthz")
      return send(res, 200, { status: "ok", configured });
    const match = /^\/v1\/hotspots\/(baidu|zhihu)$/.exec(req.url);
    if (!match) return send(res, 404, { error: "not-found" });
    const sourceId = match[1];
    if (!configured[sourceId])
      return send(res, 503, { sourceId, error: "unconfigured" }, { "X-NoNo-Hotspot-Status": "unconfigured" });
    try {
      send(res, 200, await load(sourceId));
    } catch (error) {
      const code = error instanceof UpstreamError ? error.code : "unavailable";
      const delay = error instanceof UpstreamError ? error.delay : minimumRetryMs;
      send(res, code === "rate-limited" ? 429 : 503, { sourceId, error: code },
        { "Retry-After": String(Math.max(1, Math.ceil(delay / 1000))) });
    }
  });
  server.probeProvider = async sourceId => {
    if (!sourceIds.has(sourceId) || !configured[sourceId]) throw new UpstreamError("unconfigured");
    // A valid Qianfan response may contain no eligible domestic articles at this time.
    if (sourceId === "baidu") return (await qianfan(qianfanQuery().first, 5500)).length;
    return (await upstream(sourceId)).items.length;
  };
  return server;
}

if (process.argv[1] && import.meta.url === pathToFileURL(process.argv[1]).href) {
  if (process.argv[2] === "--probe-provider") {
    try {
      await createGateway().probeProvider(process.argv[3]);
      console.log("PROVIDER_PROBE_OK");
    } catch {
      console.error("PROVIDER_PROBE_FAILED");
      process.exitCode = 3;
    }
  } else {
    const host = process.env.HOST || "127.0.0.1";
    const port = Number(process.env.PORT || 8787);
    if (!Number.isInteger(port) || port < 1 || port > 65535) throw new Error("Invalid PORT");
    createGateway().listen(port, host, () => console.log("NoNo hotspots gateway listening on " + host + ":" + port));
  }
}
