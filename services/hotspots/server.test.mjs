import assert from "node:assert/strict";
import { once } from "node:events";
import { test } from "node:test";
import { createGateway } from "./server.mjs";

async function usingGateway(t, options) {
  const server = createGateway(options);
  server.listen(0, "127.0.0.1");
  await once(server, "listening");
  t.after(() => new Promise(resolve => server.close(resolve)));
  return "http://127.0.0.1:" + server.address().port;
}
const reply = data => new Response(JSON.stringify(data));
const fakeKey = "fixture-value-not-a-real-credential";
const mayDay = Date.parse("2026-05-01T10:00:00Z");

test("credential probe is scoped to one provider and accepts a successful empty Qianfan search", async () => {
  const calls = [];
  const gateway = createGateway({
    env: { QIANFAN_API_KEY: fakeKey, ZHIHU_ACCESS_SECRET: "test-zhihu-only" },
    fetchImpl: async (url, options) => {
      calls.push([url.host, options.headers.Authorization]);
      return reply({ references: [] });
    },
  });
  assert.equal(await gateway.probeProvider("baidu"), 0);
  await assert.rejects(gateway.probeProvider("external"), /unconfigured/);
  assert.deepEqual(calls, [["qianfan.baidubce.com", "Bearer " + fakeKey]]);
});

test("百度千帆 keeps individual fresh articles, filters homepages and deduplicates titles and URLs", async t => {
  let calls = 0;
  const base = await usingGateway(t, {
    env: { QIANFAN_API_KEY: fakeKey }, now: () => mayDay,
    fetchImpl: async (url, options) => {
      calls++;
      assert.equal(url.origin, "https://qianfan.baidubce.com");
      assert.equal(url.pathname, "/v2/ai_search/web_search");
      assert.equal(url.search, "");
      assert.equal(options.headers.Authorization, "Bearer " + fakeKey);
      assert.equal(options.method, "POST");
      assert.equal(options.redirect, "error");
      const input = JSON.parse(options.body);
      assert.equal(input.search_source, "baidu_search_v2");
      assert.equal(input.search_recency_filter, "day");
      assert.equal(input.messages[0].content, "site:chinanews.com.cn 5月1日 中新网 电");
      assert.deepEqual(input.resource_type_filter, [{ type: "web", top_k: 20 }]);
      await new Promise(resolve => setTimeout(resolve, 20));
      return reply({ references: [
        { title: "中国新闻_央视网(cctv.com)", url: "https://news.cctv.com/china/?keys=7557", date: "2026-05-01 17:55:00" },
        { title: "中国新闻网_梳理天下新闻", url: "https://www.chinanews.com.cn/", date: "2026-05-01 17:55:00" },
        { title: "国内新闻", url: "https://www.chinanews.com.cn/gn/index.shtml?from=search", date: "2026-05-01 17:56:00" },
        { title: "海外议会今日公布新会议议程", url: "https://www.chinanews.com.cn/gj/2026/05-01/10000001.shtml", date: "2026-05-01 17:57:00" },
        { title: "测试：今年首条跨省旅游公交开通_中新网", url: "https://www.chinanews.com.cn/sh/2026/05-01/10000001.shtml?utm_source=search#part", date: "2026-05-01 17:40:02", content: "正文不应被返回" },
        { title: "测试 今年首条跨省旅游公交开通", url: "https://www.chinanews.com.cn/sh/2026/05-01/10000002.shtml", date: "2026-05-01 17:10:00" },
        { title: "同链接的其他标题不能重复", url: "https://www.chinanews.com.cn/sh/2026/05-01/10000001.shtml", date: "2026-05-01 17:09:00" },
        { title: "旧闻刚更新但仍是去年事件", url: "https://www.chinanews.com.cn/sh/2025/05-01/10000003.shtml", date: "2026-05-01 17:55:00" },
        { title: "链接日期是今天但发布时间过旧", url: "https://www.chinanews.com.cn/sh/2026/05-01/10000004.shtml", date: "2022-11-04 12:22:00" },
        { title: "当前新闻明确不应来自仿冒站", url: "https://chinanews.com.cn.invalid/sh/2026/05-01/10000005.shtml", date: "2026-05-01 17:55:00" },
        ...Array.from({ length: 7 }, (_, i) => ({
          title: "第" + i + "条真实报道标题样本",
          url: "https://www.chinanews.com.cn/sh/2026/05-01/" + (10000010 + i) + ".shtml",
          date: i === 0 ? "2026-05-01" : "2026-05-01 12:00:00",
        })),
      ] });
    },
  });
  const [a,b] = await Promise.all([fetch(base+"/v1/hotspots/baidu"),fetch(base+"/v1/hotspots/baidu")]);
  const data = await a.json();
  assert.deepEqual(await b.json(), data);
  assert.equal(a.status, 200);
  assert.equal(calls, 1);
  assert.equal(data.items.length, 8);
  assert.ok(data.items.every(item => item.rank === null));
  assert.equal(data.items[0].title, "测试：今年首条跨省旅游公交开通");
  assert.equal(data.items[0].publishedAt, "2026-05-01T09:40:02.000Z");
  assert.equal(data.items[0].url, "https://www.chinanews.com.cn/sh/2026/05-01/10000001.shtml");
  assert.equal(data.items.find(item => item.title.startsWith("第0条")).publishedAt, null);
  assert.equal(data.items[1].linkType, "original");
  assert.doesNotMatch(JSON.stringify(data), /fixture-value|正文/);
  assert.equal((await fetch(base+"/v1/hotspots/zhihu")).headers.get("x-nono-hotspot-status"), "unconfigured");
});

