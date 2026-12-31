"use strict";

(() => {
  const labels = {baidu:"百度千帆搜索", zhihu:"知乎热榜", bbc:"BBC World", hn:"Hacker News"};
  const groups = {
    domestic:{label:"国内热点", sources:["baidu","zhihu"]},
    world:{label:"国际新闻", sources:["bbc"]},
    tech:{label:"科技热榜", sources:["hn"]},
  };
  const dateFormat = new Intl.DateTimeFormat("zh-CN", {month:"numeric",day:"numeric",hour:"2-digit",minute:"2-digit"});
  const views = new Map();
  let domestic = "baidu";
  let visible = false;
  let entered = false;
  let ready = false;
  let visit = 0;
  let timer;
  let automatic;
  let manual;
  const configRoute = "settings/hotspots";
  let returnRoute = "hotspots/domestic";
  let settingState;
  let checkingSettings;
  let editingProvider;
  let gatewayState;
  let checkingGateway;
  let gatewayOperation;
  let gatewayRevision = 0;

  paths.hotspots = '<rect x="4" y="4" width="16" height="16" rx="2"/><path d="M8 15h8M8 12h8M8 9h4"/>';
  pages.hotspots = {name:"今日热点", icon:"hotspots", intro:"浏览国内热点、国际新闻和科技热门。"};
  commands.push(["今日热点","hotspots","go:hotspots",pages.hotspots.intro]);
  const oldFrame = renderFrame;
  renderFrame = page => {
    oldFrame(page);
    const nav = document.querySelector("#nav .nav-group");
    const link = node("a","nav-link");
    link.href = "#hotspots";
    const sidebarLabel = "热点关注";
    link.title = sidebarLabel;
    link.setAttribute("aria-label",sidebarLabel);
    if (page === "hotspots") link.setAttribute("aria-current","page");
    link.insertAdjacentHTML("afterbegin",icon("hotspots"));
    link.append(node("span","",sidebarLabel));
    nav.append(link);
  };
  renderPages.hotspots = () => {
    queueMicrotask(paint);
    return header("hotspots") + '<section class="card hot-card" aria-label="今日热点"><div id="hotspots-content"></div></section>';
  };
  const originalSettings = renderPages.settings;
  renderPages.settings = sub => {
    queueMicrotask(mountSettings);
    return originalSettings(sub);
  };

  function node(tag, cls, text) {
    const el = document.createElement(tag);
    if (cls) el.className = cls;
    if (text !== undefined) el.textContent = text;
    return el;
  }

  function stamp(value) {
    const date = new Date(value);
    return value && Number.isFinite(date.valueOf()) ? dateFormat.format(date) : "";
  }

  function button(label, key, onclick, cls = "btn") {
    const element = node("button",cls,label);
    element.type = "button";
    element.dataset.hotKey = key;
    element.onclick = onclick;
    return element;
  }

  function mountSettings() {
    const {page,sub} = route();
    if (page !== "settings") return;
    const tabs = main.querySelector('[aria-label="设置分类"]');
    if (!tabs) return;
    const active = sub === "hotspots";
    if (!tabs.querySelector('[data-hot-key="settings-tab"]')) {
      const option = button("热点数据源","settings-tab",() => go(configRoute),"");
      option.setAttribute("aria-pressed",String(active));
      tabs.append(option);
    }
    if (!active) return;
    tabs.querySelectorAll("[data-action]").forEach(element => element.setAttribute("aria-pressed","false"));
    const previous = main.querySelector("#hotspot-config");
    const focusKey = previous?.contains(document.activeElement) ? document.activeElement.dataset.hotKey : null;
    const block = node("section","card hot-config");
    block.id = "hotspot-config";
    block.setAttribute("aria-label","热点数据源");
    const top = node("header","card-top");
    top.append(node("h2","","热点数据源"),button("返回今日热点","return-hotspots",() => go(returnRoute),"btn flat"));
    const body = node("div","hot-config-body");
    body.append(node("p","soft",settingState?.external
      ? "当前使用外部网关，请在网关的部署端维护凭据。"
      : "分别验证并保存百度千帆和知乎凭据。输入在本机安全窗口进行，已有凭据不会回显。"));
    for (const [id, name, description] of [
      ["baidu","百度千帆","填写已开通网页搜索权限的 API Key。"],
      ["zhihu","知乎热榜","填写知乎数据开放平台的 Access Secret。"],
    ]) {
      const item = node("div","hot-config-row");
      const copy = node("div","row-main");
      copy.append(node("strong","",name),node("small","soft",description));
      const state = node("span","soft hot-config-state",!settingState ? "读取中…" : settingState.external
        ? "外部网关" : (settingState[id] ? "已配置" : "未配置"));
      const edit = button(editingProvider === id ? "配置中…" : (settingState?.[id] ? "编辑" : "配置"),
        "edit:"+id,() => editSettings(id));
      edit.setAttribute("aria-label", (settingState?.[id] ? "编辑" : "配置") + name);
      edit.disabled = !settingState || !!editingProvider || settingState.external;
      item.append(copy,state,edit);
      body.append(item);
    }
    block.append(top,body);
    if (previous) previous.replaceWith(block);
    else tabs.parentElement.replaceChildren(tabs,block);
    if (focusKey) [...block.querySelectorAll("button")].find(element =>
      element.dataset.hotKey === focusKey && !element.disabled)?.focus({preventScroll:true});
    if (!settingState && !checkingSettings) loadSettings();
  }

  function loadSettings() {
    checkingSettings = request("hotspot-config",{action:"read"}).then(data => {
      if (!data) return;
      settingState = data;
      mountSettings();
    }).catch(report).finally(() => { checkingSettings = undefined; });
  }

  async function editSettings(id) {
    if (editingProvider || !settingState || settingState.external) return;
    editingProvider = id;
    mountSettings();
    try {
      const result = await request("hotspot-config",{action:"edit",source:id});
      if (result?.state) settingState = result.state;
      if (result?.applied) showToast("已更新" + (id === "baidu" ? "百度千帆" : "知乎热榜") + "配置");
    } catch (error) { report(error); }
    finally { editingProvider = undefined; mountSettings(); }
  }

  function isDomesticPage() {
    const {page, sub} = route();
    return page === "hotspots" && (!sub || sub === "domestic");
  }

  function loadGatewayStatus() {
    if (!visible || !isDomesticPage() || checkingGateway || gatewayOperation) return;
    const revision = gatewayRevision;
    checkingGateway = request("hotspot-config",{action:"gateway-status"}).then(state => {
      if (state && revision === gatewayRevision) {
        gatewayState = state;
        paint();
      }
    }).catch(() => {}).finally(() => { checkingGateway = undefined; });
  }

  async function changeGateway(stopping) {
    if (!isDomesticPage() || !gatewayState || gatewayState.external || gatewayOperation) return;
    if (stopping ? !gatewayState.managed : (gatewayState.managed || gatewayState.running)) return;
    gatewayOperation = stopping ? "stop-gateway" : "start-gateway";
    ++gatewayRevision;
    paint();
    try {
      gatewayState = await request("hotspot-config",{action:gatewayOperation});
      showToast(stopping ? "本机网关已关闭，国内热点暂停刷新" : "本机网关已启动，正在刷新国内热点");
    } catch (error) { report(error); }
    finally {
      gatewayOperation = undefined;
      paint();
    }
  }

  function paint() {
    if (route().page !== "hotspots") return;
    const content = document.querySelector("#hotspots-content");
    if (!content) return;
    const previous = content.contains(document.activeElement) ? document.activeElement.dataset.hotKey : null;
    const tab = Object.hasOwn(groups,route().sub) ? route().sub : "domestic";
    const sources = groups[tab].sources;
    const source = tab === "domestic" ? domestic : sources[0];
    const view = views.get(source);
    const row = node("div","hot-toolbar");
    const tabs = node("div","tabs");
    tabs.setAttribute("role","group");
    tabs.setAttribute("aria-label","热点分类");
    for (const [id, value] of Object.entries(groups)) {
      const tabButton = button(value.label,"tab:"+id,() => go("hotspots/"+id),"");
      tabButton.setAttribute("aria-pressed",String(tab === id));
      tabs.append(tabButton);
    }
    const anyEnabled = sources.some(id => views.get(id)?.status !== "unconfigured");
    const now = Date.now();
    const onCooldown = sources.every(id => {
      const model = views.get(id);
      return model?.status === "unconfigured" || Date.parse(model?.retryAt) > now;
    });
    const localControls = tab === "domestic" && gatewayState && !gatewayState.external &&
      (gatewayState.managed || gatewayState.baidu || gatewayState.zhihu);
    const changingLocal = tab === "domestic" && !!gatewayOperation;
    const localOffline = localControls && !gatewayState.running;
    const isRefreshing = !localOffline && (!!manual || (!!automatic && (!view?.items?.length && view?.status !== "unconfigured")));
    const refresh = button(isRefreshing ? "刷新中…" : "刷新","refresh",() => refreshPage(tab));
    refresh.disabled = !ready || changingLocal || localOffline || !!manual || !anyEnabled || onCooldown;
    if (localOffline) refresh.title = "本机网关未运行";
    else if (onCooldown && anyEnabled) refresh.title = "暂未到下次刷新时间";
    const tools = node("div","hot-toolbar-actions");
    if (localControls) {
      const stopping = gatewayState.managed;
      const label = gatewayOperation === "stop-gateway" ? "关闭中…" : gatewayOperation === "start-gateway" ? "启动中…" :
        stopping ? "关闭网关" : gatewayState.running ? "网关运行中" : "启动网关";
      const gateway = button(label,stopping ? "stop-gateway" : "start-gateway",() => changeGateway(stopping));
      gateway.disabled = !ready || changingLocal || (!stopping && gatewayState.running);
      tools.append(gateway);
    }
    tools.append(button("编辑配置","edit-config",() => {
      returnRoute = "hotspots/" + tab;
      settingState = undefined;
      go(configRoute);
    },"btn flat"),refresh);
    row.append(tabs,tools);

    const info = node("div","hot-source");
    if (tab === "domestic") {
      const chooser = node("div","tabs hot-sources");
      chooser.setAttribute("role","group");
      chooser.setAttribute("aria-label","国内热点来源");
      for (const id of sources) {
        const option = button(labels[id],"source:"+id,() => { domestic = id; paint(); },"");
        option.setAttribute("aria-pressed",String(source === id));
        chooser.append(option);
      }
      info.append(chooser);
    } else {
      info.append(node("strong","",labels[source]));
    }
    const fetched = stamp(view?.fetchedAt);
    const updated = stamp(view?.updatedAt);
    const text = fetched ? (view.status === "stale" || localOffline ? "上次成功于 " + fetched : "最近获取 " + fetched)
      : view?.status === "rate-limited" ? "数据源限流，请稍后重试" : "";
    const status = node("span","soft",text + (updated ? " · 源更新 " + updated : ""));
    status.setAttribute("role","status");
    if (text || updated) info.append(status);

    const list = node("div","hot-body");
    list.setAttribute("aria-busy",String(isRefreshing));
    if (view?.items?.length) {
      const results = node("ul","hot-list");
      results.setAttribute("aria-label",labels[source]);
      for (const item of view.items) {
        const li = node("li","hot-item");
        if (item.rank) li.append(node("span","hot-rank","#"+item.rank));
        const title = button(item.title,"item:"+item.itemId,() => {
          request("hotspots",{action:"open",source,itemId:item.itemId}).catch(report);
        },"hot-title");
        const target = item.linkType === "search" ? "在百度搜索" : item.linkType === "discussion" ? "打开讨论" : "打开原文";
        title.title = target;
        title.setAttribute("aria-label",item.title+" · "+target);
        const published = stamp(item.publishedAt);
        li.append(title,node("small","soft hot-meta",[labels[source], published, target].filter(Boolean).join(" · ")));
        results.append(li);
      }
      list.append(results);
    } else {
      const notReady = view?.status === "unconfigured";
      const message = notReady ? (source === "baidu" ? "尚未配置百度千帆搜索。" : "尚未配置知乎数据源。")
        : changingLocal || isRefreshing || !ready ? "正在读取热点…"
        : localOffline ? "本机网关未运行，启动后即可刷新国内热点。" : "暂无可显示的热点";
      list.append(node("p","soft hot-empty",message));
      if (ready && !isRefreshing && !changingLocal && !localOffline && !notReady && !onCooldown)
        list.append(button("重试","retry",() => refreshPage(tab)));
    }
    content.replaceChildren(row,info,list);
    if (previous) {
      const replacement = [...content.querySelectorAll("button")].find(element =>
        element.dataset.hotKey === previous && !element.disabled);
      if (replacement) replacement.focus({preventScroll:true});
    }
  }

  function refreshPage(tab = "all") {
    if (!entered || !ready || (tab === "all" && automatic) || (tab !== "all" && manual)) return;
    const epoch = visit;
    const task = request("hotspots",{action:"refresh",tab,visit:epoch}).catch(error => {
      if (epoch === visit) report(error);
    }).finally(() => {
      if (epoch !== visit) return;
      if (tab === "all") automatic = undefined;
      else manual = undefined;
      paint();
    });
    if (tab === "all") automatic = task;
    else manual = task;
    paint();
  }

  function syncRoute(refreshTab = "all") {
    if (visible && route().page === "hotspots") {
      loadGatewayStatus();
      if (entered) return;
      entered = true;
      const epoch = ++visit;
      request("hotspots",{action:"enter"}).then(data => {
        if (epoch !== visit) return;
        views.clear();
        (data || []).forEach(value => views.set(value.sourceId,value));
        ready = true;
        paint();
        refreshPage(refreshTab);
        let ticks = 0;
        timer = setInterval(() => {
          loadGatewayStatus();
          if (++ticks % 6 === 0) refreshPage();
          else paint();
        },10000);
      }).catch(error => {
        if (epoch !== visit) return;
        ready = true;
        paint();
        report(error);
      });
    } else if (entered) {
      entered = false;
      ready = false;
      automatic = manual = undefined;
      clearInterval(timer);
      ++visit;
      request("hotspots",{action:"leave"}).catch(() => {});
    }
  }

  window.addEventListener("hashchange",() => syncRoute());
  webView.addEventListener("message",event => {
    const {evt, value} = event.data;
    if (evt === "navigate-hotspots") go("hotspots");
    if (evt === "hotspots-config-changed") {
      ++gatewayRevision;
      gatewayState = event.data.gatewayState || undefined;
      if (entered) {
        entered = ready = false;
        automatic = manual = undefined;
        clearInterval(timer);
        ++visit;
        syncRoute(event.data.refreshDomestic ? "domestic" : "all");
      }
    }
    if (evt === "panel-visibility") {
      visible = event.data.visible;
      syncRoute();
    }
    if (evt === "hotspots-update" && entered && Number(event.data.visit) === visit && value) {
      views.set(value.sourceId,value);
      paint();
    }
  });
})();
