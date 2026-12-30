"use strict";

const webView = window.chrome.webview;
const pending = new Map();
let sequence = 0;
let nextClipIndex = 0;
let metricState = {};
let currentColor = "";
let animationUntil = 0;
let refreshingClips = false;
let metricsTimer;
let memoryRanking;
let memoryLoading = false;
let memoryError = "";
let endingMemoryProcess = false;
const sampleDispatch = dispatch;
const samplePlayPet = playPet;

const keyActions = {
  "hot-panel":"show-panel", "hot-quick":"quick-launch", "hot-translate":"screen-translation",
  "hot-text-translate":"quick-translation",
  "hot-icons":"toggle-desktop-icons", "hot-taskbar":"toggle-taskbar", "hot-recycle":"empty-recycle-bin",
  "hot-desktop":"show-desktop", "hot-click":"toggle-passthrough",
  "hot-idle":"idle", "hot-running":"running", "hot-waiting":"waiting", "hot-review":"review", "hot-failed":"failed",
};

function request(op, data = {}) {
  const id = ++sequence;
  return new Promise((resolve, reject) => {
    pending.set(id,{resolve,reject});
    webView.postMessage({id,op,...data});
  });
}

function report(error) {
  showToast(error.message);
}

webView.addEventListener("message",event => {
  const {id,result,error,evt,state,dark,maximized} = event.data;
  if (pending.has(id)) {
    const task = pending.get(id);
    pending.delete(id);
    if (error) task.reject(new Error(error));
    else task.resolve(result);
  }
  if (evt === "codex") updateCodex(state);
  if (evt === "clipboard") refreshClips();
  if (evt === "appearance") {
    window.nonoLive.systemDark = dark;
    if (theme === "system") { applyTheme(); render(true); }
  }
  if (evt === "window") document.body.classList.toggle("max-window",maximized);
  if (evt === "panel-visibility") {
    if (event.data.visible && metricsTimer === undefined) {
      metricsTimer = setInterval(refreshMetrics,2500);
      refreshMetrics();
      refreshMemoryRanking();
    } else if (!event.data.visible) {
      clearInterval(metricsTimer);
      metricsTimer = undefined;
    }
  }
});


function updateCodex(value) {
  if (!Object.hasOwn(petStates,value) || value === codexState) return;
  codexState = value;
  if (Date.now() >= animationUntil) shownPet = value;
  if (route().page === "overview" && !dialog.open) render(true);
}

function loadClips(value) {
  const kind = route().sub === "image" ? "image" : "text";
  const key = clips[kind][activeClip]?.[4];
  clips.text = value.text;
  clips.image = value.image;
  activeClip = key ? Math.max(0,clips[kind].findIndex(item => item[4] === key)) : Math.min(activeClip,Math.max(0,clips[kind].length-1));
}

async function refreshClips() {
  if (refreshingClips) return;
  refreshingClips = true;
  try {
    loadClips(await request("clips"));
    if (["overview","clipboard"].includes(route().page) && !dialog.open) render(true);
  } catch (error) { report(error); }
  finally { refreshingClips = false; }
}

function loadNotes(value) {
  const selected = value.selected ?? notes[activeNote]?.[4];
  notes.splice(0,notes.length,...value.records);
  folderNames.clear();
  value.folders.forEach(item => folderNames.add(item));
  noteFolderInfo = new Map(Object.entries(value.folderInfo));
  noteOrder = value.order;
  notePath = value.path;
  const index = notes.findIndex(note => note[4] === selected);
  activeNote = index < 0 ? Math.min(activeNote,Math.max(0,notes.length-1)) : index;
  if (notes[activeNote] && value.selected) revealFolder(notes[activeNote][1]);
}

function loadKeys(keys) {
  for (const value of keys) {
    const id = Object.keys(keyActions).find(item => keyActions[item] === value.action);
    if (!id) continue;
    preferences[id] = value.enabled;
    customKeys[id] = value.gesture.split("+").join(" + ");
    if (value.enabled && !value.registered) unregisteredKeys.add(id);
    else unregisteredKeys.delete(id);
  }
}

function saveTheme() {
  request("theme",{mode:theme,palette:lightPalette}).catch(report);
}

function nativeConfirm(title, text, confirm, run) {
  openDialog(title,"",notice(esc(text),"alert","warn"),confirm,run,true);
}

function nativeEntryDialog(page, idx) {
  const item = entries[page][idx] || ["",""];
  const isLink = page === "links";
  const label = isLink ? "网址" : "应用";
  openDialog((idx === null ? "新建" : "编辑")+label,"为入口设置一个好记的关键词。",
    inputField("关键词","name",item[0],{placeholder:"例如 项目文档"}) +
    inputField(isLink ? "网址" : "目标","target",item[1],{placeholder:isLink ? "https://example.com/" : "输入程序、路径、网址或命令"}),
    "保存",async data => {
      entries[page] = await request("entries",{page,action:"save",name:data.get("name"),target:data.get("target"),
        previousName:item[0],previousTarget:item[1]});
      searchTerm = "";
      render();
      showToast("已保存"+label+"入口");
    });
}