test("uses yesterday before 06:00 in China, then a bounded Xinhua fallback; never pads with landing pages", async t => {
  const calls = [];
  const base = await usingGateway(t, {
    env: { QIANFAN_API_KEY: fakeKey }, now: () => Date.parse("2026-05-01T17:00:00Z"),
    fetchImpl: async (_url, options) => {
      calls.push(JSON.parse(options.body).messages[0].content);
      if (calls.length === 1) return reply({ references: [
        { title: "国内新闻", url: "https://www.chinanews.com.cn/china", date: "2026-05-02 00:20:00" },
      ] });
      return reply({ references: [
        { title: "测试样报：新材料产业项目今天投产", url: "https://www.news.cn/20260501/4dd1f512c9934cfca7db1a8812276049/c.html", date: "2026-05-01 23:00:00" },
        { title: "新华网新闻频道", url: "https://www.news.cn/politics/index.htm", date: "2026-05-01 22:00:00" },
      ] });
    },
  });
  const response = await fetch(base+"/v1/hotspots/baidu");
  assert.equal(response.status, 200);
  assert.equal((await response.json()).items.length, 1);
  assert.deepEqual(calls, ["site:chinanews.com.cn 5月1日 中新网 电", "site:news.cn 5月1日 新华社 电"]);
});

test("an empty eligible shortlist does not publish portal titles", async t => {
  const base = await usingGateway(t, {
    env: { QIANFAN_API_KEY: fakeKey, NONO_BAIDU_SEARCH_QUERY: "测试词" },
    now: () => mayDay,
    fetchImpl: async () => reply({ references: [
      { title: "澎湃快讯|实时新闻滚动更新_澎湃新闻", url: "https://www.thepaper.cn/expressNews?startTime=1", date: "2026-05-01 17:00:00" },
    ] }),
  });
  const response = await fetch(base+"/v1/hotspots/baidu");
  assert.equal(response.status, 503);
  assert.deepEqual(await response.json(), { sourceId: "baidu", error: "no-current-headlines" });
});

test("old cache survives upstream quota errors and expires; retries observe backoff", async t => {
  let calls = 0, clock = mayDay;
  const base = await usingGateway(t, {
    env: { QIANFAN_API_KEY: fakeKey, NONO_BAIDU_SEARCH_QUERY: "测试词" }, now: () => clock, freshFor: 1000, staleFor: 400_000,
    fetchImpl: async () => ++calls === 1
      ? reply({ references: [{ title: "测试旧条目：本地新公交即将开通", url: "https://www.chinanews.com.cn/sh/2026/05-01/10000001.shtml" }] })
      : new Response("{}", { status: 429, headers: { "Retry-After": "120" } }),
  });
  const get = () => fetch(base+"/v1/hotspots/baidu");
  const initial = await (await get()).json();
  clock += 1001;
  const stale = await (await get()).json();
  assert.equal(stale.status, "stale");
  assert.equal(stale.fetchedAt, initial.fetchedAt);
  assert.equal((await (await get()).json()).items[0].title, "测试旧条目：本地新公交即将开通");
  assert.equal(calls, 2);
  clock += 410_000;
  const gone = await get();
  assert.equal(gone.status, 429);
  assert.equal(gone.headers.get("retry-after"), "120");
  await get();
  assert.equal(calls, 3);
});

