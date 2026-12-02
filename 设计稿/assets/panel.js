"use strict";

const paths = {
  home:'<path d="M3 10 12 3l9 7v10a1 1 0 0 1-1 1h-5v-7H9v7H4a1 1 0 0 1-1-1z"/>',
  link:'<path d="M10 13a4 4 0 0 0 6 0l3-3a4 4 0 0 0-6-6l-1.5 1.5M14 11a4 4 0 0 0-6 0l-3 3a4 4 0 0 0 6 6l1.5-1.5"/>',
  app:'<rect x="3" y="4" width="18" height="16" rx="2"/><path d="M3 9h18M7 6.5h.01m3 .0h.01"/>',
  tool:'<rect x="3" y="7" width="18" height="13" rx="2"/><path d="M8 7V5a1 1 0 0 1 1-1h6a1 1 0 0 1 1 1v2M3 12h18m-11 0v2h4v-2"/>',
  clip:'<rect x="5" y="5" width="14" height="16" rx="2"/><rect x="8" y="3" width="8" height="4" rx="1" fill="var(--surface)"/><path d="M9 12h6m-6 4h6"/>',
  note:'<path d="M6 3h12a2 2 0 0 1 2 2v10l-6 6H6a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2Zm8 18v-5h5M8 8h8m-8 4h6"/>',
  palette:'<path d="M12 3a9 9 0 1 0 0 18c1.8 0 2.4-1.5 1.7-2.7-.6-1.1.1-2.3 1.4-2.3H17a4 4 0 0 0 4-4 9 9 0 0 0-9-9Z"/><path d="M7.5 10h.01M10 7h.01m4.5 0h.01m3 3h.01" stroke-width="2.5"/>',
  settings:'<path d="M4 7h16M4 12h16M4 17h16"/><circle cx="9" cy="7" r="2" fill="var(--sidebar)"/><circle cx="15" cy="12" r="2" fill="var(--sidebar)"/><circle cx="9" cy="17" r="2" fill="var(--sidebar)"/>',
  right:'<path d="m9 5 7 7-7 7"/>', arrow:'<path d="M4 12h15m-6-6 6 6-6 6"/>',
  external:'<path d="M13 4h7v7m0-7-9 9m7 0v6a1 1 0 0 1-1 1H5a1 1 0 0 1-1-1V7a1 1 0 0 1 1-1h6"/>',
  search:'<circle cx="10.5" cy="10.5" r="5.5"/><path d="m15 15 5 5"/>',
  wave:'<path d="M8 13 5.3 9.2a1.6 1.6 0 0 0-2.6 1.9l4 5.7c1.4 2 3 3.2 6 3.2 4.2 0 6.3-2.6 6.3-6v-3a1.5 1.5 0 0 0-3 0v1-5a1.5 1.5 0 0 0-3 0v4-6a1.5 1.5 0 0 0-3 0v6-5a1.5 1.5 0 0 0-3 0v6M3 5l2-2m15 2 2 2"/>',
  scan:'<path d="M4 9V5a1 1 0 0 1 1-1h4m6 0h4a1 1 0 0 1 1 1v4m0 6v4a1 1 0 0 1-1 1h-4m-6 0H5a1 1 0 0 1-1-1v-4M8 12h8"/>',
  color:'<path d="m14 5 5 5m-7-3 5 5M5 15l9-9 4 4-9 9H5Zm12-9 1.5-1.5a1.5 1.5 0 0 1 2 2L19 8"/>',
  copy:'<rect x="8" y="8" width="12" height="13" rx="2"/><path d="M16 8V5a2 2 0 0 0-2-2H6a2 2 0 0 0-2 2v9a2 2 0 0 0 2 2h2"/>',
  text:'<path d="M6 3h8l4 4v14H6zM14 3v5h4M9 12h6m-6 4h6"/>',
  code:'<path d="m8 7-5 5 5 5m8-10 5 5-5 5m-3-12-2 14"/>',
  image:'<rect x="3" y="4" width="18" height="16" rx="2"/><circle cx="8" cy="9" r="1.5"/><path d="m4 17 5-5 3 3 3-3 5 5"/>',
  shield:'<path d="M12 22s7-3.5 7-9V5l-7-3-7 3v8c0 5.5 7 9 7 9Z"/><path d="m9 12 2 2 4-4"/>',
  minimize:'<path d="M5 12h14"/>', maximize:'<rect x="5" y="5" width="14" height="14" rx="1"/>',
  close:'<path d="m6 6 12 12M18 6 6 18"/>', plus:'<path d="M12 5v14M5 12h14"/>',
  refresh:'<path d="M20 7v5h-5m5 0a8 8 0 1 0-2 5.3"/><path d="M20 12h-1"/>',
  edit:'<path d="m4 16-1 5 5-1L20 8l-4-4L4 16Zm10-10 4 4"/>',
  trash:'<path d="M4 6h16M9 6V3h6v3M6 6l1 15h10l1-15M10 10v7m4-7v7"/>',
  check:'<path d="m5 12 4 4L19 6"/>', alert:'<circle cx="12" cy="12" r="9"/><path d="M12 8v5m0 3h.01"/>',
  cpu:'<rect x="6" y="6" width="12" height="12" rx="1"/><path d="M9 3v3m6-3v3M9 18v3m6-3v3M3 9h3m-3 6h3m12-6h3m-3 6h3M10 10h4v4h-4z"/>',
  disk:'<rect x="3" y="6" width="18" height="12" rx="2"/><path d="M3 13h18m-5 2.5h.01m2.5 0h.01"/>',
  folder:'<path d="M3 6h7l2 2h9v11H3z"/>', key:'<path d="M7 14a5 5 0 1 1 4.8-6.4L21 17v4h-4v-3h-3l-3-4Z"/><path d="M7 9h.01"/>',
  moon:'<path d="M20 15a8.5 8.5 0 0 1-11-11 8.5 8.5 0 1 0 11 11Z"/>',
  sun:'<circle cx="12" cy="12" r="4"/><path d="M12 2v3m0 14v3M2 12h3m14 0h3M5 5l2 2m10 10 2 2m0-14-2 2M7 17l-2 2"/>',
  play:'<path d="m8 5 11 7-11 7z"/>',
};