function nativeTranslationDialog() {
  openDialog("翻译服务设置","模型和 API 配置供快捷翻译与框选翻译共用。远程服务仅在提交翻译时收到原文。",
    selectField("目标语言","language",[...new Set(["简体中文","英语","日语","韩语",translation.language])],translation.language) +
    selectField("服务类型","provider",["本机服务","远程服务"],translation.provider) +
    inputField("API 地址","endpoint",translation.endpoint) + inputField("模型","model",translation.model) +
    inputField("API 密钥","key","",{type:"password",required:false,placeholder:"留空保留现有密钥"}),
    "保存",async data => {
      translation = await request("translation-config",Object.fromEntries(data));
      render();
      showToast("已保存翻译设置");
    });
}

function nativeEditKey(control) {
  const id = control.dataset.action.split(":")[2];
  openDialog("编辑快捷键","可以按下组合键，也可以手动输入。",
    inputField(esc(control.dataset.keyLabel),"gesture",customKeys[id] || control.dataset.keyGesture),"保存",async data => {
      loadKeys(await request("keys",{action:keyActions[id],gesture:data.get("gesture")}));
      render();
      showToast(unregisteredKeys.has(id) ? "快捷键未注册，请更换组合键" : "已保存快捷键");
    });
}

async function nativeCopy(value) {
  await request("copy",{text:value});
  showToast("已复制到剪贴板");
}

function portRows() {
  if (!portResult) return "";
  if (portResult.rows.length === 0) return '<div class="list-row"><span class="muted">未找到匹配进程。</span></div>';
  return portResult.rows.map(item => `<div class="list-row"><div class="row-main"><b>${esc(item.name)}</b><small>${item.pid ? "PID "+item.pid+" · " : ""}${esc(item.detail)}</small></div>${item.pid > 4 ? action("port:end:"+item.pid,"结束进程","close","negative") : ""}</div>`).join("");
}

async function queryPort(key) {
  try {
    const rows = await request("ports",{query:key});
    portResult = {key,rows};
    if (route().page === "toolbox") render(true);
  } catch(error) { report(error); }
}

function memoryRows() {
  if (memoryError)
    return `<div class="list-row"><span class="muted">${esc(memoryError)}</span></div>`;
  if (!memoryRanking)
    return '<div class="list-row"><span class="soft">正在读取进程…</span></div>';
  if (!memoryRanking.length)
    return '<div class="list-row"><span class="soft">没有可显示的进程。</span></div>';
  return `<ol class="memory-rank-list" aria-label="内存占用前 15 名" tabindex="0" role="list">${memoryRanking.map((item,index) => {
    const amount = item.bytes >= 1073741824 ?
      (item.bytes / 1073741824).toFixed(2) + " GB" : (item.bytes / 1048576).toFixed(1) + " MB";
    const name = esc(item.name);
    const button = item.canEnd ?
      `<button type="button" class="btn negative" data-action="memory:end:${item.pid}" aria-label="结束 ${name}（PID ${item.pid}）">结束进程</button>` :
      '<button type="button" class="btn negative" disabled title="受保护或无法验证进程">结束进程</button>';
    return `<li class="list-row"><span class="mono soft memory-rank-number">${index+1}</span>
      <div class="row-main"><b title="${name}">${name}</b><small>PID ${item.pid}</small></div>
      <span class="mono memory-rank-value">${amount}</span>${button}</li>`;
  }).join("")}</ol>`;
}

async function refreshMemoryRanking() {
  if (metricsTimer === undefined || route().page !== "toolbox" || memoryLoading || endingMemoryProcess) return;
  memoryLoading = true;
  try {
    memoryRanking = await request("memory-ranking");
    memoryError = "";
  } catch (error) {
    memoryRanking = undefined;
    memoryError = "读取进程失败，请刷新重试。";
    report(error);
  } finally {
    memoryLoading = false;
    const container = document.getElementById("memory-ranking");
    if (container) {
      const previous = container.querySelector(".memory-rank-list");
      const scrollTop = previous?.scrollTop ?? 0;
      const focused = container.contains(document.activeElement) ? document.activeElement : null;
      container.innerHTML = memoryRows();
      const list = container.querySelector(".memory-rank-list");
      if (list) list.scrollTop = scrollTop;
      if (focused && !dialog.open) {
        const replacement = [...container.querySelectorAll("[data-action]")]
          .find(button => button.dataset.action === focused.dataset.action);
        (replacement || list || main).focus({preventScroll:true});
      }
    }
  }
}