test("only the Qianfan configuration enables Baidu; upstream auth errors never leak upstream data", async t => {
  const off = await usingGateway(t, {
    env: { TIANAPI_KEY: fakeKey }, fetchImpl: async () => { throw new Error("unexpected request"); },
  });
  assert.equal((await (await fetch(off+"/healthz")).json()).configured.baidu, false);
  assert.equal((await fetch(off+"/v1/hotspots/baidu")).headers.get("x-nono-hotspot-status"), "unconfigured");
  const on = await usingGateway(t, {
    env: { QIANFAN_API_KEY: fakeKey, NONO_BAIDU_SEARCH_QUERY: "测试关键词" },
    fetchImpl: async (_url, options) => {
      assert.equal(JSON.parse(options.body).messages[0].content, "测试关键词");
      return new Response(JSON.stringify({ error: fakeKey }), { status: 401 });
    },
  });
  const rejected = await fetch(on+"/v1/hotspots/baidu");
  assert.equal(rejected.status, 503);
  assert.deepEqual(await rejected.json(), { sourceId: "baidu", error: "unavailable" });
});

test("知乎 server-side Bearer authentication; request paths do not override configuration", async t => {
  let calls = 0;
  const base = await usingGateway(t, {
    env: { NONO_ZHIHU_FEED_URL: "https://supplier.example/feed", NONO_ZHIHU_FEED_TOKEN: fakeKey },
    fetchImpl: async (url, options) => {
      calls++;
      assert.equal(url.href, "https://supplier.example/feed");
      assert.equal(options.headers.Authorization, "Bearer " + fakeKey);
      return reply({ updatedAt: "2026-05-01T00:00:00Z", items: [
        { itemId: "1", title: "知乎样本", url: "https://www.zhihu.com/question/100", rank: 4 },
        { itemId: "2", title: "非法链接", url: "file:///sensitive" },
      ] });
    },
  });
  assert.equal((await fetch(base+"/v1/hotspots/baidu")).status, 503);
  assert.equal((await fetch(base+"/v1/hotspots/zhihu?url=https://bad.example")).status, 404);
  assert.equal((await fetch(base+"/v1/hotspots/zhihu", { method: "POST" })).status, 405);
  const response = await fetch(base+"/v1/hotspots/zhihu");
  assert.equal(response.status, 200);
  const data = await response.json();
  assert.equal(data.items.length, 1);
  assert.equal(data.items[0].rank, 4);
  assert.equal(data.updatedAt, "2026-05-01T00:00:00.000Z");
  assert.equal(calls, 1);
});

test("知乎官方热榜 sends a current Unix timestamp and preserves rank without transmitting summary", async t => {
  const clock = 1_800_000_000_654;
  const base = await usingGateway(t, {
    env: { ZHIHU_ACCESS_SECRET: fakeKey, NONO_ZHIHU_FEED_URL: "https://unused.example/feed" },
    now: () => clock,
    fetchImpl: async (url, options) => {
      assert.equal(url.href, "https://developer.zhihu.com/api/v1/content/hot_list?Limit=30");
      assert.equal(options.headers.Authorization, "Bearer " + fakeKey);
      assert.equal(options.headers["X-Request-Timestamp"], "1800000000");
      assert.equal(options.headers["Content-Type"], "application/json");
      assert.equal(options.method, "GET");
      return reply({ Code: 0, Data: { Total: 3, Items: [
        { Title: "官方第一条", Url: "https://www.zhihu.com/question/123", Summary: "不要转发" },
        { Title: "重复", Url: "https://www.zhihu.com/question/123#anchor" },
        { Title: "官方第三条", Url: "https://zhuanlan.zhihu.com/p/123" },
      ] } });
    },
  });
  assert.equal((await (await fetch(base+"/healthz")).json()).configured.zhihu, true);
  const response = await fetch(base+"/v1/hotspots/zhihu");
  assert.equal(response.status, 200);
  const data = await response.json();
  assert.deepEqual(data.items.map(item => [item.title,item.rank]), [["官方第一条",1],["官方第三条",3]]);
  assert.doesNotMatch(JSON.stringify(data), /不要转发|fixture-value/);
});
