using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace NoNoStandalone
{
    internal sealed class QuickLauncherForm : Form
    {
        private const string DocumentUri = "https://nono-launcher.invalid/index.html";
        private const int LogicalWidth = 560;
        private const int EmptyHeight = 188;
        private const int WmDpiChanged = 0x02E0;
        private readonly WebView2 browser;
        private readonly Timer releaseTimer = new Timer { Interval = 30000 };
        private readonly JavaScriptSerializer json = new JavaScriptSerializer();
        private List<QuickEntry> links = new List<QuickEntry>();
        private List<QuickEntry> apps = new List<QuickEntry>();
        private bool ready;
        private string theme = "dark";
        private int logicalHeight = EmptyHeight;

        public QuickLauncherForm()
        {
            Text = "诺诺快速直达";
            AutoScaleMode = AutoScaleMode.None;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            ClientSize = new Size(LogicalWidth, EmptyHeight);
            BackColor = Color.FromArgb(23, 35, 45);
            browser = new WebView2
            {
                Dock = DockStyle.Fill,
                DefaultBackgroundColor = BackColor,
                AllowExternalDrop = false
            };
            Controls.Add(browser);
            Deactivate += delegate { Hide(); };
            releaseTimer.Tick += delegate
            {
                releaseTimer.Stop();
                if (!Visible) Close();
            };
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (Disposing || IsDisposed) return;
            // Retain the browser briefly for repeated shortcuts, not for the whole session.
            releaseTimer.Enabled = !Visible;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) releaseTimer.Dispose();
            base.Dispose(disposing);
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams parameters = base.CreateParams;
                parameters.ClassStyle |= NativeMethods.CS_DROPSHADOW;
                return parameters;
            }
        }

        public void ShowLauncher(Rectangle workingArea)
        {
            links = QuickEntryStore.Load(PanelStorage.LinksFile);
            apps = QuickEntryStore.Load(PanelStorage.AppsFile);
            string preference = PanelStorage.LoadPreference("web-panel-mode");
            object systemLight = preference == "system"
                ? Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "AppsUseLightTheme", 1)
                : null;
            theme = preference == "light" || (systemLight is int && (int)systemLight != 0) ? "light" : "dark";
            BackColor = theme == "light" ? Color.FromArgb(253, 254, 254) : Color.FromArgb(23, 35, 45);
            browser.DefaultBackgroundColor = BackColor;

            // Place the window on the target monitor before reading its effective DPI.
            CenterInWorkingArea(workingArea);
            ApplySize(workingArea);
            CenterInWorkingArea(workingArea);
            if (!Visible) Show();
            Activate();
            if (ready) FocusQuery();
        }

        protected override async void OnShown(EventArgs e)
        {
            base.OnShown(e);
            try
            {
                string profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                    "NoNo", "QuickLauncherWebView");
                CoreWebView2Environment environment = await CoreWebView2Environment.CreateAsync(null, profile);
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
                core.NewWindowRequested += (sender, args) => args.Handled = true;
                core.DownloadStarting += (sender, args) => args.Cancel = true;
                core.PermissionRequested += (sender, args) => args.State = CoreWebView2PermissionState.Deny;
                core.NavigationStarting += (sender, args) => args.Cancel = args.Uri != DocumentUri;
                core.AddWebResourceRequestedFilter("*", CoreWebView2WebResourceContext.All);
                core.WebResourceRequested += (sender, args) =>
                {
                    if (args.Request.Uri != DocumentUri)
                    {
                        args.Response = environment.CreateWebResourceResponse(null, 404, "Not Found", "");
                        return;
                    }
                    var content = new MemoryStream(System.Text.Encoding.UTF8.GetBytes(BuildDocument(theme)));
                    args.Response = environment.CreateWebResourceResponse(content, 200, "OK",
                        "Content-Type: text/html; charset=utf-8");
                };
                core.FrameNavigationStarting += (sender, args) => args.Cancel = true;
                core.WebMessageReceived += ReceiveMessage;
                core.Navigate(DocumentUri);
            }
            catch (Exception ex)
            {
                if (IsDisposed) return;
                ProgramLog.Write("Quick launcher WebView2 startup", ex);
                bool showError = Visible;
                Hide();
                if (showError)
                {
                    MessageBox.Show("无法加载快速直达。请检查 Microsoft Edge WebView2 Runtime 是否可用。",
                        "快速直达", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
                Close();
            }
        }

        private static string BuildDocument(string selectedTheme)
        {
            string design = ReadResource("quick-launcher.design.html");
            // The shipped popup uses the same styles and dialog markup reviewed in the browser.
            int headEnd = design.IndexOf("</head>", StringComparison.Ordinal);
            int dialogStart = design.IndexOf("<dialog class=\"launcher\"", StringComparison.Ordinal);
            int dialogEnd = design.IndexOf("</dialog>", dialogStart, StringComparison.Ordinal) + "</dialog>".Length;
            return design.Substring(0, headEnd).Replace("data-theme=\"dark\"", "data-theme=\"" + selectedTheme + "\"")
                + "<style>html,body{overflow:hidden;background:transparent}.launcher{box-shadow:none}</style>"
                + "</head><body>" + design.Substring(dialogStart, dialogEnd - dialogStart)
                + "<script>" + ReadResource("quick-launcher.native.js") + "</script></body></html>";
        }

        private static string ReadResource(string name)
        {
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(name))
            using (StreamReader reader = new StreamReader(stream))
            {
                return reader.ReadToEnd();
            }
        }

        private void FocusQuery()
        {
            if (!Visible) return;
            browser.Focus();
            Post(new { evt = "focus", theme });
        }

        private void Post(object message)
        {
            if (!IsDisposed && browser.CoreWebView2 != null)
                browser.CoreWebView2.PostWebMessageAsJson(json.Serialize(message));
        }

        private void ReceiveMessage(object sender, CoreWebView2WebMessageReceivedEventArgs e)
        {
            if (e.Source != DocumentUri) return;
            try
            {
                var message = json.Deserialize<Dictionary<string, object>>(e.WebMessageAsJson);
                string action = Convert.ToString(message["action"]);
                switch (action)
                {
                    case "ready":
                        ready = true;
                        FocusQuery();
                        break;
                    case "size":
                        logicalHeight = Math.Max(EmptyHeight, Math.Min(420, Convert.ToInt32(message["height"])));
                        ApplySize(Screen.FromControl(this).WorkingArea);
                        break;
                    case "close":
                        Hide();
                        break;
                    case "drag":
                        BeginInvoke(new Action(DragLauncher));
                        break;
                    case "preview":
                        string query = Convert.ToString(message["query"]);
                        if (!String.IsNullOrWhiteSpace(query))
                            Post(new { evt = "preview", query, result = Resolve(query.Trim()) });
                        break;
                    case "launch":
                        if (Visible) ExecuteQuery(Convert.ToString(message["query"]).Trim());
                        break;
                }
            }
            catch (Exception ex)
            {
                ProgramLog.Write("Quick launcher message", ex);
            }
        }

        private void ExecuteQuery(string query)
        {
            if (query.Length == 0) return;
            LaunchTarget result = Resolve(query);
            try
            {
                QuickTargetLauncher.Open(result.RawTarget);
                Hide();
            }
            catch (Exception ex)
            {
                ProgramLog.Write("Quick launcher: launch failed", ex);
                string text = result.Kind == "路径" ? "无法打开该路径，请检查路径后重试。"
                    : "无法打开该目标，请检查输入后重试。";
                Post(new { evt = "error", query, text });
            }
        }

        private LaunchTarget Resolve(string query)
        {
            QuickEntry link = FindStoredEntry(links, query);
            QuickEntry app = link == null ? FindStoredEntry(apps, query) : null;
            QuickEntry entry = link ?? app;
            string raw = entry == null ? query : entry.Target;
            string destination = string.IsNullOrWhiteSpace(raw) ? raw : QuickTargetLauncher.NormalizeTarget(raw);
            if (entry != null)
                return new LaunchTarget(entry.Keyword, destination, link != null ? "已保存网址" : "已保存应用",
                    link != null ? "↗" : "›", raw, true);

            string expanded = Environment.ExpandEnvironmentVariables(query);
            if (File.Exists(expanded) || Directory.Exists(expanded)
                || Regex.IsMatch(query, @"^(?:[a-z]:|\\\\|%[^%]+%[\\/]|\.{1,2}[\\/])", RegexOptions.IgnoreCase))
                return new LaunchTarget("打开路径", destination, "路径", "›", raw, false);
            Uri uri;
            if (Uri.TryCreate(destination, UriKind.Absolute, out uri))
            {
                if (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                    return new LaunchTarget("打开网址", destination, "网址", "↗", raw, false);
                if (uri.Scheme.Length > 1)
                    return new LaunchTarget("打开链接", destination, "链接", "↗", raw, false);
            }
            return new LaunchTarget("运行命令", destination, "命令", "›_", raw, false);
        }

        private static QuickEntry FindStoredEntry(List<QuickEntry> entries, string query)
        {
            QuickEntry prefixMatch = null;
            foreach (QuickEntry entry in entries)
            {
                string keyword = entry.Keyword ?? "";
                if (String.Equals(keyword, query, StringComparison.CurrentCultureIgnoreCase)) return entry;
                if (prefixMatch == null && keyword.StartsWith(query, StringComparison.CurrentCultureIgnoreCase))
                    prefixMatch = entry;
            }
            return prefixMatch;
        }

        private void CenterInWorkingArea(Rectangle workingArea)
        {
            Location = new Point(workingArea.Left + (workingArea.Width - Width) / 2,
                workingArea.Top + Math.Max(0, (workingArea.Height - Height) / 3));
        }

        private void ApplySize(Rectangle workingArea)
        {
            // WinForms DeviceDpi can report 96 while WebView2 uses the monitor's DPI.
            double scale = WindowNative.GetDpiScale(Handle);
            ClientSize = new Size(Math.Min(workingArea.Width, (int)Math.Ceiling(LogicalWidth * scale)),
                Math.Min(workingArea.Height, (int)Math.Ceiling(logicalHeight * scale)));
            UpdateWindowRegion();
        }

        protected override void WndProc(ref Message message)
        {
            base.WndProc(ref message);
            // Legacy WinForms does not always raise its managed DpiChanged event.
            if (message.Msg == WmDpiChanged && IsHandleCreated)
                ApplySize(Screen.FromControl(this).WorkingArea);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            UpdateWindowRegion();
        }

        private void UpdateWindowRegion()
        {
            if (!IsHandleCreated || Width <= 0 || Height <= 0) return;
            int radius = (int)Math.Round(18 * WindowNative.GetDpiScale(Handle));
            using (var rounded = NoNoPanelForm.RoundedRect(ClientRectangle, radius))
                Region = new Region(rounded);
        }

        private void DragLauncher()
        {
            if (!Visible || (Control.MouseButtons & MouseButtons.Left) == 0) return;
            ReleaseCapture();
            Point cursor = Cursor.Position;
            int coordinates = (cursor.X & 0xffff) | ((cursor.Y & 0xffff) << 16);
            SendMessage(Handle, 0x00A1, new IntPtr(2), new IntPtr(coordinates));
        }

        [DllImport("user32.dll")]
        private static extern bool ReleaseCapture();

        [DllImport("user32.dll")]
        private static extern IntPtr SendMessage(IntPtr window, int message, IntPtr wParam, IntPtr lParam);

        private sealed class LaunchTarget
        {
            public string Name { get; }
            public string Destination { get; }
            public string Kind { get; }
            public string Icon { get; }
            public bool Saved { get; }
            [ScriptIgnore]
            public string RawTarget { get; }

            public LaunchTarget(string name, string destination, string kind, string icon, string rawTarget, bool saved)
            {
                Name = name;
                Destination = destination;
                Kind = kind;
                Icon = icon;
                RawTarget = rawTarget;
                Saved = saved;
            }
        }
    }
}
