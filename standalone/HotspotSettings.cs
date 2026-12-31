using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.Http;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace NoNoStandalone
{
    internal sealed class HotspotSettingsState
    {
        public bool baidu { get; set; }
        public bool zhihu { get; set; }
        public bool external { get; set; }
        public bool running { get; set; }
        public bool managed { get; set; }
    }

    internal interface IHotspotSettings
    {
        HotspotSettingsState Read();
        Task<bool> EditAsync(string source);
        Task<HotspotSettingsState> ReadGatewayAsync();
        Task<HotspotSettingsState> StartGatewayAsync();
        Task<HotspotSettingsState> StopGatewayAsync();
    }

    internal sealed class LocalHotspotSettings : IHotspotSettings
    {
        private static readonly string Runtime = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NoNoStandalone", "HotspotsGateway");
        private static readonly HttpClient HealthClient = new HttpClient(new HttpClientHandler
        {
            UseProxy = false,
            UseCookies = false,
            AllowAutoRedirect = false
        }) { Timeout = TimeSpan.FromSeconds(2), MaxResponseContentBufferSize = 8192 };
        private static int busy;

        private sealed class GatewayHealth
        {
            public string status { get; set; }
            public Dictionary<string, bool> configured { get; set; }
        }

        public HotspotSettingsState Read() =>
            ReadSettings(HotspotConfig.ReadGateway(HotspotConfig.AppDirectory));

        private static HotspotSettingsState ReadSettings(Uri gateway) => new HotspotSettingsState
            {
                external = gateway != null && !HotspotConfig.IsLocalGateway(gateway),
                baidu = File.Exists(Path.Combine(Runtime, "qianfan-user.dpapi")),
                zhihu = File.Exists(Path.Combine(Runtime, "zhihu-user.dpapi"))
            };

        public async Task<HotspotSettingsState> ReadGatewayAsync()
        {
            Uri gateway = HotspotConfig.ReadGateway(HotspotConfig.AppDirectory);
            HotspotSettingsState state = ReadSettings(gateway);
            if (state.external) return state;
            Task<bool> managed = Task.Run(() => IsManagedGateway(Runtime));
            if (!HotspotConfig.IsLocalGateway(gateway))
            {
                state.managed = await managed.ConfigureAwait(false);
                return state;
            }
            try
            {
                string payload = await HealthClient.GetStringAsync(new Uri(gateway, "healthz")).ConfigureAwait(false);
                GatewayHealth health = HotspotData.Json().Deserialize<GatewayHealth>(payload);
                state.running = health?.status == "ok" && health.configured != null &&
                    (!state.baidu || (health.configured.TryGetValue("baidu", out bool baidu) && baidu)) &&
                    (!state.zhihu || (health.configured.TryGetValue("zhihu", out bool zhihu) && zhihu));
            }
            catch (Exception error) when (error is HttpRequestException || error is OperationCanceledException ||
                error is IOException || error is ArgumentException || error is InvalidOperationException) { }
            state.managed = await managed.ConfigureAwait(false);
            return state;
        }

        private static bool IsManagedGateway(string runtime)
        {
            try
            {
                string pidPath = Path.Combine(runtime, "gateway.pid");
                if (!File.Exists(pidPath) || new FileInfo(pidPath).Length > 32 ||
                    !int.TryParse(File.ReadAllText(pidPath), out int pid) || pid <= 0) return false;
                string where = "SELECT Name, CommandLine FROM Win32_Process WHERE ProcessId = " +
                    pid.ToString(CultureInfo.InvariantCulture);
                string entry = Regex.Escape(Path.Combine(runtime, "server.mjs"));
                string pattern = "^\\s*(?:\"[^\"]+\"|\\S+)\\s+(?:\"" + entry + "\"|" + entry + ")(?:\\s|$)";
                using (var query = new ManagementObjectSearcher(new ManagementScope(), new ObjectQuery(where),
                    new EnumerationOptions { Timeout = TimeSpan.FromSeconds(2), ReturnImmediately = true }))
                using (var results = query.Get())
                {
                    foreach (ManagementObject process in results)
                    {
                        using (process)
                            if (String.Equals(process["Name"] as string, "node.exe", StringComparison.OrdinalIgnoreCase)
                                && process["CommandLine"] is string command && Regex.IsMatch(command, pattern, RegexOptions.IgnoreCase))
                                return true;
                    }
                }
            }
            catch (Exception error) when (error is ManagementException || error is IOException || error is COMException ||
                error is UnauthorizedAccessException || error is InvalidOperationException) { }
            return false;
        }

        public async Task<HotspotSettingsState> StartGatewayAsync()
        {
            AcquireGatewayOperation();
            try
            {
                HotspotSettingsState state = await ReadGatewayAsync().ConfigureAwait(false);
                if (state.external) throw new InvalidOperationException("当前使用外部网关，请在部署端启动。");
                if (!(state.baidu || state.zhihu))
                    throw new InvalidOperationException("请先在「编辑配置」中配置百度千帆或知乎热榜。");
                if (state.running) return state;
                int exit = await Task.Run(() => RunGatewayCommand("Start")).ConfigureAwait(false);
                if (exit == 0)
                {
                    state = await ReadGatewayAsync().ConfigureAwait(false);
                    if (state.running) return state;
                }
                throw new InvalidOperationException("本机网关未能启动，请检查 8787 端口是否被占用后重试。");
            }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        public async Task<HotspotSettingsState> StopGatewayAsync()
        {
            AcquireGatewayOperation();
            try
            {
                if (Read().external) throw new InvalidOperationException("当前使用外部网关，请在部署端关闭。");
                int exit = await Task.Run(() => RunGatewayCommand("Stop")).ConfigureAwait(false);
                if (exit == 0)
                {
                    HotspotSettingsState state = await ReadGatewayAsync().ConfigureAwait(false);
                    if (!state.managed) return state;
                }
                throw new InvalidOperationException("网关未关闭。这里只能关闭由 NoNo 管理的本机网关。");
            }
            finally { Interlocked.Exchange(ref busy, 0); }
        }

        private static void AcquireGatewayOperation()
        {
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
                throw new InvalidOperationException("另一项热点配置或网关操作正在进行，请稍后重试。");
        }

        public async Task<bool> EditAsync(string source)
        {
            if (!HotspotData.IsDomestic(source)) throw new InvalidOperationException("未知的热点数据源。");
            if (Read().external) throw new InvalidOperationException("当前使用外部网关，请在部署端编辑凭据。");
            AcquireGatewayOperation();
            try
            {
                int exit = await Task.Run(() => RunGatewayCommand(
                    source == "baidu" ? "Configure" : "ConfigureZhihu")).ConfigureAwait(false);
                switch (exit)
                {
                    case 0: return true;
                    case 2: return false;
                    case 3: throw new InvalidOperationException("凭据验证失败。请检查接口权限、额度及网络；之前的配置未替换。");
                    default: throw new InvalidOperationException("热点配置未应用，请检查本机网关是否正在被其他程序使用。");
                }
            }
            finally
            {
                Interlocked.Exchange(ref busy, 0);
            }
        }

        private static int RunGatewayCommand(string action)
        {
            string shell = FindExecutable("pwsh.exe", Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell", "7"));
            if (shell == null)
            {
                string windowsShell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
                if (File.Exists(windowsShell)) shell = windowsShell;
            }
            bool stopping = action == "Stop";
            string node = stopping ? null : FindExecutable("node.exe", Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs"));
            if (shell == null || (!stopping && node == null))
                throw new InvalidOperationException("本机热点网关需要 Windows PowerShell 5.1 或 PowerShell 7，以及 Node.js 20 或以上。");

            string directory = Path.Combine(Runtime, "editor", Assembly.GetExecutingAssembly().GetName().Version.ToString());
            Directory.CreateDirectory(directory);
            string script = Path.Combine(directory, "LocalGateway.ps1");
            Unpack("hotspots.local.editor.ps1", script);
            Unpack("hotspots.local.server.mjs", Path.Combine(directory, "server.mjs"));

            var launch = new ProcessStartInfo
            {
                FileName = shell,
                Arguments = "-NoProfile -NoLogo -STA -ExecutionPolicy Bypass -File \"" + script + "\"" +
                    " -Action " + action +
                    (stopping ? " -KeepEndpoint" : " -NodePath \"" + node + "\""),
                WorkingDirectory = directory,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            };
            using (Process process = Process.Start(launch))
            {
                if (process == null) throw new InvalidOperationException("没有启动热点网关工具。");
                process.WaitForExit();
                return process.ExitCode;
            }
        }

        private static string FindExecutable(string name, string fallbackDirectory)
        {
            string path = Environment.GetEnvironmentVariable("PATH") ?? "";
            foreach (string entry in new[] { fallbackDirectory }.Concat(path.Split(Path.PathSeparator)))
            {
                try
                {
                    string folder = Environment.ExpandEnvironmentVariables(entry.Trim().Trim('"'));
                    // Never resolve an executable from the panel's current directory.
                    if (folder.Length < 3 || folder[1] != ':' ||
                        (folder[2] != '\\' && folder[2] != '/')) continue;
                    string candidate = Path.GetFullPath(Path.Combine(folder, name));
                    if (File.Exists(candidate)) return candidate;
                }
                catch (Exception ex) when (ex is IOException || ex is ArgumentException || ex is NotSupportedException) { }
            }
            return null;
        }

        private static void Unpack(string resource, string path)
        {
            byte[] output;
            using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resource))
            {
                if (stream == null) throw new InvalidOperationException("安装包缺少热点配置资源。");
                using (var buffer = new MemoryStream())
                {
                    stream.CopyTo(buffer);
                    output = buffer.ToArray();
                }
            }
            if (File.Exists(path) && new FileInfo(path).Length == output.Length &&
                File.ReadAllBytes(path).SequenceEqual(output)) return;
            string pending = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.WriteAllBytes(pending, output);
                if (File.Exists(path)) File.Replace(pending, path, null);
                else File.Move(pending, path);
            }
            finally { if (File.Exists(pending)) File.Delete(pending); }
        }
    }
}
