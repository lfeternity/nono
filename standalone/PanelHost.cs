using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using Microsoft.Win32.SafeHandles;

namespace NoNoStandalone
{
    internal sealed class PanelHost : Form
    {
        private const string Origin = "https://nono-panel.invalid";
        private static readonly string[] StateIds = PetAtlas.States.Select(state => state.Id).ToArray();
        private readonly WebView2 browser;
        private readonly JavaScriptSerializer json = new JavaScriptSerializer { MaxJsonLength = 16 * 1024 * 1024 };
        private readonly Action<string, bool> play;
        private readonly Func<CodexActivitySnapshot> status;
        private readonly Func<CodexActivitySnapshot> forceStatus;
        private readonly Func<bool> follow;
        private readonly Action<bool> setFollow;
        private readonly Func<PetAppearance> petAppearance;
        private readonly Action<string> setPetAppearance;
        private readonly Func<Task> translate;
        private readonly Action<Uri> openHotspot;
        private readonly IHotspotSettings hotspotSettings;
        private bool domesticGatewayPaused;
        private int hotspotGatewayRevision;
        private readonly HotspotService injectedHotspots;
        private HotspotService hotspots;
        private System.Threading.CancellationTokenSource hotspotSession;
        private readonly Dictionary<string, HotspotSnapshot> hotspotVisible = new Dictionary<string, HotspotSnapshot>();
        private bool showHotspotsOnStartup;
        private readonly bool preview;
        private readonly string browserData;
        private readonly Icon panelIcon;
        private readonly Timer stateTimer = new Timer { Interval = 750 };
        private readonly Dictionary<string, ClipboardHistoryItem> images = new Dictionary<string, ClipboardHistoryItem>();
        private Dictionary<string, string> notes = new Dictionary<string, string>();
        private Dictionary<string, string> folders = new Dictionary<string, string>();
        private List<SystemTarget> queryResults = new List<SystemTarget>();
        private MemoryRankRow[] memoryRanking = new MemoryRankRow[0];
        private PerformanceCounter cpu;
        private string lastStatus;
        private bool windowReady;
        private bool firstFrameReady;
        private PanelStartupAnimation startupAnimation;
        private PanelStartupHandoff startupHandoff;
        private Point launchLocation;
        private bool startupParked;
        public bool CanActivatePanel => firstFrameReady;
        private readonly TaskCompletionSource<bool> firstFrame =
            new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
        private const int DwmwaCloak = 13;
        private int startupCloakResult;
        private bool compositorOwnsCorners;
        private Size regionSize;
        private int regionDpi;
        private Rectangle lastNormalBounds;
        private bool restoringFromMinimize;

        public PanelHost(Action<string, bool> play, Func<CodexActivitySnapshot> status,
            Func<CodexActivitySnapshot> forceStatus, Func<bool> follow, Action<bool> setFollow,
            Func<PetAppearance> petAppearance, Action<string> setPetAppearance, Func<Task> translate,
            bool preview = false, string browserData = null, HotspotService hotspots = null,
            Action<Uri> openHotspot = null, IHotspotSettings hotspotSettings = null)
        {
            this.play = play;
            this.status = status;
            this.forceStatus = forceStatus;
            this.follow = follow;
            this.setFollow = setFollow;
            this.petAppearance = petAppearance;
            this.setPetAppearance = setPetAppearance;
            this.translate = translate;
            injectedHotspots = hotspots;
            this.hotspotSettings = hotspotSettings ?? new LocalHotspotSettings();
            this.openHotspot = openHotspot ?? (url => Process.Start(new ProcessStartInfo(url.AbsoluteUri) { UseShellExecute = true }));
            this.preview = preview;
            this.browserData = browserData ?? Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NoNo", "PanelWebView");
            Text = "诺诺面板";
            panelIcon = PetWindowIcon.Create();
            Icon = panelIcon;
            BackColor = Color.FromArgb(9, 14, 20);
            FormBorderStyle = FormBorderStyle.None;
            MinimumSize = new Size(760, 560);
            ClientSize = new Size(1280, 860);
            browser = new WebView2 { Dock = DockStyle.Fill, DefaultBackgroundColor = BackColor, AllowExternalDrop = false };
            Controls.Add(browser);
            stateTimer.Tick += delegate { PushCodex(); };
            if (!preview)
            {
                ClipboardSessionHistory.Changed += ClipboardChanged;
            }
        }

        internal void ShowHotspots()
        {
            showHotspotsOnStartup = true;
            if (windowReady) Post(new { evt = "navigate-hotspots" });
        }

        internal Task<string> HotspotsUiTestScript(string script) => browser.CoreWebView2.ExecuteScriptAsync(script);

        protected override CreateParams CreateParams
        {
            get
            {
                const int WS_CAPTION = 0x00C00000;
                const int WS_THICKFRAME = 0x00040000;
                const int WS_SYSMENU = 0x00080000;
                const int WS_MINIMIZEBOX = 0x00020000;

                // The compositor uses the frame styles for window transitions.
                // WndProc extends the client area over the native frame.
                CreateParams parameters = base.CreateParams;
                parameters.Style |= WS_CAPTION | WS_THICKFRAME | WS_SYSMENU | WS_MINIMIZEBOX;
                return parameters;
            }
        }

        protected override void WndProc(ref Message message)
        {
            const int WM_NCCALCSIZE = 0x0083;
            if (message.Msg == WM_NCCALCSIZE)
            {
                // Use the entire window rectangle for the WebView and its custom title bar.
                message.Result = IntPtr.Zero;
                return;
            }

            const int WM_WINDOWPOSCHANGING = 0x0046;
            const int WM_WINDOWPOSCHANGED = 0x0047;
            const int WM_SIZE = 0x0005;
            const int SIZE_MINIMIZED = 1;

            if (message.Msg == WM_WINDOWPOSCHANGING && firstFrameReady && !restoringFromMinimize
                && WindowState == FormWindowState.Normal)
                RememberNormalBounds();

            base.WndProc(ref message);

            if (!firstFrameReady || Disposing || IsDisposed) return;

            if (message.Msg == WM_SIZE)
            {
                if (message.WParam.ToInt64() == SIZE_MINIMIZED)
                {
                    restoringFromMinimize = true;
                }
                else if (restoringFromMinimize)
                {
                    // Let Explorer and WinForms finish the restore before reconciling bounds.
                    BeginInvoke((Action)RestoreNormalBounds);
                }
            }
            else if (message.Msg == WM_WINDOWPOSCHANGED && !restoringFromMinimize
                && WindowState == FormWindowState.Normal)
            {
                RememberNormalBounds();
            }
        }

        private void RestoreNormalBounds()
        {
            if (!restoringFromMinimize || IsDisposed || WindowState == FormWindowState.Minimized) return;
            restoringFromMinimize = false;
            if (WindowState != FormWindowState.Normal || lastNormalBounds.IsEmpty) return;
            if (!GetWindowRect(Handle, out PanelRect current) || current.Bounds == lastNormalBounds) return;
            const uint NoZOrderOrActivation = 0x0014;
            SetWindowPos(Handle, IntPtr.Zero, lastNormalBounds.X, lastNormalBounds.Y,
                lastNormalBounds.Width, lastNormalBounds.Height, NoZOrderOrActivation);
        }