const icon = name => `<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="1.65" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">${paths[name] || ""}</svg>`;
const esc = value => String(value).replace(/[&<>"']/g, ch => ({"&":"&amp;","<":"&lt;",">":"&gt;",'"':"&quot;","'":"&#39;"}[ch]));
const box = (name, style = "") => `<span class="icon-box ${style}">${icon(name)}</span>`;
const action = (name, label, glyph = "", type = "") => `<button type="button" class="btn ${type}" data-action="${name}">${glyph ? icon(glyph) : ""}${label}</button>`;
const square = (name, label, glyph) => `<button type="button" class="square" data-action="${name}" aria-label="${label}" title="${label}">${icon(glyph)}</button>`;
const more = (page, label) => `<a href="#${page}" class="text-link">${label}${icon("right")}</a>`;
const pill = (label, style = "") => `<span class="pill ${style}"><i class="dot"></i>${label}</span>`;
const notice = (message, glyph = "shield", style = "") => `<p class="notice ${style}">${icon(glyph)}<span>${message}</span></p>`;
const section = (title, glyph, extra = "") => `<header class="card-top"><h2>${icon(glyph)}${title}</h2>${extra}</header>`;
const empty = (glyph, title, message, extra = "") => `<div class="empty">${box(glyph)}<h3>${title}</h3><p>${message}</p>${extra}</div>`;

const pages = {
  overview: {name:"总览", icon:"home", intro:"查看诺诺与 Codex 状态，打开常用桌面工具。"},
  links: {name:"网址直达", icon:"link", intro:"为常用网页设置关键词，查找后直接打开。"},
  apps: {name:"应用启动", icon:"app", intro:"集中管理常用应用、文件夹和命令入口。"},
  toolbox: {name:"工具箱", icon:"tool", intro:"查看系统负载，使用取色、区域翻译与端口查询。"},
  clipboard: {name:"剪贴板", icon:"clip", intro:"浏览本次开机期间复制的文本和图片，图片可在本机识别。"},
  notes: {name:"便签", icon:"note", intro:"按目录整理草稿、待办和工作记录。"},
  appearance: {name:"外观", icon:"palette", intro:"切换面板配色，立即预览应用效果。"},
  settings: {name:"设置", icon:"settings", intro:"管理助手、宠物动作、Codex 联动和全局快捷键。"},
};

const petStates = {
  idle: ["待机","诺诺在待命","目前没有正在运行的任务。你可以试试让诺诺打个招呼。"],
  running: ["运行中","Codex 正在工作","任务正在处理。你可以继续使用面板的其他工具。"],
  waiting: ["等待输入","Codex 在等你","回到 Codex 查看待回复的问题或待确认的请求。"],
  review: ["待检查","有结果待检查","回到 Codex 查看本次任务的变更和检查结果。"],
  failed: ["任务异常","Codex 遇到了问题","回到 Codex 查看错误详情，或刷新状态。"],
  waving: ["招手","诺诺向你打招呼","动作播完后会恢复当前 Codex 状态。"],
  jumping: ["跳跃","诺诺跳了一下","动作播完后会恢复当前 Codex 状态。"],
  "running-right": ["向右移动","诺诺向右移动","动作播完后会恢复当前 Codex 状态。"],
  "running-left": ["向左移动","诺诺向左移动","动作播完后会恢复当前 Codex 状态。"],
};

const commands = [
  ...Object.entries(pages).map(([id, page]) => [page.name, page.icon, "go:"+id, page.intro]),
  ["翻译框选区域","scan","translation-run","从屏幕选区识别并翻译文字"],
  ["屏幕取色","color","color","拾取桌面上的颜色"],
  ["播放宠物动作","wave","pet","预览诺诺的动作"],
];

const entries = {
  links:[
    ["项目文档","https://docs.example.com/nono","今天 14:20","link"],
    ["Codex 文档","https://developers.openai.com/codex/","今天 11:37","code"],
    ["团队看板","https://board.example.com/","昨天 16:08","app"],
    ["设计参考","https://design.example.com/","昨天 10:40","palette"]
  ],
  apps:[
    ["项目目录","D:\\Programming\\project\\pets\\nono","今天 14:06","folder"],
    ["VS Code","code","今天 12:10","code"],
    ["Windows 终端","wt.exe","昨天 17:44","app"],
    ["下载文件夹","%USERPROFILE%\\Downloads","昨天 10:18","folder"]
  ]
};

const clips = {
  text:[
    ["npm run dev","文本 · 14:32","npm run dev","code"],
    ["项目文档地址","链接 · 14:17","https://docs.example.com/nono","link"],
    ["调试记录","文本 · 13:48","本地服务：127.0.0.1:5173\n待确认：核对快捷键与空状态。","text"]
  ],
  image:[["build-log.png","图片 · 14:26 · 960 × 540","Build completed\nPreview: http://127.0.0.1:5173\nReady in 482 ms","image"]]
};

const notes = [
  ["面板优化清单","项目记录","14:08","整理面板首屏的信息顺序。\n\n☑ 把 Codex 状态集中到总览\n☑ 常用工具保留一键入口\n☐ 核对图片识别失败和重试状态\n☐ 在窄窗口下检查导航和键盘焦点"],
  ["迭代前检查","项目记录","11:54","记录面板适配、图标资源和交互文案。"],
  ["临时灵感","随手记","昨天","把常用项目文档和启动入口收在面板里。"],
];

const query = new URLSearchParams(location.search);
const systemTheme = matchMedia("(prefers-color-scheme: dark)");
let codexState = Object.hasOwn(petStates, query.get("codex")) ? query.get("codex") : "idle";
const skins = [["classic","星白原型"],["arctic-blue","极地蓝"],["mint-guard","薄荷守卫"],["amber-core","琥珀核心"],["berry-neon","莓果霓虹"],["terminal-shadow","终端暗影"]];
const palettes = [["light","海雾蓝"],["cedar","雪松绿"],["graphite-amber","晨曦杏"],["slate-teal","云杉浅青"],["berry-ink","莓果墨"]];
const petImage = (id, skin = activeSkin) => "assets/pet-"+id+(skin === "classic" ? "" : "-"+skin)+".png";
let activeSkin = "classic";
let lightPalette = "light";
let theme = ["dark","light","system"].includes(query.get("theme")) ? query.get("theme") : "dark";
let shownPet = codexState;
let activeClip = 0;
let activeNote = 0;
let ocr = ["loading","error"].includes(query.get("state")) ? query.get("state") : "success";
let emptyClips = query.get("state") === "empty";
let searchTerm = "";
let portResult = null;
let toastTimer, petTimer, ocrTimer, restoreFocus;
let dialogHandler = null;
let preferences = {follow:true, startup:false, "hot-panel":true, "hot-translate":true, "hot-icons":true, "hot-taskbar":true, "hot-recycle":true, "hot-quick":true, "hot-desktop":true, "hot-click":false, "hot-stop":true, "hot-idle":false, "hot-running":false, "hot-waiting":false, "hot-review":false, "hot-failed":false};
const defaultPreferences = {...preferences};
const customKeys = {};
let translation = {language:"简体中文", provider:"本机服务", endpoint:"http://127.0.0.1:11434/v1", model:"qwen3:4b-instruct-2507-q4_K_M"};
let notePath = "%APPDATA%\\NoNoStandalone\\notes";
let sampled = false;
const main = document.querySelector("#main");
const dialog = document.querySelector("#dialog");
const toast = document.querySelector("#toast");

function route() {
  const [page, sub] = location.hash.slice(1).split("/");
  return {page:Object.hasOwn(pages,page) ? page : "overview", sub};
}

function renderFrame(page) {
  const groups = [
    ["工作台",["overview","links","apps","toolbox","clipboard","notes"]],
    ["偏好设置",["appearance","settings"]],
  ];
  document.querySelector("#nav").innerHTML = groups.map(([name, ids]) => `<div class="nav-group"><span class="nav-label">${name}</span>${ids.map(id => `<a href="#${id}" class="nav-link" title="${pages[id].name}" aria-label="${pages[id].name}" ${id === page ? 'aria-current="page"' : ""}>${icon(pages[id].icon)}<span>${pages[id].name}</span></a>`).join("")}</div>`).join("");
  document.querySelector("#connection").innerHTML = `<button type="button" class="connection" data-action="go:settings" aria-label="Codex 联动设置"><i class="dot"></i><div><strong>Codex 联动</strong><small>${preferences.follow ? "自动跟随已开启" : "自动跟随已关闭"}</small></div>${icon("right")}</button>`;
  document.querySelector("#statusbar").innerHTML = `<span>${icon("shield")}本地面板</span><span><i class="dot"></i>诺诺 · ${petStates[shownPet][0]}</span>`;
  document.querySelector("#title-actions").innerHTML = `<button type="button" data-action="window:min" aria-label="最小化" title="最小化">${icon("minimize")}</button><button type="button" data-action="window:max" aria-label="最大化" title="最大化">${icon("maximize")}</button><button type="button" data-action="window:close" aria-label="关闭窗口" title="关闭窗口">${icon("close")}</button>`;
}

function header(id, tools = "") {
  const page = pages[id];
  return `<header class="page-head"><div><div class="breadcrumb"><span>诺诺面板</span>${icon("right")}<span>${page.name}</span></div><h1>${page.name}</h1><p>${page.intro}</p></div><div class="head-tools">${tools}</div></header>`;
}

function overview() {
  const [label,title,body] = petStates[shownPet];
  const tiles = [
    ["translation-run","scan","翻译框选","识别并翻译选区文字",""],
    ["color","color","屏幕取色","拾取并复制颜色值","blue"],
    ["go:clipboard/image","image","图片识别","提取剪贴板图片文字","green"],
    ["note:new","note","新建便签","快速记录想法和待办","gold"],
  ];
  const recentClipboard = window.nonoLive ? window.nonoLive.recentClipboard() : emptyClips ? `<div class="list-row"><small class="soft">本次开机暂无剪贴板记录</small></div>` : [
    ["code","npm run dev","文本 · 14:32", "copy:text:0", "mono"],
    ["image","build-log.png","图片 · 14:26", "go:clipboard/image", ""]
  ].map(([glyph,name,meta,task,cls]) => `<div class="list-row">${box(glyph,glyph === "image" ? "blue" : "")}<div class="row-main"><b class="${cls}">${name}</b><small>${meta}</small></div>${square(task,task.startsWith("copy") ? "复制文本" : "查看图片",task.startsWith("copy") ? "copy" : "right")}</div>`).join("");
  const recentNotes = notes.slice(0,2).map(([title,folder,time],i) => `<div class="list-row">${box("note","gold")}<div class="row-main"><b>${esc(title)}</b><small>${esc(folder)} · ${time}</small></div>${square("note:open:"+i,"查看"+esc(title),"right")}</div>`).join("");
  return `<h1 class="overview-heading">${pages.overview.name}</h1>
   <section class="hero" aria-label="宠物与 Codex 状态">
     <div class="hero-top">
       <div class="hero-status"><span>${shownPet === codexState ? "Codex 状态" : "宠物动作预览"}</span>${pill(label,shownPet)}</div>
       <div class="hero-tools">
         <button type="button" class="command square" data-action="commands" aria-label="查找功能" aria-keyshortcuts="Control+K">${icon("search")}<kbd class="command-shortcut" aria-hidden="true">Ctrl+K</kbd></button>
         ${square("toggle-theme","切换明暗主题",document.documentElement.dataset.theme === "dark" ? "sun" : "moon")}
       </div>
     </div>
     <div class="hero-body">
       <div class="hero-copy">
         <h2>${title}</h2><p>${body}</p>
         <div class="actions">${shownPet === codexState && codexState !== "idle" ? action("go:settings","查看联动","settings","primary") : action("pet:play:waving","打个招呼","wave","primary")}${action("pet","宠物动作","play")}</div>
       </div>
       <div class="stage" aria-hidden="true"><i class="ring"></i><i class="ring inner"></i><i class="pet-shadow"></i><img class="pet-hero" src="${petImage(shownPet)}" alt=""><span class="stage-tag">${shownPet.toUpperCase()}</span></div>
     </div>
   </section>
   <section aria-labelledby="quick-heading"><header class="section-title"><h2 id="quick-heading">快捷工具</h2>${more("toolbox","打开工具箱")}</header>
   <div class="tile-grid">${tiles.map(([task,glyph,name,sub,style]) => `<button type="button" class="tile" data-action="${task}">${box(glyph,style)}${icon("arrow")}<strong>${name}</strong><small>${sub}</small></button>`).join("")}</div></section>
   <div class="split overview-bottom">
     <section class="card">${section("最近剪贴板","clip",more("clipboard","查看全部"))}${recentClipboard}</section>
     <section class="card">${section("最近便签","note",more("notes","查看全部"))}${recentNotes}</section>
   </div>`;
}

function entryRows(id) {
  const type = id === "links" ? "网址" : "应用";
  const found = entries[id].map((item,idx) => ({item,idx})).filter(({item}) => item.slice(0,2).join(" ").toLowerCase().includes(searchTerm.toLowerCase()));
  const rows = found.map(({item:[name,target,time,glyph],idx}) => `<tr>
    <td><span class="entry">${box(glyph)}${esc(name)}</span></td>
    <td><span class="truncate table-target mono" title="${esc(target)}">${esc(target)}</span></td>
    <td class="soft">${esc(time)}</td>
    <td><div class="actions">${action("entry:open:"+idx,id === "links" ? "打开" : "启动","external","flat")}${square("entry:edit:"+idx,"编辑"+esc(name),"edit")}${square("entry:delete:"+idx,"删除"+esc(name),"trash")}</div></td>
  </tr>`).join("");
  const content = rows ? `<div class="table-wrap"><table><thead><tr><th scope="col">关键词</th><th scope="col">${id === "links" ? "网址" : "目标"}</th><th scope="col">更新时间</th><th scope="col">操作</th></tr></thead><tbody>${rows}</tbody></table></div>` :
    empty(pages[id].icon, searchTerm ? "没有匹配的入口" : "还没有"+type+"入口", searchTerm ? "试试其他关键词。" : "新建入口后可以通过关键词找到它。");
  return {content, count:found.length};
}

function entryPage(id) {
  const {content,count} = entryRows(id);
  return header(id) + `<section class="card entry-card">
    <div class="table-tools">
      <label class="field-search">${icon("search")}<input id="entry-search" aria-label="筛选入口" placeholder="搜索关键词或目标" value="${esc(searchTerm)}"></label>
      <div class="table-tools-actions">
        <span class="soft" id="entry-count">${count} 个入口</span>
        ${action("entry:new",id === "links" ? "新建网址" : "新建应用","plus","primary")}
      </div>
    </div>
    <div id="entry-list">${content}</div>
  </section>`;
}

function toolbox() {
  const metrics = window.nonoLive ? window.nonoLive.metrics() : [["cpu","CPU","18%","当前处理器占用",18],["app","内存","42%","6.7 / 16 GB",42],["disk","磁盘 C:","64%","237 / 370 GB",64]];
  return header("toolbox") +
    `<div class="stack">
      <div class="metric-grid">${metrics.map(([glyph,title,value,sub,width]) => `<section class="card metric"><div class="metric-label">${icon(glyph)}${title}</div><strong>${value}</strong><div class="meter" aria-hidden="true"><i style="width:${width}%"></i></div><span class="soft">${sub}</span></section>`).join("")}</div>
      <div class="split">
        <section class="card">${section("屏幕取色","color")}<div class="pad"><p>从桌面任意位置拾取颜色，复制为 HEX 值。</p><div class="actions">${sampled ? (window.nonoLive ? window.nonoLive.swatch() : '<span class="sample-swatch"></span><strong class="mono">#72E6DB</strong>') : ""}${action("color","开始取色","color")}${sampled ? action("color:copy","复制颜色","copy","flat") : ""}</div></div></section>
        <section class="card">${section("区域翻译","scan")}<div class="pad"><p>框选屏幕内容，在选区中查看译文。</p><div class="actions">${action("translation-run","翻译框选","scan")}${action("translation","翻译设置","settings","flat")}</div></div></section>
      </div>
      <section class="card">${section("端口与进程","tool")}<form id="port-form" class="pad"><p>输入端口号、进程 ID 或进程名。</p><div class="actions query-controls" style="margin-top:12px"><label class="field-search">${icon("search")}<input id="port-input" required aria-label="端口或进程" placeholder="例如 5173 或 node" value="${esc(portResult?.key || "")}"></label><button class="btn primary">查询</button></div></form>
      ${window.nonoLive ? window.nonoLive.portRows() : portResult?.match ? `<div class="list-row"><div class="row-main"><b>node.exe</b><small>PID 12480 · TCP 5173 · 正在监听</small></div>${action("port:end","结束进程","close","negative")}</div>` : portResult ? '<div class="list-row"><span class="muted">未找到匹配进程。</span></div>' : ""}
      </section>
    </div>`;
}

function clipboard(sub) {
  const kind = sub === "image" ? "image" : "text";
  const selected = clips[kind][activeClip] || clips[kind][0] || ["","","",""];
  const isEmpty = window.nonoLive ? clips[kind].length === 0 : emptyClips;
  const ocrState = window.nonoLive ? (selected[6] || "error") : ocr;
  const tool = `<div class="tabs" role="group" aria-label="剪贴板内容类型"><button type="button" data-action="go:clipboard" aria-pressed="${kind === "text"}">${icon("text")}文本</button><button type="button" data-action="go:clipboard/image" aria-pressed="${kind === "image"}">${icon("image")}图片</button></div>`;
  const banner = notice("剪贴板记录会在关机或重启后清空。图片 OCR 在本机运行。");
  const list = `<section class="card">${section(kind === "text" ? "文本记录" : "图片记录",kind === "text" ? "text" : "image",`<span class="soft count">${clips[kind].length} 项</span>`)}${clips[kind].map(([title,meta,,glyph],i) => `<button class="select-row" data-action="clip:${i}" aria-pressed="${selected === clips[kind][i]}">${box(glyph,kind === "image" ? "blue" : "")}<span class="row-main"><b>${esc(title)}</b><small>${meta}</small></span></button>`).join("")}</section>`;
  const ocrContent = {
    loading:notice("正在初始化本地模型并识别图片…","refresh"),
    error:notice("本地识别引擎初始化失败。你可以重新识别，或检查 OCR 模型是否已安装。","alert","bad"),
    success:`<pre>${esc(selected[2])}</pre>`,
  };
  const detail = `<section class="card">
    ${section(kind === "text" ? "文本详情" : "图片与识别结果",kind === "text" ? "text" : "scan")}
    <div class="detail"><div><h3>${esc(selected[0])}</h3><p>${selected[1]}</p></div>
      ${kind === "text" ? `<pre>${esc(selected[2])}</pre>${action("copy:text:"+activeClip,"复制文本","copy","primary")}` : `
        ${window.nonoLive ? (selected[5] ? `<img class="sample-image" style="width:100%;max-height:250px;object-fit:contain" src="${esc(selected[5])}" alt="剪贴板图片预览">` : "") : '<div class="sample-image" aria-label="构建日志图片预览"><strong>Build completed</strong><span>Preview: http://127.0.0.1:5173</span><span>Ready in 482 ms</span></div>'}
        <div class="ocr-head"><b>识别文本</b>${ocrState === "success" ? pill("识别完成") : ocrState === "error" ? pill("识别失败","failed") : pill("识别中","running")}</div>
        ${ocrContent[ocrState]}
        <div class="actions"><button type="button" class="btn primary" data-action="copy:image:${window.nonoLive ? activeClip : 0}" ${ocrState !== "success" ? "disabled" : ""}>${icon("copy")}复制识别文本</button><button type="button" class="btn" data-action="ocr:retry" ${ocrState === "loading" ? "disabled" : ""}>${icon("refresh")}重新识别</button>${action("preview:save","保存图片","image","flat")}</div>`}
    </div></section>`;
  return header("clipboard") + `<div class="stack">
    <div class="clipboard-toolbar">${banner}${tool}</div>${isEmpty ?
    `<section class="card">${empty(kind === "image" ? "image" : "clip","暂无"+(kind === "image" ? "图片" : "文本")+"记录",kind === "image" ? "复制一张图片后，可在此查看并识别文字。" : "复制一段文本后，记录会显示在这里。")}</section>` :
    `<div class="clip-split">${list}${detail}</div>`}</div>`;
}

const rootFolder = "/";
const folderParent = key => key.slice(0,key.lastIndexOf("/")) || rootFolder;
const folderName = key => key === rootFolder ? "便签" : key.slice(key.lastIndexOf("/")+1);
const folderLabel = key => key === rootFolder ? "便签" : key.slice(1).split("/").join(" / ");
const inFolder = (key, folder) => key === folder || key.startsWith(folder === rootFolder ? "/" : folder+"/");
const folderId = key => "d"+key;
const noteId = key => "n"+key;
const expandedFolders = new Set([rootFolder]);
let selectedFolder = rootFolder;
let noteDrag = null;
let noteDrop = null;
let suppressNoteClick = false;
let pendingNoteChange = false;

function revealFolder(key) {
  while (key !== rootFolder) {
    expandedFolders.add(key);
    key = folderParent(key);
  }
  expandedFolders.add(rootFolder);
}

function notesPage() {
  const current = notes[activeNote];
  const viewingFolder = activeNote === -1;
  const children = new Map([...folderNames].map(folder => [folder, []]));
  for (const key of folderNames) {
    if (key !== rootFolder) children.get(folderParent(key))?.push({key,id:folderId(key),directory:true});
  }
  notes.forEach(([title,folder,,,key],index) => children.get(folder)?.push({id:noteId(key),title,index}));
  const order = new Map(noteOrder.map((id,index) => [id,index]));
  const renderFolder = key => {
    const open = expandedFolders.has(key);
    const rows = (children.get(key) || []).sort((a,b) => (order.get(a.id) ?? Infinity) - (order.get(b.id) ?? Infinity));
    return `<li class="note-folder-item" ${key === rootFolder ? "" : "data-note-gap"}>
      <button type="button" class="note-node note-folder" data-folder-key="${esc(key)}" data-note-node="${esc(folderId(key))}" ${key === rootFolder ? "" : "data-note-movable"} aria-pressed="${viewingFolder && key === selectedFolder}" data-action="folder:select">
        ${icon("folder")}<span>${esc(folderName(key))}</span>
      </button>
      <button type="button" class="folder-caret" data-folder-toggle="${esc(key)}" data-action="folder:toggle" aria-expanded="${open}" aria-label="${open ? "折叠" : "展开"}${esc(folderName(key))}">${icon("right")}</button>
      ${open && rows.length ? `<ul>${rows.map(item => item.directory ? renderFolder(item.key) :
        `<li data-note-gap><button type="button" class="note-node" data-note-node="${esc(item.id)}" data-action="note:select:${item.index}" data-note-movable aria-pressed="${item.index === activeNote}">${icon("note")}<span>${esc(item.title)}</span></button></li>`).join("")}</ul>` : ""}</li>`;
  };
  const tree = `<section class="card">${section("便签目录","folder",square("folder:new","新建","plus"))}<ul class="notes-tree" aria-label="便签目录">${renderFolder(rootFolder)}</ul></section>`;
  const folder = noteFolderInfo.get(selectedFolder);
  const folderRows = children.get(selectedFolder) || [];
  const subfolderCount = folderRows.filter(item => item.directory).length;
  const detail = viewingFolder ? `<section class="card">${section("目录详情","folder")}
    <dl class="detail folder-details">
      <div><dt>目录名称</dt><dd>${esc(folder?.name ?? folderName(selectedFolder))}</dd></div>
      <div><dt>创建时间</dt><dd>${esc(folder?.createdAt ?? "—")}</dd></div>
      <div><dt>子目录数</dt><dd>${subfolderCount}</dd></div>
      <div><dt>便签数</dt><dd>${folderRows.length - subfolderCount}</dd></div>
    </dl></section>` :
    current ? `<section class="card">${section("便签详情","note",`<div class="actions">${square("note:edit","编辑便签","edit")}${square("note:delete","删除便签","trash")}</div>`)}<div class="detail"><div><h3>${esc(current[0])}</h3><p>${esc(folderLabel(current[1]))} · 更新于 ${esc(current[2])}</p></div><div class="note-body">${esc(current[3])}</div><div class="actions">${action("note:edit","编辑内容","edit")}</div></div></section>` :
    `<section class="card">${empty("note","暂无便签","新建便签，把手头的想法记下来。")}</section>`;
  return header("notes") + `<div class="notes-split">${tree}${detail}</div>`;
}

function appearance() {
  const presets = [["dark","深色","降低暗色桌面上的视觉亮度"],["light","浅色","适合明亮环境与浅色桌面"],["system","跟随系统","随 Windows 明暗模式变化"]];
  return header("appearance") + `<div class="stack">
    <section><header class="section-title theme-title"><h2>面板配色</h2><span>选择后立即预览</span></header><div class="theme-grid">${presets.map(([id,name,sub]) => `<button class="theme-choice" type="button" data-action="theme:${id}" aria-pressed="${theme === id}"><span class="theme-preview ${id}" aria-hidden="true"><span class="mini-nav"><i></i><i></i><i></i><i></i><i></i></span><span class="mini-main"><i><img src="assets/pet-idle.png" alt=""></i><i></i><i></i></span></span><span class="theme-copy"><h3>${name}</h3>${theme === id ? pill("使用中") : ""}</span><small>${sub}</small></button>`).join("")}</div></section>
    <div class="appearance-palette">${selectField("浅色配色","palette",palettes.map(item=>item[1]),palettes.find(item=>item[0]===lightPalette)[1])}</div>
    <section><header class="section-title theme-title"><h2>宠物外观</h2></header><div class="skin-grid">${skins.map(([id,label]) => `<button class="pet-choice" type="button" data-action="skin:${id}" aria-pressed="${activeSkin === id}"><img src="${petImage("idle",id)}" alt=""><span>${label}</span></button>`).join("")}</div></section>
  </div>`;
}

const settingRow = (title, detail, control) => `<div class="setting-row"><div><strong>${title}</strong><small>${detail}</small></div>${control}</div>`;
const toggle = (id,label) => `<button type="button" class="switch" role="switch" aria-label="${label}" aria-checked="${preferences[id]}" data-action="pref:${id}"></button>`;
const petChoices = () => `<div class="pet-options">${Object.keys(petStates).map(id => `<button type="button" class="pet-choice" data-action="pet:play:${id}" aria-pressed="${shownPet === id}"><img src="${petImage(id)}" alt=""><span>${petStates[id][0]}</span></button>`).join("")}</div>`;


function assistantField(label,name,value,options = {}) {
  const {type = "text",min,max,placeholder = "",disabled = false} = options;
  const limits = min === undefined ? "" : `min="${min}" max="${max}" required`;
  return `<label class="form-label">${label}<input name="${name}" class="field" type="${type}" value="${esc(value ?? "")}" placeholder="${esc(placeholder)}" ${limits}${disabled ? " disabled" : ""}></label>`;
}

function assistantCheck(label,name,checked,disabled) {
  return `<label class="assistant-check"><input type="checkbox" name="${name}" ${checked ? "checked" : ""}${disabled ? " disabled" : ""}>${label}</label>`;
}

function assistantSelect(label,name,options,selected,disabled) {
  return `<label class="form-label">${label}<select name="${name}" class="field"${disabled ? " disabled" : ""}>${options.map(([id,text]) =>
    `<option value="${id}" ${id === selected ? "selected" : ""}>${esc(text)}</option>`).join("")}</select></label>`;
}

function assistantCredential(slot,label,configured,editing) {
  return `<div class="assistant-key"><span data-key-state="${slot}">${configured ? "已配置" : "未配置"}</span>
    ${editing ? `<button class="btn" type="button" data-key-slot="${slot}" aria-label="${label} API 密钥">${configured ? "更换密钥" : "填写密钥"}</button>` : ""}</div>`;
}

function assistantCard(kind, editing = false) {
  const isVoice = kind === "voice";
  const title = isVoice ? "语音助手" : "电脑助手";
  const data = window.nonoLive?.assistantConfig(kind);
  if (!data) {
    const message = window.nonoLive?.assistantError() || (window.nonoLive ? "正在读取设置…" : "在 NoNo 应用中打开以编辑助手设置。");
    return `<section class="card">${section(title,"settings")}<p class="pad muted">${esc(message)}</p></section>`;
  }
  const field = (label,name,value,options) => assistantField(label,name,value,{...options,disabled:!editing});
  const check = (label,name,checked) => assistantCheck(label,name,checked,!editing);
  const select = (label,name,options,value) => assistantSelect(label,name,options,value,!editing);
  const voiceFields = () => `
    ${select("朗读音色","ttsVoice",data.voices.map(option => [option.id,option.label]),data.ttsVoice)}
    ${field("朗读速度（−10 至 10）","ttsRate",data.ttsRate,{type:"number",min:-10,max:10})}
    ${field("连续追问（秒）","followUpSeconds",data.followUpSeconds,{type:"number",min:5,max:120})}
    <details class="assistant-advanced"><summary>高级设置</summary><div>
      ${field("Python 路径","pythonPath",data.pythonPath,{placeholder:"留空自动查找"})}
      ${field("Ollama API 地址","ollamaUrl",data.ollamaUrl)}
      ${field("Ollama 对话模型","chatModel",data.chatModel)}
      ${field("字幕最短显示（秒）","captionSeconds",data.captionSeconds,{type:"number",min:3,max:60})}
      ${check("语音指令联动","commandRoutingEnabled",data.commandRoutingEnabled)}
      ${check("执行前显示识别到的指令","commandCaptionEnabled",data.commandCaptionEnabled)}
    </div></details>`;
  const computerFields = () => `
    ${select("权限模式","mode",[[0,"仅按需查看"],[1,"查看并建议操作"],[2,"经确认后执行"]],data.mode)}
    ${field("主模型 API 地址","primaryBaseUrl",data.primaryBaseUrl)}
    ${field("主模型名称","primaryModel",data.primaryModel)}
    ${assistantCredential("primary","主模型",data.primaryConfigured,editing)}
    <div><button class="btn" type="button" data-assistant-test>测试连接</button></div>
    <details class="assistant-advanced"><summary>高级设置</summary><div>
      ${check("主模型失败时启用回退模型","fallbackEnabled",data.fallbackEnabled)}
      ${field("回退模型 API 地址","fallbackBaseUrl",data.fallbackBaseUrl)}
      ${field("回退模型名称","fallbackModel",data.fallbackModel)}
      ${assistantCredential("fallback","回退模型",data.fallbackConfigured,editing)}
      ${check("低风险操作也需确认","confirmLowRiskActions",data.confirmLowRiskActions)}
      ${field("单次最多步骤","maxSteps",data.maxSteps,{type:"number",min:1,max:30})}
    </div></details>`;
  return `<section class="card" id="assistant-${kind}" tabindex="-1">${section(title,"settings")}
    <form class="assistant-form pad" data-assistant="${kind}" aria-label="${title}"${editing ? " data-editing" : ""}>
      <div class="assistant-status">${check("启用"+title,"enabled",data.enabled)}
        <span class="muted" data-assistant-status>${isVoice ? "语音状态：" : "当前状态："}${esc(data.status)}</span></div>
      <small class="muted">${isVoice ? "本地模式的音频在内存中处理。唤醒词：诺诺、nono。" : "屏幕查看使用所配置的模型服务。"}</small>
      ${isVoice ? voiceFields() : computerFields()}
      <div class="actions">
        ${editing ? `<button class="btn" type="button" data-assistant-cancel>取消</button>
          <button class="btn primary" type="submit">保存</button>` : `<button class="btn" type="button" data-assistant-edit>编辑</button>`}
      </div>
      <p class="assistant-feedback" role="status"></p>
    </form></section>`;
}

function settings(sub) {
  const groups = [
    ["general","常规与联动"],["pet","宠物动作"],["shortcuts","快捷键"],["assistants","助手"],
  ];
  const active = groups.some(([id]) => sub === id) ? sub : "general";
  const tabs = `<div class="tabs" role="group" aria-label="设置分类">${groups.map(([id,label]) => `<button type="button" data-action="go:settings/${id}" aria-pressed="${active === id}">${label}</button>`).join("")}</div>`;
  const general = `<div class="settings-grid">
   <section class="card">${section("常规","settings")}${settingRow("开机自启动","登录 Windows 后启动诺诺。",toggle("startup","开机自启动"))}</section>
   <section class="card">${section("Codex 联动","app")}${settingRow("自动跟随","根据 Codex 状态切换宠物动作。",toggle("follow","自动跟随"))}${settingRow("当前状态",petStates[codexState][0],action("codex:refresh","刷新状态","refresh","flat"))}</section>
   <section class="card">${section("区域翻译","scan")}${settingRow("翻译服务",esc(translation.provider)+" · "+esc(translation.language),action("translation","配置","settings"))}</section>
   <section class="card">${section("便签","note")}${settingRow("保存位置",esc(notePath),action("notes:path","更改","folder"))}</section>
  </div>`;
  const pets = `<section class="card">${section("动作预览","play")}<div class="pad">${petChoices()}</div></section>`;
  const shortcuts = [
    ["hot-panel","打开面板","Ctrl + Alt + Space"],["hot-quick","快速直达","Ctrl + Alt + O"],
    ["hot-translate","翻译框选区域","Ctrl + Alt + T"],["hot-icons","隐藏桌面图标","Ctrl + Alt + H"],
    ["hot-taskbar","隐藏任务栏","Ctrl + Alt + B"],["hot-desktop","回桌面","Ctrl + Alt + D"],
    ["hot-click","鼠标穿透","Ctrl + Alt + P"],["hot-recycle","清空回收站","Ctrl + Alt + E"],
    ["hot-stop","停止屏幕助手","Ctrl + Alt + Esc"],["hot-idle","待机状态","Ctrl + Alt + I"],
    ["hot-running","运行状态","Ctrl + Alt + R"],["hot-waiting","等待状态","Ctrl + Alt + W"],
    ["hot-review","检查状态","Ctrl + Alt + V"],["hot-failed","失败状态","Ctrl + Alt + F"],
  ];
  const keys = `<section class="card">${section("全局快捷键","key",action("keys:reset","恢复默认","refresh","flat"))}${shortcuts.map(([id,label,key]) => settingRow(label,"",`<div class="actions"><kbd>${esc(customKeys[id] || key)}</kbd>${toggle(id,label)}<button class="square" type="button" data-action="keys:edit:${id}" data-key-label="${label}" data-key-gesture="${key}" aria-label="编辑${label}快捷键">${icon("edit")}</button></div>`)).join("")}</section>`;
  const body = active === "assistants"
    ? `<div class="settings-grid assistant-grid">${assistantCard("voice")}${assistantCard("computer")}</div>`
    : {general,pet:pets,shortcuts:keys}[active];
  return header("settings") + `<div class="stack">${tabs}${body}</div>`;
}


notes.forEach((note,index) => {
  note[1] = "/" + note[1];
  note[4] = "preview-" + index;
});
const folderNames = new Set([rootFolder,...notes.map(note => note[1])]);
let noteFolderInfo = new Map([
  [rootFolder,{createdAt:"2025-05-12 09:29:00"}],
  ["/项目记录",{createdAt:"2025-05-12 09:30:00"}],
  ["/随手记",{createdAt:"2025-05-12 09:31:00"}],
]);
let nextPreviewNote = notes.length;
let noteOrder = [...folderNames].filter(key => key !== rootFolder).map(folderId).concat(notes.map(note => noteId(note[4])));
notes.forEach(note => revealFolder(note[1]));

function applyTheme() {
  const effective = theme === "system" ? (systemTheme.matches ? "dark" : "light") : theme;
  document.documentElement.dataset.theme = theme === "system" && window.nonoLive ? (window.nonoLive.systemDark ? "dark" : "light") : effective;
  document.documentElement.dataset.palette = document.documentElement.dataset.theme === "light" ? lightPalette : "";
}
systemTheme.addEventListener("change", () => {
  if (theme === "system") {
    applyTheme();
    render();
  }
});

const renderPages = {
  overview,
  links:() => entryPage("links"),
  apps:() => entryPage("apps"),
  toolbox,
  clipboard,
  notes:notesPage,
  appearance,
  settings,
};

function render(keepFocus = false, resetScroll = false) {
  const {page,sub} = route();
  if (page !== "notes") endNoteDrag();
  clearNoteMenu();
  const oldControl = keepFocus ? document.activeElement?.dataset?.action : null;
  const oldNode = keepFocus ? document.activeElement?.dataset?.noteNode : null;
  const oldToggle = keepFocus ? document.activeElement?.dataset?.folderToggle : null;
  const previousScroll = resetScroll ? 0 : main.scrollTop;
  renderFrame(page);
  main.innerHTML = renderPages[page](sub);
  main.scrollTop = previousScroll;
  if (oldControl && !dialog.open) {
    const replacement = [...document.querySelectorAll("[data-action]")].find(node =>
      node.dataset.action === oldControl && (!oldNode || node.dataset.noteNode === oldNode) &&
      (!oldToggle || node.dataset.folderToggle === oldToggle) && !node.disabled && !dialog.contains(node));
    (replacement || main).focus({preventScroll:true});
  }
}

function go(target) {
  if (location.hash === "#"+target) return;
  location.hash = target;
}

function showToast(text) {
  clearTimeout(toastTimer);
  toast.innerHTML = icon("check") + "<span>" + esc(text) + "</span>";
  toast.classList.add("visible");
  toastTimer = setTimeout(() => toast.classList.remove("visible"),2300);
}

function openDialog(title, description, body, confirm = "", handler = null, danger = false) {
  if (!dialog.open) restoreFocus = document.activeElement;
  dialogHandler = handler;
  dialog.setAttribute("aria-labelledby","dialog-title");
  if (description) dialog.setAttribute("aria-describedby","dialog-description");
  else dialog.removeAttribute("aria-describedby");
  dialog.innerHTML = `<form id="dialog-form">
      <header class="dialog-head"><div><h2 id="dialog-title">${title}</h2>${description ? `<p id="dialog-description">${description}</p>` : ""}</div>${square("dialog:close","关闭","close")}</header>
      <div class="dialog-body">${body}</div>
      ${confirm ? `<footer class="dialog-footer">${action("dialog:close","取消")}<button class="btn ${danger ? "negative" : "primary"}" type="submit">${confirm}</button></footer>` : ""}
    </form>`;
  if (!dialog.open) dialog.showModal();
  const focusTarget = dialog.querySelector("input:not([type=hidden]), textarea, .pet-choice") || dialog.querySelector(".dialog-footer button, .dialog-head button");
  focusTarget?.focus();
}

dialog.addEventListener("close", () => {
  const actionName = restoreFocus?.dataset?.action;
  const replacement = restoreFocus?.isConnected ? restoreFocus :
    [...document.querySelectorAll("[data-action]")].find(node => node.dataset.action === actionName && !dialog.contains(node));
  (replacement || main).focus({preventScroll:true});
  restoreFocus = null;
  dialogHandler = null;
});

function inputField(label, name, value, {placeholder="", type="text", required=true} = {}) {
  return `<label class="form-label">${label}<input class="field" name="${name}" type="${type}" value="${esc(value)}" placeholder="${placeholder}" ${required ? "required" : ""}></label>`;
}

function selectField(label,name,options,value) {
  return `<label class="form-label">${label}<select class="field" name="${name}" aria-label="${esc(label)}">${options.map(option => `<option value="${esc(option)}" ${option === value ? "selected" : ""}>${esc(option)}</option>`).join("")}</select></label>`;
}

function commandRows(term = "") {
  const matches = commands.filter(entry => entry.join(" ").toLowerCase().includes(term.trim().toLowerCase()));
  return matches.length ? matches.map(([label,glyph,target,description]) => `<button class="select-row" type="button" data-action="cmd:${target}">${box(glyph)}<span class="row-main"><b>${label}</b><small>${description}</small></span>${icon("right")}</button>`).join("")
    : `<p class="pad muted">没有匹配的功能，试试其他关键词。</p>`;
}

function commandDialog() {
  openDialog("查找功能","输入页面或工具名称。",`<label class="field-search">${icon("search")}<input id="command-input" placeholder="例如 剪贴板、取色" aria-label="搜索功能"></label><div id="command-results">${commandRows()}</div>`);
}

function entryDialog(id, idx = null) {
  const isLink = id === "links";
  const item = entries[id][idx] || ["","","",isLink ? "link" : "app"];
  const name = isLink ? "网址" : "应用";
  openDialog((idx === null ? "新建" : "编辑")+name,"为入口设置一个好记的关键词。",
    inputField("关键词","name",item[0],{placeholder:"例如 项目文档"}) + inputField(isLink ? "网址" : "目标","target",item[1],{placeholder:isLink ? "https://example.com/" : "输入程序、路径、网址或命令"}),
    "保存", (data, form) => {
      const label = data.get("name").trim();
      const target = data.get("target").trim();
      if (!label || !target) return invalid(form,!label ? "name" : "target","请填写此项。");
      if (isLink && !/^https?:\/\/[^/\s]+/i.test(target)) return invalid(form,"target","请输入以 http:// 或 https:// 开头的网址。");
      const updated = [label,target,"刚刚",item[3]];
      if (idx === null) entries[id].unshift(updated);
      else entries[id][idx] = updated;
      searchTerm = "";
      render();
      showToast("已保存"+name+"入口");
    });
}

function invalid(form, name, message) {
  const field = form.elements.namedItem(name);
  field.setCustomValidity(message);
  field.reportValidity();
  field.addEventListener("input",() => field.setCustomValidity(""),{once:true});
  return false;
}

function noteFolderField(folder, locked) {
  if (locked) return `<input type="hidden" name="folder" value="${esc(folder)}">`;
  return `<label class="form-label">保存目录<select class="field" name="folder" aria-label="保存目录">${[...folderNames].map(key =>
    `<option value="${esc(key)}" ${key === folder ? "selected" : ""}>${esc(folderLabel(key))}</option>`).join("")}</select></label>`;
}

function noteDialog(index = null, folder = null) {
  const note = notes[index] || ["",folder || selectedFolder,"",""];
  const location = folder === null ? "" : noteCreateLocation(folder);
  openDialog(index === null ? "新建便签" : "编辑便签",location,inputField("标题","name",note[0],{placeholder:"给便签起个标题"}) +
    noteFolderField(note[1],folder !== null) + `<label class="form-label">内容<textarea class="field" name="body" placeholder="把想法记在这里">${esc(note[3])}</textarea></label>`,
    "保存", async (data, form) => {
      const name = data.get("name").trim();
      if (!name) return invalid(form,"name","请输入标题。");
      await changeNotes("save",{key:note[4] || "",name,folder:data.get("folder"),body:data.get("body")},"已保存便签");
      if (route().page !== "notes") go("notes");
    });
}

function noteFolderDialog(parent) {
  return openDialog("新建目录",noteCreateLocation(parent),inputField("目录名","name",""),"创建",async (data,form) => {
    const name = data.get("name").trim();
    if (!name) return invalid(form,"name","请输入目录名。");
    await changeNotes("folder",{name,folder:parent},"已创建目录");
  });
}

function noteCreateLocation(parent) {
  return `将在「${esc(folderLabel(parent))}」中创建`;
}

function noteCreateDialog(parent) {
  openDialog("新建",noteCreateLocation(parent),`<div class="actions">
    <button type="button" class="btn" data-note-create="folder">${icon("folder")}创建目录</button>
    <button type="button" class="btn" data-note-create="note">${icon("note")}创建便签</button>
  </div>`);
  const folderButton = dialog.querySelector('[data-note-create="folder"]');
  folderButton.addEventListener("click",() => noteFolderDialog(parent));
  dialog.querySelector('[data-note-create="note"]').addEventListener("click",() => noteDialog(null,parent));
  folderButton.focus();
}

function clearNoteMenu(restore = false) {
  const menu = document.querySelector(".note-menu");
  if (!menu) return;
  const {anchor} = menu;
  menu.remove();
  if (restore) {
    anchor.focus({preventScroll:true});
    // Keep the same node focused if a menu action opens a dialog.
    if (dialog.open) restoreFocus = anchor;
  }
}

function noteContextMenu(node, x, y) {
  clearNoteMenu();
  const id = node.dataset.noteNode;
  const directory = id.startsWith("d");
  const key = id.slice(1);
  const title = directory ? folderName(key) : notes.find(note => note[4] === key)?.[0];
  if (!title) return;
  if (directory) selectedFolder = key;
  const entries = [
    ...(directory ? [
      ["创建便签",false,() => noteDialog(null,key)],
      ["创建目录",false,() => noteFolderDialog(key)]
    ] : []),
    [directory ? "删除目录" : "删除便签",key === rootFolder,() => {
      const description = "将删除「"+title+"」"+(directory ? "及其中所有便签。" : "。");
      openDialog(directory ? "删除目录" : "删除便签","",notice(esc(description),"alert","warn"),"删除",
        () => changeNotes(directory ? "delete-folder" : "delete",{key},directory ? "已删除目录" : "已删除便签"),true);
    }],
    ["重命名",key === rootFolder,() => openDialog("重命名","",inputField(directory ? "目录名" : "标题","name",title),"保存",
      async (data,form) => {
        const name = data.get("name").trim();
        if (!name) return invalid(form,"name","请输入名称。");
        await changeNotes(directory ? "rename-folder" : "rename",{key,name},"已重命名");
      })]
  ];
  const menu = document.createElement("div");
  menu.className = "note-menu";
  menu.setAttribute("role","menu");
  menu.setAttribute("aria-label",title);
  menu.anchor = node;
  for (const [label,disabled,run] of entries) {
    const button = document.createElement("button");
    button.type = "button";
    button.setAttribute("role","menuitem");
    button.textContent = label;
    button.disabled = disabled;
    button.onclick = () => { clearNoteMenu(true); run(); };
    menu.append(button);
  }
  menu.addEventListener("keydown",event => {
    if (event.key === "Escape" || event.key === "Tab") {
      event.preventDefault();
      clearNoteMenu(true);
    } else if (["ArrowDown","ArrowUp","Home","End"].includes(event.key)) {
      event.preventDefault();
      const buttons = [...menu.querySelectorAll("button:enabled")];
      const index = buttons.indexOf(document.activeElement);
      const next = event.key === "Home" ? 0 : event.key === "End" ? buttons.length-1 :
        (index + (event.key === "ArrowDown" ? 1 : -1) + buttons.length) % buttons.length;
      buttons[next]?.focus();
    }
  });
  document.body.append(menu);
  const bounds = menu.getBoundingClientRect();
  menu.style.left = Math.max(4,Math.min(x,innerWidth-bounds.width-4))+"px";
  menu.style.top = Math.max(4,Math.min(y,innerHeight-bounds.height-4))+"px";
  menu.querySelector("button:enabled")?.focus({preventScroll:true});
}

document.addEventListener("contextmenu",event => {
  const node = event.target.closest("[data-note-node]");
  if (!node) return;
  event.preventDefault();
  noteContextMenu(node,event.clientX,event.clientY);
});
document.addEventListener("keydown",event => {
  const node = event.target.closest("[data-note-node]");
  if (!node || (event.key !== "ContextMenu" && !(event.shiftKey && event.key === "F10"))) return;
  event.preventDefault();
  const bounds = node.getBoundingClientRect();
  noteContextMenu(node,bounds.left,bounds.bottom);
});
document.addEventListener("pointerdown",event => {
  if (!event.target.closest(".note-menu")) clearNoteMenu();
});
main.addEventListener("scroll",() => clearNoteMenu());

function noteDropTarget(x, y, source) {
  const element = document.elementFromPoint(x,y);
  if (!element?.closest(".notes-tree")) return;
  let node = element.closest("[data-note-node]") || element.closest("[data-folder-toggle]")?.previousElementSibling;
  const gap = !node && element.closest("[data-note-gap]");
  if (gap) {
    node = gap.firstElementChild;
    const top = node.getBoundingClientRect().top;
    // Only the gap above the row sorts siblings. Nested lists are not drop gaps.
    if (y < top - 6 || y >= top) return;
  }
  if (!node) return;
  const target = node.dataset.noteNode;
  if (source === target) return;
  const isFolder = target.startsWith("d");
  const key = target.slice(1);
  const bounds = node.getBoundingClientRect();
  let position = "inside";
  if (gap) position = "before";
  else if (!isFolder) position = y < bounds.top + bounds.height / 2 ? "before" : "after";
  const destination = position === "inside" ? key : isFolder ? folderParent(key) : notes.find(note => note[4] === key)?.[1];
  if (!destination || (source.startsWith("d") && inFolder(destination,source.slice(1)))) return;
  return {node,target,position};
}

function highlightNoteDrop(drop) {
  if (noteDrop?.node === drop?.node && noteDrop?.position === drop?.position) return;
  noteDrop?.node.removeAttribute("data-note-drop");
  noteDrop = drop;
  if (drop) drop.node.dataset.noteDrop = drop.position;
}

function updateNoteDrag() {
  const drag = noteDrag;
  if (!drag?.active) return;
  // Scrolling keeps targets reachable even when they start outside the panel viewport.
  const bounds = main.getBoundingClientRect();
  if (drag.x >= bounds.left && drag.x < bounds.right &&
      drag.y >= bounds.top && drag.y < bounds.bottom) {
    const edge = 32;
    if (drag.y < bounds.top + edge) main.scrollTop -= 8;
    else if (drag.y >= bounds.bottom - edge) main.scrollTop += 8;
  }
  highlightNoteDrop(noteDropTarget(drag.x,drag.y,drag.source));
  drag.frame = requestAnimationFrame(updateNoteDrag);
}

function endNoteDrag() {
  const drag = noteDrag;
  noteDrag = null;
  if (!drag?.active) return;
  cancelAnimationFrame(drag.frame);
  delete main.dataset.noteDragging;
  drag.node.removeAttribute("data-note-source");
  highlightNoteDrop(null);
  if (main.hasPointerCapture(drag.pointerId)) main.releasePointerCapture(drag.pointerId);
}

document.addEventListener("pointerdown",() => { suppressNoteClick = false; },true);
main.addEventListener("pointerdown",event => {
  const node = event.target.closest("[data-note-movable]");
  if (!node || event.button !== 0 || !event.isPrimary || pendingNoteChange || noteDrag) return;
  noteDrag = {
    node, source:node.dataset.noteNode, pointerId:event.pointerId,
    fromX:event.clientX, fromY:event.clientY, x:event.clientX, y:event.clientY, active:false
  };
});
document.addEventListener("pointermove",event => {
  const drag = noteDrag;
  if (!drag || event.pointerId !== drag.pointerId) return;
  drag.x = event.clientX;
  drag.y = event.clientY;
  if (drag.active) return;
  if (Math.hypot(drag.x-drag.fromX,drag.y-drag.fromY) < 5) return;
  drag.active = true;
  suppressNoteClick = true;
  main.setPointerCapture(drag.pointerId);
  main.dataset.noteDragging = "";
  drag.node.dataset.noteSource = "";
  clearNoteMenu();
  updateNoteDrag();
});
document.addEventListener("pointerup",event => {
  const drag = noteDrag;
  if (!drag || event.pointerId !== drag.pointerId) return;
  const drop = drag.active ? noteDropTarget(event.clientX,event.clientY,drag.source) : null;
  endNoteDrag();
  if (drop) {
    changeNotes("move",{source:drag.source,target:drop.target,position:drop.position},"已移动")
      .catch(error => showToast(error.message));
  }
});
function cancelNotePointer(event) {
  if (noteDrag?.pointerId === event.pointerId) endNoteDrag();
}
document.addEventListener("pointercancel",cancelNotePointer);
main.addEventListener("lostpointercapture",cancelNotePointer);
window.addEventListener("blur",endNoteDrag);
document.addEventListener("keydown",event => {
  if (event.key === "Escape" && noteDrag) endNoteDrag();
});
main.addEventListener("click",event => {
  if (suppressNoteClick && event.detail !== 0) {
    suppressNoteClick = false;
    event.preventDefault();
    event.stopImmediatePropagation();
  }
},true);

async function changeNotes(action, payload, message) {
  if (pendingNoteChange) return false;
  pendingNoteChange = true;
  let changed;
  try {
    changed = await (window.nonoLive ? window.nonoLive.changeNotes(action,payload) : previewChangeNotes(action,payload));
  } finally {
    pendingNoteChange = false;
  }
  if (changed?.folder) {
    selectedFolder = changed.folder;
    revealFolder(changed.folder);
  } else if (!folderNames.has(selectedFolder)) selectedFolder = rootFolder;
  for (const folder of expandedFolders) if (!folderNames.has(folder)) expandedFolders.delete(folder);
  render();
  showToast(message);
}

function previewChangeNotes(action, data) {
  const key = data.key;
  const index = notes.findIndex(note => note[4] === key);
  let folder = data.folder;
  const uniqueFolder = (parent,name,original) => {
    const base = (parent === rootFolder ? "" : parent)+"/"+name.replace(/[\\/]/g,"_");
    let candidate = base;
    for (let n=2; candidate !== original && folderNames.has(candidate); n++) candidate = base+"-"+n;
    return candidate;
  };
  const replaceFolder = (source,target) => {
    if (source === target) return;
    const shifted = key => inFolder(key,source) ? target+key.slice(source.length) : key;
    const keys = [...folderNames].map(shifted);
    folderNames.clear();
    keys.forEach(key => folderNames.add(key));
    noteFolderInfo = new Map([...noteFolderInfo].map(([key,info]) => [shifted(key),info]));
    notes.forEach(note => { note[1] = shifted(note[1]); });
    noteOrder = noteOrder.map(id => id.startsWith("d") ? folderId(shifted(id.slice(1))) : id);
  };
  if (action === "folder") {
    folder = uniqueFolder(folder,data.name);
    folderNames.add(folder);
    const createdAt = new Intl.DateTimeFormat("sv-SE",{dateStyle:"short",timeStyle:"medium"}).format(new Date());
    noteFolderInfo.set(folder,{createdAt});
    noteOrder.push(folderId(folder));
  } else if (action === "delete-folder") {
    for (const dir of folderNames) {
      if (!inFolder(dir,key)) continue;
      folderNames.delete(dir);
      noteFolderInfo.delete(dir);
    }
    for (let i=notes.length-1;i>=0;i--) {
      if (!inFolder(notes[i][1],key)) continue;
      noteOrder = noteOrder.filter(id => id !== noteId(notes[i][4]));
      notes.splice(i,1);
    }
    noteOrder = noteOrder.filter(id => !id.startsWith("d") || folderNames.has(id.slice(1)));
  } else if (action === "rename-folder") {
    folder = uniqueFolder(folderParent(key),data.name,key);
    replaceFolder(key,folder);
  } else if (action === "save") {
    const id = key || "preview-"+(++nextPreviewNote);
    const updated = [data.name,folder,"刚刚",data.body,id];
    if (index < 0) {
      noteOrder.push(noteId(id));
      notes.unshift(updated);
      activeNote = 0;
    } else {
      notes[index] = updated;
      activeNote = index;
    }
  } else if (action === "delete") {
    notes.splice(index,1);
    noteOrder = noteOrder.filter(id => id !== noteId(key));
  } else if (action === "rename") {
    notes[index][0] = data.name;
    activeNote = index;
    folder = notes[index][1];
  } else if (action === "move") {
    const {source,target,position} = data;
    const sourceKey = source.slice(1), targetKey = target.slice(1);
    folder = position === "inside" ? targetKey : target.startsWith("d") ? folderParent(targetKey) :
      notes.find(note => note[4] === targetKey)[1];
    let moved = source;
    if (source.startsWith("d")) {
      const newKey = uniqueFolder(folder,folderName(sourceKey),sourceKey);
      replaceFolder(sourceKey,newKey);
      moved = folderId(newKey);
    } else notes.find(note => note[4] === sourceKey)[1] = folder;
    noteOrder = noteOrder.filter(id => id !== moved);
    const anchor = noteOrder.indexOf(target);
    noteOrder.splice(position === "inside" ? noteOrder.length : anchor + (position === "after" ? 1 : 0),0,moved);
  }
  activeNote = Math.min(activeNote,Math.max(0,notes.length-1));
  return {folder};
}

function deleteDialog(name, label, callback) {
  openDialog("删除"+label,"",notice(`将删除「${esc(name)}」。`,"alert","warn"),"删除",() => {
    callback();
    render();
    showToast("已删除"+label);
  },true);
}

function translationDialog() {
  openDialog("区域翻译设置","OCR 在本机运行。远程翻译会发送经过本地过滤的识别文本。",
    selectField("目标语言","language",["简体中文","英语","日语","韩语"],translation.language) +
    selectField("翻译服务","provider",["本机服务","远程服务"],translation.provider) +
    inputField("API 地址","endpoint",translation.endpoint) +
    inputField("模型","model",translation.model) +
    inputField("API 密钥","key","",{type:"password",required:false,placeholder:"本机服务可留空"}),
    "保存", (data, form) => {
      const {language,provider,endpoint,model,key} = Object.fromEntries(data);
      if (provider === "远程服务" && !/^https:\/\//i.test(endpoint)) return invalid(form,"endpoint","远程服务需使用 HTTPS。");
      if (provider === "远程服务" && !key.trim()) return invalid(form,"key","请填写远程服务的 API 密钥。");
      translation = {language,provider,endpoint,model};
      render();
      showToast("已更新原型中的翻译设置");
    });
}

async function copyText(text) {
  try {
    await navigator.clipboard.writeText(text);
    showToast("已复制到剪贴板");
  } catch {
    openDialog("复制内容","选中文本后按 Ctrl+C。",`<textarea class="field" readonly aria-label="待复制内容">${esc(text)}</textarea>`);
    dialog.querySelector("textarea").select();
  }
}

function playPet(id) {
  if (!Object.hasOwn(petStates,id)) return;
  clearTimeout(petTimer);
  shownPet = id;
  const inDialog = dialog.open && dialog.querySelector(".pet-options");
  if (inDialog) {
    dialog.querySelector(".pet-options").outerHTML = petChoices();
    dialog.querySelector(`[data-action="pet:play:${id}"]`).focus();
  }
  render(true);
  petTimer = setTimeout(() => {
    shownPet = codexState;
    if (dialog.open && dialog.querySelector(".pet-options")) {
      dialog.querySelectorAll(".pet-choice").forEach(choice => {
        choice.setAttribute("aria-pressed", String(choice.dataset.action === "pet:play:"+shownPet));
      });
    }
    render(true);
  }, id === "waving" || id === "jumping" ? 2400 : 4200);
}

function dispatch(name) {
  const [group,verb,value] = name.split(":");
  const {page} = route();
  if (group === "go") return go(verb);
  if (group === "cmd") {
    const target = name.slice(4);
    if (target.startsWith("go:")) dialog.close();
    return dispatch(target);
  }
  if (name === "dialog:close") return dialog.close();
  if (name === "commands") return commandDialog();
  if (group === "window") {
    if (verb === "max") document.body.classList.toggle("max-window");
    else showToast(verb === "min" ? "原型中的最小化按钮" : "原型中的关闭按钮");
    return;
  }
  if (name === "toggle-theme" || group === "theme") {
    theme = group === "theme" ? verb : document.documentElement.dataset.theme === "dark" ? "light" : "dark";
    applyTheme();
    return render(true);
  }
  if (group === "skin") {
    activeSkin = verb;
    return render(true);
  }
  if (name === "keys:reset") return openDialog("恢复默认快捷键","此操作会替换原型中的自定义快捷键。","", "恢复默认", () => {
    for (const id of Object.keys(customKeys)) delete customKeys[id];
    for (const id of Object.keys(defaultPreferences)) if (id.startsWith("hot-")) preferences[id] = defaultPreferences[id];
    render();
    showToast("已恢复默认快捷键");
  });
  if (name === "pet") return openDialog("宠物动作","选择动作预览。预览结束后恢复 Codex 状态。",petChoices());
  if (group === "pet") return playPet(value);
  if (group === "pref") {
    preferences[verb] = !preferences[verb];
    return render(true);
  }
  if (group === "entry") {
    const idx = Number(value);
    const item = entries[page]?.[idx];
    if (verb === "new") return entryDialog(page);
    if (verb === "edit") return entryDialog(page,idx);
    if (verb === "open") return showToast((page === "links" ? "打开网址演示：":"启动应用演示：")+item[0]);
    if (verb === "delete") return deleteDialog(item[0],"入口",() => entries[page].splice(idx,1));
  }
  if (group === "copy") {
    const item = clips[verb]?.[Number(value)];
    if (item && (verb !== "image" || ocr === "success")) return copyText(item[2]);
    return;
  }
  if (group === "clip") {
    activeClip = Number(verb);
    return render(true);
  }
  if (name === "ocr:retry") {
    clearTimeout(ocrTimer);
    ocr = "loading";
    render(true);
    ocrTimer = setTimeout(() => {
      ocr = "success";
      if (route().page === "clipboard") render(true);
      showToast("图片识别完成");
    },1250);
    return;
  }
  if (name === "preview:save") return showToast("保存图片操作演示");
  if (group === "note") {
    if (verb === "new") return noteDialog();
    if (verb === "edit" && notes[activeNote]) return noteDialog(activeNote);
    if (verb === "delete" && notes[activeNote]) {
      const note = notes[activeNote];
      return openDialog("删除便签","",notice("将删除「"+esc(note[0])+"」。","alert","warn"),"删除",
        () => changeNotes("delete",{key:note[4]},"已删除便签"),true);
    }
    activeNote = Number(value);
    if (notes[activeNote]) {
      selectedFolder = notes[activeNote][1];
      revealFolder(selectedFolder);
    }
    if (verb === "open") return go("notes");
    return render(true);
  }
  if (name === "folder:new") return noteCreateDialog(selectedFolder);
  if (name === "notes:path") return openDialog("便签保存位置","输入用于保存诺诺便签的文件夹路径。",inputField("目录","path",notePath),"保存",async (data,form) => {
    const path = data.get("path").trim();
    if (!path) return invalid(form,"path","请输入目录。");
    if (window.nonoLive) await changeNotes("path",{path},"已更新保存位置");
    else {
      notePath = path;
      render();
      showToast("已更新保存位置");
    }
  });
  if (name === "codex:refresh") return showToast("当前 Codex 状态："+petStates[codexState][0]);
  if (name === "translation") return translationDialog();
  if (name === "translation-run") return openDialog("翻译框选区域","选择屏幕区域后，诺诺会在原位置显示译文。",notice("目标语言："+esc(translation.language)+"　·　"+esc(translation.provider),"scan"),"预览译文",() => {
    showToast("选区翻译演示：构建已完成");
  });
  if (name === "color:copy") return copyText("#72E6DB");
  if (name === "color") return openDialog("屏幕取色","选中示例色块，预览取色后的显示方式。",`<div class="sample-color"><span class="sample-swatch"></span><b class="mono">#72E6DB</b></div>`,"使用此颜色",() => {
    sampled = true;
    if (route().page === "toolbox") render();
    else go("toolbox");
    showToast("已拾取 #72E6DB");
  });
  if (name === "port:end") return openDialog("结束进程","",notice("结束 node.exe（PID 12480）会中断它当前监听的端口。","alert","warn"),"结束进程",() => {
    portResult = {...portResult,match:false};
    render();
    showToast("演示进程已结束");
  },true);
}

document.addEventListener("click", event => {
  const control = event.target.closest("[data-action]");
  if (control?.dataset.action === "folder:select") {
    selectedFolder = control.dataset.folderKey;
    activeNote = -1;
    render(true);
    return;
  }
  if (control?.dataset.action === "folder:toggle") {
    const key = control.dataset.folderToggle;
    if (expandedFolders.has(key)) expandedFolders.delete(key);
    else expandedFolders.add(key);
    render(true);
    return;
  }
  if (!control || control.disabled) return;
  if (control.dataset.keyLabel) {
    if (window.nonoLive) return window.nonoLive.editKey(control);
    const id = control.dataset.action.split(":")[2];
    const label = control.dataset.keyLabel;
    const current = customKeys[id] || control.dataset.keyGesture;
    openDialog("编辑快捷键","可以按下组合键，也可以手动输入。",inputField(esc(label),"gesture",current),"保存",(data,form) => {
      const key = data.get("gesture").trim().replace(/\s*\+\s*/g," + ");
      if (!/^(?:(?:Ctrl|Alt|Shift|Win) \+ )+(?:\w+|[0-9])$/i.test(key)) return invalid(form,"gesture","请输入组合键，例如 Ctrl + Alt + N。");
      const normalize = gesture => gesture.toLowerCase().replace(/\s/g,"").split("+").sort().join("+");
      const duplicate = [...document.querySelectorAll("[data-key-gesture]")].some(other => {
        const otherId = other.dataset.action.split(":")[2];
        return otherId !== id && normalize(customKeys[otherId] || other.dataset.keyGesture) === normalize(key);
      });
      if (duplicate) return invalid(form,"gesture","此组合键已分配给其他功能。");
      customKeys[id] = key;
      render();
      showToast("已保存快捷键");
    });
    return;
  }
  dispatch(control.dataset.action);
});

document.addEventListener("input", event => {
  if (event.target.id === "entry-search") {
    searchTerm = event.target.value;
    const {content,count} = entryRows(route().page);
    document.querySelector("#entry-list").innerHTML = content;
    document.querySelector("#entry-count").textContent = count+" 个入口";
  }
  if (event.target.id === "command-input") document.querySelector("#command-results").innerHTML = commandRows(event.target.value);
});

document.addEventListener("change", event => {
  if (event.target.name === "palette") {
    lightPalette = palettes.find(item => item[1] === event.target.value)[0];
    theme = "light";
    applyTheme();
    if (window.nonoLive) window.nonoLive.saveTheme();
    if (route().page === "appearance") {
      render();
      main.querySelector('select[name="palette"]').focus();
    }
  }
});

document.addEventListener("submit", event => {
  if (event.target.id === "dialog-form") {
    event.preventDefault();
    if (dialogHandler) {
      const outcome = dialogHandler(new FormData(event.target),event.target);
      if (outcome?.then) {
        const form = event.target;
        const button = form.querySelector('[type="submit"]');
        if (button) button.disabled = true;
        outcome.then(result => { if (result !== false && dialog.contains(form)) dialog.close(); })
          .catch(error => showToast(error.message))
          .finally(() => { if (button) button.disabled = false; });
      } else if (outcome !== false) dialog.close();
    }
  }
  if (event.target.id === "port-form") {
    event.preventDefault();
    const key = document.querySelector("#port-input").value.trim();
    if (window.nonoLive) return window.nonoLive.queryPort(key);
    portResult = {key,match:["5173","node","node.exe","12480"].includes(key.toLowerCase())};
    render();
    document.querySelector("#port-input")?.focus();
  }
});

document.addEventListener("keydown", event => {
  if (event.target.name === "gesture" && (event.ctrlKey || event.altKey || event.shiftKey || event.metaKey)) {
    if (["Control","Alt","Shift","Meta","Tab","Escape","Backspace","Delete"].includes(event.key)) return;
    event.preventDefault();
    const key = event.code === "Space" ? "Space" : event.key.length === 1 ? event.key.toUpperCase() : event.key;
    const modifiers = [[event.ctrlKey,"Ctrl"],[event.altKey,"Alt"],[event.shiftKey,"Shift"],[event.metaKey,"Win"]];
    event.target.value = [...modifiers.filter(([active]) => active).map(([,label]) => label),key].join(" + ");
    event.target.setCustomValidity("");
    return;
  }
  if ((event.ctrlKey || event.metaKey) && event.key.toLowerCase() === "k") {
    event.preventDefault();
    if (!dialog.open) commandDialog();
  }
  if (event.target.id === "command-input" && (event.key === "ArrowDown" || event.key === "Enter")) {
    event.preventDefault();
    const first = document.querySelector("#command-results button");
    if (event.key === "Enter") first?.click();
    else first?.focus();
  }
});

window.addEventListener("hashchange", () => {
  searchTerm = "";
  activeClip = window.nonoLive?.takeClipIndex() ?? 0;
  render(false,true);
  main.focus({preventScroll:true});
});

applyTheme();
render();