function metricRows() {
  const row = (glyph,title,value,subtitle) => [glyph,title,Number.isFinite(value) ? Math.round(value)+"%" : "—",esc(subtitle),value ?? 0];
  return [
    row("cpu","CPU",metricState.cpu,"当前处理器占用"),
    row("app","内存",metricState.mem,metricState.memory || "正在获取"),
    row("disk","磁盘 "+esc(metricState.drive || "C:"),metricState.disk,metricState.storage || "正在获取"),
  ];
}

function recentClipboard() {
  const list = Object.entries(clips).flatMap(([kind,items]) => items.map((item,index) => ({kind,item,index})))
    .sort((left,right) => right.item[7].localeCompare(left.item[7])).slice(0,2);
  if (!list.length) return '<div class="list-row"><small class="soft">本次开机暂无剪贴板记录</small></div>';
  return list.map(({kind,item,index}) => `<div class="list-row">${box(item[3],kind === "image" ? "blue" : "")}<div class="row-main"><b>${esc(item[0])}</b><small>${esc(item[1])}</small></div>${kind === "image" ? square("clip-open:"+index,"查看图片","right") : square("copy:text:"+index,"复制文本","copy")}</div>`).join("");
}

function takeClipIndex() {
  const value = nextClipIndex;
  nextClipIndex = 0;
  return value;
}

window.nonoLive = {
  async changeNotes(action,payload) {
    const value = await request("notes",{action,...payload});
    loadNotes(value);
    return value;
  },
  systemDark:false, saveTheme, queryPort, editKey:nativeEditKey, takeClipIndex, recentClipboard, metrics:metricRows, portRows, memoryRows,
  swatch:() => `<span class="sample-swatch" style="background:${currentColor}"></span><strong class="mono">${currentColor}</strong>`,
};

dispatch = function(name) {
  Promise.resolve(runNativeAction(name)).catch(report);
};

