(() => {
  const launcher = document.querySelector(".launcher");
  const form = launcher.querySelector("form");
  const query = form.querySelector("#query");
  const launch = form.querySelector(".launch");
  const clear = form.querySelector(".clear");
  const context = form.querySelector(".context");
  const feedback = form.querySelector(".feedback");
  const matchHint = launcher.querySelector("#match-hint");
  const host = window.chrome.webview;
  const send = (action, details = {}) => host.postMessage({ action, ...details });
  let composing = false;

  function refresh() {
    const input = query.value.trim();
    clear.hidden = query.value === "";
    launch.disabled = !input;
    feedback.hidden = true;
    if (input) {
      send("preview", { query: input });
    } else {
      context.hidden = true;
      matchHint.textContent = "优先匹配已保存的关键词";
    }
  }

  function showResult(result) {
    form.querySelector(".target-icon").textContent = result.Icon;
    form.querySelector(".target-name").textContent = result.Name;
    const path = form.querySelector(".target-path");
    path.textContent = result.Destination;
    path.title = result.Destination;
    form.querySelector(".target-tag").textContent = result.Kind;
    matchHint.textContent = result.Saved ? "已匹配保存的关键词" : "将直接打开输入的目标";
    context.hidden = false;
  }

  host.addEventListener("message", ({ data }) => {
    if (data.evt === "focus") {
      document.documentElement.dataset.theme = data.theme;
      query.focus();
      query.select();
      refresh();
      return;
    }
    if (data.query !== query.value.trim()) return;
    if (data.evt === "preview") showResult(data.result);
    if (data.evt === "error") {
      feedback.hidden = false;
      feedback.textContent = data.text;
      query.focus();
    }
  });

  query.addEventListener("input", refresh);
  query.addEventListener("compositionstart", () => { composing = true; });
  query.addEventListener("compositionend", () => {
    composing = false;
    refresh();
  });
  clear.addEventListener("click", () => {
    query.value = "";
    refresh();
    query.focus();
  });
  form.addEventListener("submit", event => {
    event.preventDefault();
    if (!composing && query.value.trim()) send("launch", { query: query.value.trim() });
  });
  document.addEventListener("keydown", event => {
    if (event.isComposing || composing || event.keyCode === 229) return;
    if (event.key === "Escape") {
      event.preventDefault();
      send("close");
    }
  });
  launcher.querySelector(".close").addEventListener("click", () => send("close"));
  launcher.querySelector(".launcher-head").addEventListener("pointerdown", event => {
    if (event.button === 0 && !event.target.closest("button")) send("drag");
  });
  new ResizeObserver(() => send("size", { height: Math.ceil(launcher.getBoundingClientRect().height) })).observe(launcher);
  send("ready");
})();