        private void RememberNormalBounds()
        {
            if (!GetWindowRect(Handle, out PanelRect current)) return;
            Rectangle bounds = current.Bounds;
            if (bounds.Width >= MinimumSize.Width && bounds.Height >= MinimumSize.Height
                && Screen.AllScreens.Any(screen => screen.Bounds.IntersectsWith(bounds)))
                lastNormalBounds = bounds;
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                if (!preview) Marshal.ThrowExceptionForHR(startupCloakResult);
                Task startup = StartPanelAsync();
                Task<Task> completion = Task.WhenAny(startup, Task.Delay(TimeSpan.FromSeconds(20)));
                bool animate = !preview && PanelStartupAnimation.MotionEnabled;
                if (!preview && await Task.WhenAny(completion, Task.Delay(150)) != completion
                    && !completion.IsCompleted && !IsDisposed)
                    ShowStartupAnimation(animate);

                if (await completion != startup)
                    throw new TimeoutException("The panel did not render its first frame.");
                await startup;
                if (preview || IsDisposed) return;
                await RevealPanelAsync();
                if (IsDisposed) return;
                firstFrameReady = true;
                RememberNormalBounds();
                OnPanelVisibilityChanged();
                Activate();
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                StopStartupAnimation();
                ProgramLog.Write("Panel WebView2 startup", ex);
                MessageBox.Show("无法加载诺诺面板。请重试，或检查 Microsoft Edge WebView2 Runtime 是否可用。",
                    "诺诺面板", MessageBoxButtons.OK, MessageBoxIcon.Error);
                Close();
            }
        }

        private Point StartupCenter => startupParked
            ? new Point(launchLocation.X + ClientSize.Width / 2, launchLocation.Y + ClientSize.Height / 2)
            : PointToScreen(new Point(ClientSize.Width / 2, ClientSize.Height / 2));

        private void ShowStartupAnimation(bool animate)
        {
            try
            {
                startupAnimation = new PanelStartupAnimation(StartupCenter, DeviceDpi, animate);
                startupAnimation.Start();
            }
            catch (Exception ex)
            {
                StopStartupAnimation();
                ProgramLog.Write("Panel loading animation", ex);
            }
        }

        private void StopStartupAnimation()
        {
            startupAnimation?.Dispose();
            startupAnimation = null;
        }