async function runNativeAction(name) {
  const [group,verb,value] = name.split(":");
  const {page,sub} = route();
  if (group === "window") return request("window",{action:verb});
  if (name === "toggle-theme" || group === "theme") {
    sampleDispatch(name);
    return saveTheme();
  }
  if (group === "skin") {
    await request("skin",{skin:verb});
    return sampleDispatch(name);
  }
  if (group === "pet" && verb === "play") {
    await request("pet",{state:value});
    animationUntil = Date.now() + 4250;
    return samplePlayPet(value);
  }
  if (group === "pref") {
    const enabled = !preferences[verb];
    if (verb === "follow" || verb === "startup") {
      await request(verb,{enabled});
      preferences[verb] = enabled;
    } else loadKeys(await request("keys",{action:keyActions[verb],enabled}));
    return render(true);
  }
  if (name === "keys:reset") return nativeConfirm("恢复默认快捷键","此操作会替换自定义快捷键。","恢复默认",async () => {
    loadKeys(await request("keys",{action:"reset"}));
    render();
    showToast("已恢复默认快捷键");
  });
  if (group === "entry") {
    const index = Number(value);
    if (verb === "new" || verb === "edit") return nativeEntryDialog(page,verb === "new" ? null : index);
    const item = entries[page]?.[index];
    if (!item) return;
    const data = {page,action:verb,previousName:item[0],previousTarget:item[1]};
    if (verb === "open") return request("entries",data);
    if (verb === "delete") return nativeConfirm("删除入口","将删除「"+item[0]+"」。","删除",async () => {
      entries[page] = await request("entries",data);
      render();
      showToast("已删除入口");
    });
  }
  if (group === "copy") {
    const item = clips[verb]?.[Number(value)];
    if (item && (verb === "text" || item[6] === "success")) await nativeCopy(item[2]);
    return;
  }
  if (group === "clip-open") {
    nextClipIndex = Number(verb);
    return go("clipboard/image");
  }
  if (name === "ocr:retry" || name === "preview:save") {
    const item = clips.image[activeClip];
    if (!item || sub !== "image") return;
    if (name === "preview:save") return request("save-image",{key:item[4]});
    item[6] = "loading";
    render(true);
    try { loadClips(await request("ocr",{key:item[4]})); }
    catch (error) { item[6] = "error"; throw error; }
    finally { if (route().page === "clipboard") render(true); }
    return;
  }
  if (name === "translation") return nativeTranslationDialog();
  if (name === "translation-run") return openDialog("翻译框选区域","选择屏幕区域后，诺诺会在原位置显示译文。",
    notice("目标语言："+esc(translation.language)+"　·　"+esc(translation.provider),"scan"),"开始框选",() => {
      setTimeout(() => request("translate").catch(report),150);
    });
  if (name === "codex:refresh") {
    updateCodex(await request("refresh"));
    return showToast("当前 Codex 状态："+petStates[codexState][0]);
  }
  if (name === "color:copy") return nativeCopy(currentColor);
  if (name === "color") {
    const value = await request("color");
    if (!value || !/^#[a-fA-F\d]{6}$/.test(value)) return;
    currentColor = value;
    sampled = true;
    if (page === "toolbox") render();
    else go("toolbox");
    return showToast("已拾取 "+value);
  }
  if (group === "memory" && page === "toolbox") {
    if (verb === "refresh") return refreshMemoryRanking();
    if (verb === "end" && !memoryLoading && !endingMemoryProcess) {
      const item = memoryRanking?.find(row => row.pid === Number(value) && row.canEnd);
      if (!item) return;
      nativeConfirm("结束进程",`结束 ${item.name}（PID ${item.pid}）会中断正在执行的工作，未保存的更改可能丢失。`,"结束进程",async () => {
        endingMemoryProcess = true;
        try {
          await request("end-memory-process",{pid:item.pid,instance:item.instance});
          showToast("进程已结束");
        } catch (error) {
          report(error);
        } finally {
          endingMemoryProcess = false;
          await refreshMemoryRanking();
        }
      });
      dialog.querySelector('.dialog-footer [data-action="dialog:close"]')?.focus();
      return;
    }
  }
  if (group === "port" && verb === "end") {
    const pid = Number(value);
    const item = portResult?.rows.find(row => row.pid === pid);
    if (!item) return;
    return nativeConfirm("结束进程",`结束 ${item.name}（PID ${pid}）会中断正在执行的工作。`,"结束进程",async () => {
      await request("end-process",{pid});
      await queryPort(portResult.key);
      showToast("进程已结束");
    });
  }
  return sampleDispatch(name);
}

document.addEventListener("pointerdown",event => {
  if (event.button !== 0) return;
  const left = event.clientX < 6, right = event.clientX >= innerWidth-6;
  const top = event.clientY < 6, bottom = event.clientY >= innerHeight-6;
  if (!document.body.classList.contains("max-window") && (left || right || top || bottom)) {
    const hit = top ? (left ? 13 : right ? 14 : 12) : bottom ? (left ? 16 : right ? 17 : 15) : left ? 10 : 11;
    request("window",{action:"resize",hit}).catch(report);
  } else if (event.target.closest(".titlebar") && !event.target.closest("button")) {
    request("window",{action:"drag"}).catch(report);
  }
});

document.addEventListener("dblclick",event => {
  if (event.target.closest(".titlebar") && !event.target.closest("button")) request("window",{action:"double"}).catch(report);
});

async function refreshMetrics() {
  if (metricsTimer === undefined || route().page !== "toolbox" || dialog.open) return;
  try {
    const metrics = await request("metrics");
    if (!metrics || metricsTimer === undefined) return;
    metricState = metrics;
    const cards = main.querySelectorAll(".metric");
    metricRows().forEach(([,title,value,subtitle,width],index) => {
      const card = cards[index];
      if (!card) return;
      card.querySelector("strong").textContent = value;
      card.querySelector(".meter i").style.width = width+"%";
      const temp = document.createElement("textarea");
      temp.innerHTML = subtitle;
      card.querySelector(".soft").textContent = temp.value;
      if (index === 2) card.querySelector(".metric-label").lastChild.textContent = title;
    });
  } catch(error) { report(error); }
}

async function notifyFirstFrame() {
  await Promise.all([
    document.fonts.ready,
    ...Array.from(document.images, image => image.decode().catch(() => {}))
  ]);
  requestAnimationFrame(() => requestAnimationFrame(() => request("panel-ready").catch(report)));
}

main.hidden = true;
request("init").then(state => {
  if (state.hotspotsPage) go("hotspots");
  preferences.follow = state.follow;
  preferences.startup = state.startup;
  activeSkin = state.skin;
  if (["dark","light","system"].includes(state.theme)) theme = state.theme;
  if (palettes.some(item => item[0] === state.palette)) lightPalette = state.palette;
  window.nonoLive.systemDark = state.systemDark;
  codexState = shownPet = Object.hasOwn(petStates,state.state) ? state.state : "idle";
  entries.links = state.links;
  entries.apps = state.apps;
  loadNotes(state.notes);
  loadClips(state.clips);
  loadKeys(state.keys);
  translation = state.translation;
  applyTheme();
  main.hidden = false;
  render();
  notifyFirstFrame();
}).catch(error => {
  entries.links = [];
  entries.apps = [];
  notes.splice(0);
  clips.text = [];
  clips.image = [];
  folderNames.clear();
  folderNames.add(rootFolder);
  noteFolderInfo.clear();
  noteOrder = [];
  main.hidden = false;
  render();
  notifyFirstFrame();
  report(error);
});

window.addEventListener("hashchange",refreshMetrics);
window.addEventListener("hashchange",refreshMemoryRanking);
