using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;

namespace NoNoStandalone
{
    internal sealed class HotspotSettingsState
    {
        public bool baidu { get; set; }
        public bool zhihu { get; set; }
        public bool external { get; set; }
    }

    internal interface IHotspotSettings
    {
        HotspotSettingsState Read();
        Task<bool> EditAsync(string source);
    }

    internal sealed class LocalHotspotSettings : IHotspotSettings
    {
        private static readonly string Runtime = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "NoNoStandalone", "HotspotsGateway");
        private static int busy;

        public HotspotSettingsState Read()
        {
            Uri gateway = HotspotConfig.ReadGateway(HotspotConfig.AppDirectory);
            return new HotspotSettingsState
            {
                external = gateway != null && !HotspotConfig.IsLocalGateway(gateway),
                baidu = File.Exists(Path.Combine(Runtime, "qianfan-user.dpapi")),
                zhihu = File.Exists(Path.Combine(Runtime, "zhihu-user.dpapi"))
            };
        }

        public async Task<bool> EditAsync(string source)
        {
            if (!HotspotData.IsDomestic(source)) throw new InvalidOperationException("未知的热点数据源。");
            if (Read().external) throw new InvalidOperationException("当前使用外部网关，请在部署端编辑凭据。");
            if (Interlocked.CompareExchange(ref busy, 1, 0) != 0)
                throw new InvalidOperationException("已有一个热点配置窗口正在打开。");
            try
            {
                return await Task.Run(() => RunEditor(source)).ConfigureAwait(false);
            }
            finally
            {
                Interlocked.Exchange(ref busy, 0);
            }
        }

        private static bool RunEditor(string source)
        {
            string shell = FindExecutable("pwsh.exe", Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "PowerShell", "7"));
            string node = FindExecutable("node.exe", Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "nodejs"));
            if (shell == null || node == null)
                throw new InvalidOperationException("本机热点网关需要 PowerShell 7 和 Node.js 20 或以上，请安装后重试。");

            string directory = Path.Combine(Runtime, "editor", Assembly.GetExecutingAssembly().GetName().Version.ToString());
            Directory.CreateDirectory(directory);
            string script = Path.Combine(directory, "LocalGateway.ps1");
            Unpack("hotspots.local.editor.ps1", script);
            Unpack("hotspots.local.server.mjs", Path.Combine(directory, "server.mjs"));

            var launch = new ProcessStartInfo
            {
                FileName = shell,
                Arguments = "-NoProfile -NoLogo -STA -ExecutionPolicy Bypass -File \"" + script + "\"" +
                    " -Action " + (source == "baidu" ? "Configure" : "ConfigureZhihu") +
                    " -NodePath \"" + node + "\"",
                WorkingDirectory = directory,
                CreateNoWindow = true,
                WindowStyle = ProcessWindowStyle.Hidden,
                UseShellExecute = false
            };
            using (Process process = Process.Start(launch))
            {
                if (process == null) throw new InvalidOperationException("热点配置窗口没有启动。");
                process.WaitForExit();
                switch (process.ExitCode)
                {
                    case 0: return true;
                    case 2: return false;
                    case 3: throw new InvalidOperationException("凭据验证失败。请检查接口权限、额度及网络；之前的配置未替换。");
                    default: throw new InvalidOperationException("热点配置未应用，请检查本机网关是否正在被其他程序使用。");
                }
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