        private async Task RevealPanelAsync()
        {
            // Keep the spinner at the target location while WebView2 presents its first frame off-screen.
            Rectangle destination = Bounds;
            int destinationDpi = DeviceDpi;
            launchLocation = destination.Location;
            startupParked = true;
            bool panelPresented = false;
            try
            {
                Rectangle desktop = SystemInformation.VirtualScreen;
                Location = new Point(desktop.Right + 32, destination.Top);
                Marshal.ThrowExceptionForHR(SetStartupCloak(false));

                var stream = new MemoryStream();
                try
                {
                    Task capture = browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, stream);
                    if (await Task.WhenAny(capture, Task.Delay(6000)) != capture)
                    {
                        MemoryStream pending = stream;
                        stream = null;
                        _ = capture.ContinueWith(task =>
                        {
                            if (task.IsFaulted) ProgramLog.Write("Panel startup capture", task.Exception);
                            pending.Dispose();
                        }, TaskScheduler.Default);
                        throw new TimeoutException("WebView2 did not capture the rendered startup page.");
                    }
                    await capture;
                    if (IsDisposed) return;

                    stream.Position = 0;
                    IntPtr frame = await Task.Run(() => PanelStartupHandoff.CreateFrame(stream, destination.Size, destinationDpi));
                    try
                    {
                        if (IsDisposed) return;
                        startupHandoff = new PanelStartupHandoff(frame, destination);
                        frame = IntPtr.Zero;
                    }
                    finally
                    {
                        NativeMethods.DeleteLayeredBitmapHandle(frame);
                    }
                }
                finally
                {
                    stream?.Dispose();
                }

                // The fully rendered image replaces the animation and covers the live window
                // until it has presented an on-screen frame at the correct size.
                startupHandoff.ShowFrame();
                StopStartupAnimation();
                Bounds = destination;
                startupParked = false;
                startupHandoff.PlaceAbove(Handle);
                Task presentation = browser.CoreWebView2.CapturePreviewAsync(CoreWebView2CapturePreviewImageFormat.Png, Stream.Null);
                if (await Task.WhenAny(presentation, Task.Delay(6000)) != presentation)
                {
                    _ = presentation.ContinueWith(task => ProgramLog.Write("Panel startup presentation", task.Exception),
                        TaskContinuationOptions.OnlyOnFaulted);
                    throw new TimeoutException("WebView2 did not present the on-screen panel.");
                }
                await presentation;
                panelPresented = true;
            }
            finally
            {
                if (!panelPresented && !IsDisposed)
                {
                    SetStartupCloak(true);
                    Bounds = destination;
                    startupParked = false;
                }
                startupHandoff?.Dispose();
                startupHandoff = null;
            }
        }

        private async Task StartPanelAsync()
        {
            await InitializeAsync();
            if (!preview && !IsDisposed)
                await firstFrame.Task;
        }

        protected override bool ShowWithoutActivation => !preview && !firstFrameReady;

        private int SetStartupCloak(bool cloak)
        {
            int value = cloak ? 1 : 0;
            return DwmSetWindowAttribute(Handle, DwmwaCloak, ref value, sizeof(int));
        }

        private async Task InitializeAsync()
        {
            var options = new CoreWebView2EnvironmentOptions { ScrollBarStyle = CoreWebView2ScrollbarStyle.FluentOverlay };
            CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, browserData, options);
            if (IsDisposed) return;
            await browser.EnsureCoreWebView2Async(environment);
            if (IsDisposed) return;
            CoreWebView2 core = browser.CoreWebView2;
            core.Settings.AreHostObjectsAllowed = false;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.AreDefaultContextMenusEnabled = false;
            core.Settings.AreBrowserAcceleratorKeysEnabled = false;
            core.Settings.IsZoomControlEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.Settings.IsWebMessageEnabled = !preview;
            core.NewWindowRequested += (sender, args) => args.Handled = true;
            core.DownloadStarting += (sender, args) => args.Cancel = true;
            core.PermissionRequested += (sender, args) => args.State = CoreWebView2PermissionState.Deny;
            core.NavigationStarting += delegate(object sender, CoreWebView2NavigationStartingEventArgs args)
            {
                args.Cancel = !IsPanelDocument(args.Uri);
            };
            core.FrameNavigationStarting += (sender, args) => args.Cancel = true;
            core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
            core.WebResourceRequested += ServePanelResource;
            if (!preview)
            {
                core.WebMessageReceived += ReceiveMessage;
                core.NavigationCompleted += (sender, args) =>
                {
                    if (!args.IsSuccess)
                        firstFrame.TrySetException(new InvalidOperationException("Panel navigation failed: " + args.WebErrorStatus));
                };
            }
            Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnSystemPreferenceChanged;
            core.Navigate(Origin + "/index.html" + (showHotspotsOnStartup ? "#hotspots" : ""));
        }

        private static bool IsPanelDocument(string value)
        {
            Uri uri;
            return Uri.TryCreate(value, UriKind.Absolute, out uri) && uri.GetLeftPart(UriPartial.Authority) == Origin
                && uri.AbsolutePath == "/index.html" && String.IsNullOrEmpty(uri.Query);
        }

        private void ServePanelResource(object sender, CoreWebView2WebResourceRequestedEventArgs e)
        {
            Uri uri;
            Stream stream = null;
            string mime = "text/plain";
            if (Uri.TryCreate(e.Request.Uri, UriKind.Absolute, out uri) && uri.GetLeftPart(UriPartial.Authority) == Origin
                && e.Request.Method == "GET")
            {
                string route = uri.AbsolutePath;
                if (route == "/index.html")
                {
                    mime = "text/html; charset=utf-8";
                    stream = ReadIndex();
                }
                else if (route.StartsWith("/assets/", StringComparison.Ordinal) && route.IndexOf('/', 8) == -1)
                {
                    string name = route.Substring(8);
                    stream = GetType().Assembly.GetManifestResourceStream("panel.assets." + name);
                    mime = name.EndsWith(".png", StringComparison.Ordinal) ? "image/png" :
                        name.EndsWith(".css", StringComparison.Ordinal) ? "text/css; charset=utf-8" : "text/javascript; charset=utf-8";
                }
                else if (route.StartsWith("/image/", StringComparison.Ordinal))
                {
                    ClipboardHistoryItem item;
                    if (images.TryGetValue(route.Substring(7), out item) && !String.IsNullOrEmpty(item.ImagePath))
                    {
                        try { stream = File.OpenRead(item.ImagePath); }
                        catch (IOException) { }
                        catch (UnauthorizedAccessException) { }
                        mime = "image/png";
                    }
                }
            }

            e.Response = browser.CoreWebView2.Environment.CreateWebResourceResponse(stream,
                stream == null ? 404 : 200, stream == null ? "Not Found" : "OK",
                "Content-Type: " + mime + "\r\nCache-Control: no-store\r\nX-Content-Type-Options: nosniff\r\n" +
                "Content-Security-Policy: default-src 'none'; script-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; base-uri 'none'; form-action 'none'; frame-ancestors 'none'");
        }

        private Stream ReadIndex()
        {
            Stream input = GetType().Assembly.GetManifestResourceStream("panel.index.html");
            if (preview) return input;
            using (StreamReader reader = new StreamReader(input, Encoding.UTF8))
            {
                // The desktop panel fills the native client area. The design preview keeps its window surround.
                const string desktopHead = @"  <style>
    body { padding: 0; }
    .titlebar { background: var(--main); }
    .statusbar { display: none; }
    .page-head {
      align-items: center;
      flex-wrap: wrap;
      gap: 8px 14px;
      margin-bottom: 16px;
    }
    .page-head .breadcrumb { display: none; }
    .page-head:has(> .head-tools:empty) { margin-bottom: 0; }
    .page-head .head-tools { margin-left: auto; }
    .page-head > div:first-child > h1 {
      position: absolute;
      width: 1px;
      height: 1px;
      margin: -1px;
      overflow: hidden;
      clip-path: inset(50%);
      white-space: nowrap;
    }
    .page-head > div:first-child > p { display: none; }
    body:not(.max-window) .window::after {
      content: '';
      position: absolute;
      inset: 1px;
      z-index: 3;
      pointer-events: none;
      border: 1px solid color-mix(in srgb, var(--line-strong) 76%, var(--main));
      border-radius: 9px;
    }
    .window {
      position: relative;
      grid-template-rows: 41px minmax(0, 1fr);
      max-width: none;
      height: 100dvh;
      min-height: 0;
      border: 0;
      border-radius: 0;
      box-shadow: none;
    }
  </style>
  <link rel=""stylesheet"" href=""assets/hotspots-panel.css"">
  <script src=""assets/panel-native.js"" defer></script>
  <script src=""assets/hotspots-panel.js"" defer></script>
</head>";
                string html = reader.ReadToEnd().Replace("</head>", desktopHead);
                return new MemoryStream(Encoding.UTF8.GetBytes(html));
            }
        }

        private async void ReceiveMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (IsDisposed || !IsPanelDocument(e.Source)) return;
            int requestId = 0;
            try
            {
                string incoming = e.WebMessageAsJson;
                if (incoming.Length > 2 * 1024 * 1024) return;
                Dictionary<string, object> args = json.Deserialize<Dictionary<string, object>>(incoming);
                requestId = Convert.ToInt32(args["id"]);
                string operation = Value(args, "op");
                object result = await DispatchAsync(operation, args);
                Post(new { id = requestId, result });
            }
            catch (Exception ex)
            {
                if (requestId > 0) Post(new { id = requestId, error = ex.Message });
            }
        }

        private async Task<object> DispatchAsync(string operation, Dictionary<string, object> request)
        {
            switch (operation)
            {
                case "init":
                    NotePanelSnapshot startupNotes = await Task.Run(() => ReadNotesSnapshot());
                    if (IsDisposed) return null;
                    ApplyNotesSnapshot(startupNotes);
                    windowReady = true;
                    return new
                    {
                        state = CodexState(status == null ? null : status()),
                        follow = follow != null && follow(),
                        startup = StartupManager.IsEnabled(),
                        skin = petAppearance == null ? "classic" : petAppearance().Id,
                        theme = PanelStorage.LoadPreference("web-panel-mode"),
                        palette = PanelStorage.LoadPreference("web-panel-palette"),
                        systemDark = IsSystemDark(),
                        links = ReadEntries(false),
                        apps = ReadEntries(true),
                        notes = startupNotes.Payload,
                        clips = ReadClipboard(),
                        keys = ReadHotkeys(),
                        translation = ReadTranslation(),
                        hotspotsPage = showHotspotsOnStartup
                    };
                case "panel-ready":
                    firstFrame.TrySetResult(true);
                    return null;
                case "window":
                    switch (Value(request, "action"))
                    {
                        case "min": WindowState = FormWindowState.Minimized; break;
                        case "max":
                        case "double":
                            MaximizedBounds = Screen.FromControl(this).WorkingArea;
                            WindowState = WindowState == FormWindowState.Maximized ? FormWindowState.Normal : FormWindowState.Maximized;
                            break;
                        case "drag":
                        case "resize":
                            int hit = Value(request, "action") == "drag" ? 2 : Convert.ToInt32(request["hit"]);
                            if (hit == 2 || (hit >= 10 && hit <= 17))
                            {
                                ReleaseCapture();
                                SendMessage(Handle, 0x00A1, new IntPtr(hit), IntPtr.Zero);
                            }
                            break;
                        case "close":
                            BeginInvoke((Action)Close);
                            break;
                    }
                    return null;
                case "theme":
                    string mode = Value(request, "mode");
                    string palette = Value(request, "palette");
                    if (!new[] { "dark", "light", "system" }.Contains(mode))
                        throw new InvalidOperationException("无效的主题。");
                    PanelStorage.SavePreference("web-panel-mode", mode);
                    PanelStorage.SavePreference("web-panel-palette", palette);
                    PanelThemeStore.Save(PanelThemeStore.Find(mode == "dark" ? "nono-dark" : palette == "light" ? "sea-mist" : palette));
                    return null;
                case "skin":
                    if (setPetAppearance != null) setPetAppearance(Value(request, "skin"));
                    return null;
                case "pet":
                    string animation = Value(request, "state");
                    if (play != null && StateIds.Contains(animation)) play(animation, animation != "idle");
                    return null;
                case "follow":
                    if (setFollow != null) setFollow(Convert.ToBoolean(request["enabled"]));
                    return null;
                case "startup":
                    StartupManager.SetEnabled(Convert.ToBoolean(request["enabled"]));
                    return null;
                case "refresh":
                    return CodexState(forceStatus == null ? null : await Task.Run(forceStatus));
                case "copy":
                    Clipboard.SetText(Value(request, "text"));
                    return null;
                case "clips": return ReadClipboard();
                case "ocr":
                    ClipboardHistoryItem clip = FindImage(Value(request, "key"));
                    await ClipboardSessionHistory.ReRecognizeAsync(clip);
                    return ReadClipboard();
                case "save-image":
                    SaveImage(FindImage(Value(request, "key")));
                    return null;
                case "entries":
                    return ChangeEntries(request);
                case "notes":
                    return ChangeNotes(request);
                case "keys":
                    return ChangeHotkeys(request);
                case "translation-config":
                    return ChangeTranslation(request);
                case "translate":
                    if (translate != null) await translate();
                    return null;
                case "hotspots":
                    return await ChangeHotspotsAsync(request);
                case "hotspot-config":
                    switch (Value(request, "action"))
                    {
                        case "read": return hotspotSettings.Read();
                        case "gateway-status":
                            if (!IsDomesticHotspotsVisible()) return null;
                            int revision = hotspotGatewayRevision;
                            HotspotSettingsState status = await hotspotSettings.ReadGatewayAsync();
                            if (revision == hotspotGatewayRevision && (status.running || status.external))
                                domesticGatewayPaused = false;
                            return status;
                        case "start-gateway":
                            if (!IsDomesticHotspotsVisible())
                                throw new InvalidOperationException("请在「国内热点」中启动网关。");
                            HotspotSettingsState gateway = await hotspotSettings.StartGatewayAsync();
                            HotspotConfigurationChanged(refreshDomestic: true, gatewayState: gateway);
                            return gateway;
                        case "stop-gateway":
                            if (!IsDomesticHotspotsVisible())
                                throw new InvalidOperationException("请在「国内热点」中关闭网关。");
                            HotspotSettingsState stopped = await hotspotSettings.StopGatewayAsync();
                            HotspotConfigurationChanged(gatewayState: stopped, pauseDomestic: !stopped.running);
                            return stopped;
                        case "edit":
                            if (!PanelIsVisible || browser.Source?.Fragment != "#settings/hotspots")
                                throw new InvalidOperationException("请在设置的「热点数据源」中编辑。");
                            string source = Value(request, "source");
                            if (!HotspotData.IsDomestic(source)) throw new InvalidOperationException("未知的热点数据源。");
                            bool applied = await hotspotSettings.EditAsync(source);
                            if (applied) HotspotConfigurationChanged();
                            return new { applied, state = hotspotSettings.Read() };
                        default: throw new InvalidOperationException("未知的热点配置操作。");
                    }
                case "metrics":
                    return PanelIsVisible ? ReadMetrics() : null;
                case "memory-ranking":
                    memoryRanking = await Task.Run(ReadMemoryRanking);
                    return memoryRanking;
                case "end-memory-process":
                    int memoryPid = Convert.ToInt32(request["pid"]);
                    string instance = Value(request, "instance");
                    MemoryRankRow target = memoryRanking.FirstOrDefault(row =>
                        row.pid == memoryPid && row.instance == instance && row.canEnd);
                    if (target == null) throw new InvalidOperationException("进程记录已变化，请刷新排行后重试。");
                    await Task.Run(() => EndRankedMemoryProcess(target));
                    return null;
                case "ports":
                    queryResults = await Task.Run(() => SystemTargetProvider.Query(Value(request, "query")));
                    return queryResults.Take(50)
                        .Select(item => new { name = item.Name, pid = item.ProcessId, detail = item.Detail }).ToArray();
                case "end-process":
                    EndProcess(Convert.ToInt32(request["pid"]));
                    return null;
                case "color":
                    return await PickColorAsync();
                default:
                    throw new InvalidOperationException("未知面板操作。");
            }
        }

        private static string Value(Dictionary<string, object> data, string key)
        {
            object value;
            return data.TryGetValue(key, out value) ? Convert.ToString(value) ?? "" : "";
        }

        private bool IsDomesticHotspotsVisible()
        {
            string fragment = browser.Source?.Fragment;
            return PanelIsVisible && (fragment == "#hotspots" || fragment == "#hotspots/domestic");
        }

        private void HotspotConfigurationChanged(bool refreshDomestic = false, HotspotSettingsState gatewayState = null,
            bool pauseDomestic = false)
        {
            ++hotspotGatewayRevision;
            domesticGatewayPaused = pauseDomestic;
            CloseHotspotsSession();
            if (injectedHotspots == null) HotspotService.ResetDefault();
            Post(new { evt = "hotspots-config-changed", refreshDomestic, gatewayState });
        }

        private async Task<object> ChangeHotspotsAsync(Dictionary<string, object> request)
        {
            string action = Value(request, "action");
            if (action == "leave") { CloseHotspotsSession(); return null; }
            if (!PanelIsVisible) return null;
            if (action == "enter")
            {
                CloseHotspotsSession();
                hotspotSession = new System.Threading.CancellationTokenSource();
                var session = hotspotSession;
                var loaded = await Task.Run(() =>
                {
                    HotspotService service = injectedHotspots ?? HotspotService.Default;
                    return new { service, data = HotspotData.Sources.Select(service.Read).ToArray() };
                });
                if (session != hotspotSession) return null;
                hotspots = loaded.service;
                foreach (var value in loaded.data) hotspotVisible[value.sourceId] = value;
                return loaded.data;
            }
            if (hotspotSession == null) return null;
            bool githubPage = browser.Source?.Fragment == "#hotspots/github";
            if (action == "open-github-weekly")
            {
                if (githubPage) openHotspot(new Uri(GitHubHotspots.WeeklyUrl));
                return null;
            }
            if (action == "open")
            {
                string source = Value(request, "source");
                bool github = GitHubHotspots.IsSource(source);
                if ((!github || githubPage) && hotspotVisible.TryGetValue(source, out HotspotSnapshot view))
                {
                    HotspotItem item = view.items.FirstOrDefault(value => value.itemId == Value(request, "itemId"));
                    Uri url = github ? GitHubHotspots.RepositoryUrl(item?.url) : HotspotData.WebUrl(item?.url);
                    if (url != null) openHotspot(url);
                }
                return null;
            }
            if (action != "refresh") throw new InvalidOperationException("未知热点操作。");
            string tab = Value(request, "tab");
            string[] sources;
            bool manual = tab != "all";
            switch (tab)
            {
                case "all": sources = HotspotData.LegacySources; break;
                case "domestic": sources = new[] { "baidu", "zhihu" }; break;
                case "world": sources = new[] { "bbc" }; break;
                case "tech": sources = new[] { "hn" }; break;
                case GitHubHotspots.Top:
                case GitHubHotspots.Weekly:
                    if (!githubPage) return null;
                    string mode = Value(request, "mode");
                    if (mode != "manual" && mode != "auto") throw new InvalidOperationException("未知 GitHub 刷新方式。");
                    manual = mode == "manual";
                    sources = new[] { tab };
                    break;
                default: throw new InvalidOperationException("未知热点标签。");
            }
            if (domesticGatewayPaused) sources = sources.Where(source => !HotspotData.IsDomestic(source)).ToArray();
            var page = hotspotSession;
            var token = page.Token;
            await Task.WhenAll(sources.Select(async source =>
            {
                try
                {
                    HotspotSnapshot value = await hotspots.RefreshAsync(source, manual, token);
                    if (page != hotspotSession || IsDisposed || !PanelIsVisible) return;
                    hotspotVisible[source] = value;
                    Post(new { evt = "hotspots-update", value, visit = Value(request, "visit") });
                }
                catch (OperationCanceledException) { }
            }));
            return null;
        }

        private void CloseHotspotsSession()
        {
            var page = hotspotSession;
            hotspotSession = null;
            hotspotVisible.Clear();
            if (page == null) return;
            page.Cancel();
            page.Dispose();
        }

        private void Post(object value)
        {
            if (!IsDisposed && browser.CoreWebView2 != null)
                browser.CoreWebView2.PostWebMessageAsJson(json.Serialize(value));
        }

        private static string CodexState(CodexActivitySnapshot snapshot)
        {
            return snapshot != null && StateIds.Contains(snapshot.StateId) ? snapshot.StateId : "idle";
        }

        private void PushCodex()
        {
            if (!windowReady || WindowState == FormWindowState.Minimized || status == null) return;
            string state = CodexState(status());
            if (state == lastStatus) return;
            lastStatus = state;
            Post(new { evt = "codex", state });
        }

        private void ClipboardChanged(object sender, EventArgs e)
        {
            if (!windowReady || IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                try { BeginInvoke((Action)(() => ClipboardChanged(sender, e))); }
                catch (InvalidOperationException) { }
                return;
            }
            Post(new { evt = "clipboard" });
        }

        private static string[][] ReadEntries(bool apps)
        {
            return QuickEntryStore.Load(apps ? PanelStorage.AppsFile : PanelStorage.LinksFile)
                .Select(entry => new[] { entry.Keyword, entry.Target, entry.UpdatedAt.ToString("MM-dd HH:mm"), apps ? "app" : "link" }).ToArray();
        }

        private object ChangeEntries(Dictionary<string, object> request)
        {
            bool apps = Value(request, "page") == "apps";
            string file = apps ? PanelStorage.AppsFile : PanelStorage.LinksFile;
            List<QuickEntry> entries = QuickEntryStore.Load(file);
            string action = Value(request, "action");
            int index = entries.FindIndex(entry => entry.Keyword == Value(request, "previousName") && entry.Target == Value(request, "previousTarget"));
            if (action == "open")
            {
                if (index < 0) throw new InvalidOperationException("入口已更新，请刷新后重试。");
                QuickTargetLauncher.Open(entries[index].Target);
                return null;
            }
            if (action == "delete")
            {
                if (index < 0) throw new InvalidOperationException("入口已不存在。");
                entries.RemoveAt(index);
            }
            else if (action == "save")
            {
                string keyword = Value(request, "name").Trim();
                string target = Value(request, "target").Trim();
                if (keyword.Length == 0 || target.Length == 0) throw new InvalidOperationException("请填写关键词和目标。");
                Uri url;
                if (!apps && (!Uri.TryCreate(target, UriKind.Absolute, out url) || (url.Scheme != "http" && url.Scheme != "https")))
                    throw new InvalidOperationException("请输入 HTTP 或 HTTPS 网址。");
                QuickEntry entry = index >= 0 ? entries[index] : new QuickEntry { CreatedAt = DateTime.Now };
                entry.Keyword = keyword;
                entry.Target = target;
                entry.UpdatedAt = DateTime.Now;
                if (index < 0) entries.Insert(0, entry);
            }
            else throw new InvalidOperationException("未知入口操作。");
            QuickEntryStore.Save(file, entries);
            return ReadEntries(apps);
        }

        private object ReadClipboard()
        {
            var text = ClipboardSessionHistory.GetTextItems().Select(item =>
            {
                string value = item.Text ?? "";
                string title = value.Replace("\r", " ").Replace("\n", " ").Trim();
                return new[] { title.Length > 80 ? title.Substring(0, 80) : title, "文本 · " + item.CreatedAt.ToString("HH:mm"),
                    value, "text", "", "", "", item.CreatedAt.Ticks.ToString() };
            }).ToArray();
            images.Clear();
            var picture = ClipboardSessionHistory.GetImageItems().Select((item, index) =>
            {
                string key = item.CreatedAt.Ticks.ToString() + "-" + index.ToString();
                images[key] = item;
                string state = String.IsNullOrWhiteSpace(item.OcrText) ? "error" : "success";
                return new[] { "剪贴板图片", "图片 · " + item.CreatedAt.ToString("HH:mm"), item.OcrText ?? "", "image",
                    key, "/image/" + key, state, item.CreatedAt.Ticks.ToString() };
            }).ToArray();
            return new { text, image = picture };
        }

        private ClipboardHistoryItem FindImage(string key)
        {
            ClipboardHistoryItem item;
            if (!images.TryGetValue(key, out item)) throw new InvalidOperationException("图片已不存在。");
            return item;
        }

        private void SaveImage(ClipboardHistoryItem item)
        {
            using (SaveFileDialog save = new SaveFileDialog { Filter = "PNG 图片|*.png", FileName = "剪贴板图片.png" })
            {
                if (save.ShowDialog(this) != DialogResult.OK) return;
                Bitmap image = ClipboardSessionHistory.EnsureImageLoaded(item);
                if (image == null) throw new InvalidOperationException("无法读取图片。");
                image.Save(save.FileName, ImageFormat.Png);
            }
        }

        private sealed class NotePanelSnapshot
        {
            public readonly Dictionary<string, string> Notes = new Dictionary<string, string>();
            public readonly Dictionary<string, string> Folders = new Dictionary<string, string>();
            public object Payload;
        }

        private void ApplyNotesSnapshot(NotePanelSnapshot snapshot)
        {
            notes = snapshot.Notes;
            folders = snapshot.Folders;
        }

        private object ReadNotes(string selected = null, string changedFolder = null)
        {
            NotePanelSnapshot snapshot = ReadNotesSnapshot(selected, changedFolder);
            ApplyNotesSnapshot(snapshot);
            return snapshot.Payload;
        }

        private static NotePanelSnapshot ReadNotesSnapshot(string selected = null, string changedFolder = null)
        {
            NotesStore.EnsureSeed();
            string root = NotesStore.NormalizeDirectoryPath(NotesStore.Root);
            NotesStore.ManagedIndex index = NotesStore.LoadManagedIndex(root);
            var snapshot = new NotePanelSnapshot();
            var rows = new List<Tuple<FileInfo, string>>();
            var folderInfo = new Dictionary<string, object>();
            ReadFolder(new DirectoryInfo(root), "/", index, snapshot, rows, folderInfo);
            string[][] records = rows.OrderByDescending(pair => pair.Item1.LastWriteTimeUtc).Select(pair =>
            {
                FileInfo note = pair.Item1;
                string key = NotesStore.TreeKey(root, note.FullName);
                snapshot.Notes[key] = note.FullName;
                string content;
                try { content = File.ReadAllText(note.FullName, Encoding.UTF8); }
                catch (IOException) { content = "暂时无法读取便签。"; }
                catch (UnauthorizedAccessException) { content = "暂时无法读取便签。"; }
                return new[] { Path.GetFileNameWithoutExtension(note.Name), pair.Item2, note.LastWriteTime.ToString("MM-dd HH:mm"), content, key };
            }).ToArray();
            snapshot.Payload = new
            {
                records, folders = snapshot.Folders.Keys.ToArray(), folderInfo, path = root, order = index.Order,
                selected = selected == null ? null : NotesStore.TreeKey(root, selected),
                folder = changedFolder == null ? null : NotesStore.TreeKey(root, changedFolder)
            };
            return snapshot;
        }

        private static void ReadFolder(DirectoryInfo folder, string key, NotesStore.ManagedIndex index,
            NotePanelSnapshot snapshot, List<Tuple<FileInfo, string>> rows, Dictionary<string, object> folderInfo)
        {
            string path = folder.FullName;
            snapshot.Folders[key] = path;
            folderInfo[key] = new
            {
                name = folder.Name,
                createdAt = folder.CreationTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
            };
            foreach (FileInfo file in index.Notes[path]) rows.Add(Tuple.Create(file, key));
            foreach (DirectoryInfo directory in index.Directories[path])
            {
                string child = (key == "/" ? "" : key) + "/" + directory.Name;
                ReadFolder(directory, child, index, snapshot, rows, folderInfo);
            }
        }

        private static string RequireNoteNode(Dictionary<string, string> nodes, string key)
        {
            string path;
            if (!nodes.TryGetValue(key, out path)) throw new InvalidOperationException("便签或目录已不存在。");
            return path;
        }

        private string NoteNodePath(string id)
        {
            if (id.StartsWith("d", StringComparison.Ordinal)) return RequireNoteNode(folders, id.Substring(1));
            if (id.StartsWith("n", StringComparison.Ordinal)) return RequireNoteNode(notes, id.Substring(1));
            throw new InvalidOperationException("无效的便签节点。");
        }

        private static string NoteName(Dictionary<string, object> request)
        {
            string name = Value(request, "name").Trim();
            if (name.Length == 0) throw new InvalidOperationException("请输入名称。");
            name = PanelStorage.SafeFileName(name).TrimEnd('.', ' ');
            if (name.Length == 0) throw new InvalidOperationException("请输入有效的名称。");
            return name;
        }

        private object ChangeNotes(Dictionary<string, object> request)
        {
            string action = Value(request, "action");
            string key = Value(request, "key");
            string path, directory;
            switch (action)
            {
                case "path":
                    NoteSettingsStore.SaveRoot(Value(request, "path"));
                    return ReadNotes();

                case "folder":
                    directory = RequireNoteNode(folders, Value(request, "folder"));
                    NotesStore.EnsureTreePath(directory);
                    string newFolder = NotesStore.UniqueDirectoryPath(directory, NoteName(request));
                    Directory.CreateDirectory(newFolder);
                    NotesStore.RegisterDirectory(newFolder);
                    return ReadNotes(changedFolder: newFolder);

                case "delete":
                    path = RequireNoteNode(notes, key);
                    if (File.Exists(path)) NotesStore.EnsureTreePath(path);
                    File.Delete(path);
                    NotesStore.RemoveNote(path);
                    return ReadNotes();

                case "delete-folder":
                    NotesStore.DeleteDirectory(RequireNoteNode(folders, key));
                    return ReadNotes();

                case "rename":
                    path = RequireNoteNode(notes, key);
                    directory = Path.GetDirectoryName(path);
                    return ReadNotes(NotesStore.Relocate(path, false, directory, NoteName(request)));

                case "rename-folder":
                    path = RequireNoteNode(folders, key);
                    if (key == "/") throw new InvalidOperationException("不能重命名便签根目录。");
                    return ReadNotes(changedFolder: NotesStore.Relocate(path, true, Path.GetDirectoryName(path), NoteName(request)));

                case "move":
                    string source = Value(request, "source");
                    string target = Value(request, "target");
                    string position = Value(request, "position");
                    path = NoteNodePath(source);
                    string targetPath = NoteNodePath(target);
                    bool isFolder = source.StartsWith("d", StringComparison.Ordinal);
                    bool inside = position == "inside";
                    if (inside && !target.StartsWith("d", StringComparison.Ordinal) ||
                        !inside && (target == "d/" || (position != "before" && position != "after")))
                        throw new InvalidOperationException("无效的移动位置。");
                    directory = inside ? targetPath : Path.GetDirectoryName(targetPath);
                    string moved = NotesStore.Relocate(path, isFolder, directory, null, inside ? null : targetPath, position == "after", inside);
                    return ReadNotes(isFolder ? null : moved, directory);

                case "save":
                    directory = RequireNoteNode(folders, Value(request, "folder"));
                    NotesStore.EnsureTreePath(directory);
                    string name = NoteName(request);
                    if (key == "")
                    {
                        path = NotesStore.UniqueNotePath(directory, name);
                        File.WriteAllText(path, Value(request, "body"), Encoding.UTF8);
                        NotesStore.RegisterNote(path);
                    }
                    else
                    {
                        path = NotesStore.Relocate(RequireNoteNode(notes, key), false, directory, name);
                        File.WriteAllText(path, Value(request, "body"), Encoding.UTF8);
                    }
                    return ReadNotes(path, directory);

                default:
                    throw new InvalidOperationException("未知便签操作。");
            }
        }

        private static object ReadHotkeys()
        {
            return HotkeySettingsStore.Load().Select(item => new
            {
                action = item.Action,
                enabled = item.Enabled,
                gesture = item.Gesture,
                registered = GlobalHotkeyManager.IsRegistered(item.Action)
            }).ToArray();
        }

        private static object ChangeHotkeys(Dictionary<string, object> request)
        {
            if (Value(request, "action") == "reset") HotkeySettingsStore.Reset();
            else
            {
                List<HotkeyDefinition> definitions = HotkeySettingsStore.Load();
                HotkeyDefinition item = definitions.FirstOrDefault(key => key.Action == Value(request, "action"));
                if (item == null) throw new InvalidOperationException("找不到快捷键。");
                if (request.ContainsKey("gesture")) item.Gesture = Value(request, "gesture");
                if (request.ContainsKey("enabled")) item.Enabled = Convert.ToBoolean(request["enabled"]);
                string error;
                if (!HotkeySettingsStore.Validate(definitions, out error)) throw new InvalidOperationException(error);
                HotkeySettingsStore.Save(definitions);
            }
            return ReadHotkeys();
        }

        private static object ReadTranslation()
        {
            ScreenTranslationSettings settings = ScreenTranslationSettingsStore.Load();
            Uri url;
            bool local = Uri.TryCreate(settings.ApiBaseUrl, UriKind.Absolute, out url) && url.IsLoopback;
            return new { language = settings.TargetLanguage, provider = local ? "本机服务" : "远程服务", endpoint = settings.ApiBaseUrl, model = settings.Model };
        }

        private static object ChangeTranslation(Dictionary<string, object> request)
        {
            ScreenTranslationSettings settings = ScreenTranslationSettingsStore.Load();
            ScreenTranslationSecrets secrets = ScreenTranslationSettingsStore.LoadSecrets();
            settings.TargetLanguage = Value(request, "language");
            settings.ApiBaseUrl = Value(request, "endpoint").Trim();
            settings.Model = Value(request, "model").Trim();
            string key = Value(request, "key").Trim();
            if (key.Length > 0) secrets.ApiKey = key;
            string error = ScreenTranslationSettingsStore.Validate(settings, secrets);
            if (!String.IsNullOrWhiteSpace(error)) throw new InvalidOperationException(error);
            ScreenTranslationSettingsStore.Save(settings, secrets);
            return ReadTranslation();
        }

        private sealed class MemoryRankRow
        {
            public string name { get; set; }
            public int pid { get; set; }
            public long bytes { get; set; }
            public string instance { get; set; }
            public bool canEnd { get; set; }
        }

        private const uint QueryLimitedInformation = 0x1000;
        private const uint TerminateAccess = 0x0001;
        private const uint SynchronizeAccess = 0x00100000;
        private static readonly HashSet<string> ProtectedMemoryProcesses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "system", "registry", "smss", "csrss", "wininit", "services", "lsass", "winlogon",
            "fontdrvhost", "dwm", "securityhealthservice", "msmpeng", "memory compression"
        };

        private static MemoryRankRow ReadMemoryProcess(Process process)
        {
            return new MemoryRankRow { name = process.ProcessName, pid = process.Id, bytes = process.WorkingSet64 };
        }

        private static MemoryRankRow[] SelectMemoryRanking(IEnumerable<MemoryRankRow> rows)
        {
            return rows.OrderByDescending(row => row.bytes).ThenBy(row => row.pid).Take(15).ToArray();
        }

        private static bool IsProtectedMemoryProcess(MemoryRankRow row, int selfPid)
        {
            return row.pid <= 4 || row.pid == selfPid || ProtectedMemoryProcesses.Contains(row.name);
        }

        private static MemoryRankRow[] ReadMemoryRanking()
        {
            var rows = new List<MemoryRankRow>();
            foreach (Process process in Process.GetProcesses())
            {
                using (process)
                {
                    try { rows.Add(ReadMemoryProcess(process)); }
                    catch (InvalidOperationException) { }
                    catch (Win32Exception) { }
                }
            }

            MemoryRankRow[] ranking = SelectMemoryRanking(rows);
            int selfPid;
            using (Process self = Process.GetCurrentProcess()) selfPid = self.Id;
            foreach (MemoryRankRow row in ranking)
            {
                if (IsProtectedMemoryProcess(row, selfPid)) continue;
                using (SafeProcessHandle handle = OpenProcess(QueryLimitedInformation, false, row.pid))
                {
                    row.instance = ReadProcessInstance(handle);
                    row.canEnd = row.instance != null && IsProcessCritical(handle, out bool critical) && !critical;
                }
            }
            return ranking;
        }

        private static string ReadProcessInstance(SafeProcessHandle handle)
        {
            if (handle.IsInvalid || !GetProcessTimes(handle, out long creation, out _, out _, out _))
                return null;
            return creation.ToString(CultureInfo.InvariantCulture);
        }

        private static void EndRankedMemoryProcess(MemoryRankRow row)
        {
            using (Process self = Process.GetCurrentProcess())
                if (IsProtectedMemoryProcess(row, self.Id))
                    throw new InvalidOperationException("此进程受保护，无法结束。");

            using (SafeProcessHandle handle = OpenProcess(QueryLimitedInformation | TerminateAccess | SynchronizeAccess, false, row.pid))
            {
                if (handle.IsInvalid)
                {
                    int error = Marshal.GetLastWin32Error();
                    if (error == 87) throw new InvalidOperationException("进程已退出，请刷新排行。");
                    if (error == 5) throw new InvalidOperationException("权限不足，无法结束该进程。");
                    throw new Win32Exception(error);
                }

                // Check and terminate through the same handle so a reused PID cannot redirect the action.
                if (WaitForSingleObject(handle, 0) == 0)
                    throw new InvalidOperationException("进程已退出，请刷新排行。");
                if (row.instance == null || ReadProcessInstance(handle) != row.instance)
                    throw new InvalidOperationException("进程记录已变化，请刷新排行后重试。");
                if (!IsProcessCritical(handle, out bool critical) || critical)
                    throw new InvalidOperationException("此进程受保护，无法结束。");
                if (!TerminateProcess(handle, 1))
                {
                    int error = Marshal.GetLastWin32Error();
                    if (WaitForSingleObject(handle, 0) == 0)
                        throw new InvalidOperationException("进程已退出，请刷新排行。");
                    if (error == 5) throw new InvalidOperationException("权限不足，无法结束该进程。");
                    throw new Win32Exception(error);
                }
                if (WaitForSingleObject(handle, 2000) != 0)
                    throw new InvalidOperationException("已请求结束进程，请刷新排行确认状态。");
            }
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern SafeProcessHandle OpenProcess(uint access, bool inherit, int processId);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetProcessTimes(SafeProcessHandle process, out long creation, out long exit, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool IsProcessCritical(SafeProcessHandle process, out bool critical);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern uint WaitForSingleObject(SafeProcessHandle handle, uint milliseconds);

        private static void EndProcessCore(int pid)
        {
            using (Process process = Process.GetProcessById(pid)) process.Kill();
        }

        private void EndProcess(int pid)
        {
            if (pid <= 4 || pid == Process.GetCurrentProcess().Id || !queryResults.Any(item => item.ProcessId == pid))
                throw new InvalidOperationException("请从查询结果选择可结束的进程。");
            EndProcessCore(pid);
            queryResults.RemoveAll(item => item.ProcessId == pid);
        }

        private Task<string> PickColorAsync()
        {
            TaskCompletionSource<string> completion = new TaskCompletionSource<string>();
            ScreenColorPickerForm picker = new ScreenColorPickerForm();
            picker.ColorPicked += delegate
            {
                Color color = picker.PickedColor;
                completion.TrySetResult(String.Format("#{0:X2}{1:X2}{2:X2}", color.R, color.G, color.B));
            };
            picker.FormClosed += delegate { completion.TrySetResult(null); };
            picker.Show(this);
            return completion.Task;
        }

        private object ReadMetrics()
        {
            double? percent = null;
            try
            {
                if (cpu == null)
                {
                    cpu = new PerformanceCounter("Processor", "% Processor Time", "_Total");
                    cpu.NextValue();
                }
                else percent = Math.Min(100, Math.Max(0, cpu.NextValue()));
            }
            catch (InvalidOperationException) { }
            catch (UnauthorizedAccessException) { }
            MemorySnapshot memory = SystemInfoProvider.GetMemory();
            var disk = new DriveInfo(Path.GetPathRoot(Environment.GetFolderPath(Environment.SpecialFolder.System)));
            double used = disk.TotalSize - disk.AvailableFreeSpace;
            return new
            {
                cpu = percent,
                mem = memory.Total == 0 ? (double?)null : 100.0 * memory.Used / memory.Total,
                memory = FunctionalNoNoPanelForm.FormatBytes(memory.Used) + " / " + FunctionalNoNoPanelForm.FormatBytes(memory.Total),
                disk = disk.TotalSize == 0 ? (double?)null : 100 * used / disk.TotalSize,
                storage = FunctionalNoNoPanelForm.FormatBytes((long)used) + " / " + FunctionalNoNoPanelForm.FormatBytes(disk.TotalSize),
                drive = disk.Name.TrimEnd('\\')
            };
        }

        private static bool IsSystemDark()
        {
            object light = Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1);
            return Convert.ToInt32(light ?? 1) == 0;
        }

        private void OnSystemPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
        {
            if (preview || IsDisposed || !IsHandleCreated) return;
            try { BeginInvoke((Action)(() => Post(new { evt = "appearance", dark = IsSystemDark() }))); }
            catch (InvalidOperationException) { }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            // Cloak before WinForms makes the HWND visible so WebView2 can paint without flashing an empty window.
            if (!preview && !firstFrameReady) startupCloakResult = SetStartupCloak(true);
            if (!preview)
            {
                const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;
                const int DWMWCP_ROUND = 2;
                int preference = DWMWCP_ROUND;
                compositorOwnsCorners = DwmSetWindowAttribute(Handle, DWMWA_WINDOW_CORNER_PREFERENCE,
                    ref preference, sizeof(int)) >= 0;
            }
            UpdateWindowRegion();
        }

        private bool PanelIsVisible => firstFrameReady && Visible && WindowState != FormWindowState.Minimized;

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            OnPanelVisibilityChanged();
        }

        private void OnPanelVisibilityChanged()
        {
            if (!firstFrameReady || Disposing || IsDisposed) return;
            bool visible = PanelIsVisible;
            if (!visible) CloseHotspotsSession();
            Post(new { evt = "panel-visibility", visible });
            if (visible)
            {
                stateTimer.Start();
                PushCodex();
            }
            else stateTimer.Stop();
        }

        protected override void OnLocationChanged(EventArgs e)
        {
            base.OnLocationChanged(e);
            startupAnimation?.MoveTo(StartupCenter);
        }

        protected override void OnDpiChanged(DpiChangedEventArgs e)
        {
            base.OnDpiChanged(e);
            UpdateWindowRegion();
        }

        private void UpdateWindowRegion()
        {
            if (preview || compositorOwnsCorners || !IsHandleCreated || WindowState == FormWindowState.Minimized) return;
            if (WindowState == FormWindowState.Maximized)
            {
                if (Region != null) Region = null;
                regionSize = Size.Empty;
                return;
            }
            if (Width <= 0 || Height <= 0 || (regionSize == Size && regionDpi == DeviceDpi)) return;
            regionSize = Size;
            regionDpi = DeviceDpi;

            // Match the 10 CSS-pixel outline while clipping the native WebView corners.
            int diameter = (20 * DeviceDpi + 48) / 96;
            // GDI excludes the right and bottom coordinates from the region.
            IntPtr region = CreateRoundRectRgn(0, 0, Width + 1, Height + 1, diameter, diameter);
            if (region == IntPtr.Zero) return;
            try { Region = System.Drawing.Region.FromHrgn(region); }
            finally { DeleteObject(region); }
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            // Changing the region while Win32 restores the window can interrupt its placement.
            if (!preview && !compositorOwnsCorners && IsHandleCreated && !Disposing)
                BeginInvoke((Action)UpdateWindowRegion);
            startupAnimation?.MoveTo(StartupCenter);
            if (windowReady) Post(new { evt = "window", maximized = WindowState == FormWindowState.Maximized });
            if (firstFrameReady && PanelIsVisible != stateTimer.Enabled) OnPanelVisibilityChanged();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                CloseHotspotsSession();
                StopStartupAnimation();
                startupHandoff?.Dispose();
                startupHandoff = null;
                firstFrame.TrySetCanceled();
                stateTimer.Dispose();
                Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnSystemPreferenceChanged;
                ClipboardSessionHistory.Changed -= ClipboardChanged;
                if (cpu != null) cpu.Dispose();
                if (panelIcon != null) panelIcon.Dispose();
            }
            base.Dispose(disposing);
        }

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRoundRectRgn(int left, int top, int right, int bottom, int width, int height);

        [DllImport("gdi32.dll")]
        private static extern bool DeleteObject(IntPtr handle);

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [StructLayout(LayoutKind.Sequential)]
        private struct PanelRect
        {
            public int Left, Top, Right, Bottom;
            public Rectangle Bounds => Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

        [DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr window, out PanelRect rect);

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr window, IntPtr after, int x, int y, int width, int height, uint flags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr SendMessage(IntPtr hWnd, int message, IntPtr wParam, IntPtr lParam);
    }
}
