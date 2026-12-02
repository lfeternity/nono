using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NoNoStandalone
{
    internal sealed partial class PanelHost
    {
        private readonly Func<VoiceAssistantController> voiceService;
        private readonly Func<DesktopAgentCoordinator> computerService;
        private readonly Action voiceSaved;
        private readonly Action computerSaved;
        private string assistantTarget;
        private string primaryKeyDraft;
        private string fallbackKeyDraft;

        public void OpenAssistantSettings(string target)
        {
            if (windowReady) Post(new { evt = "assistant-route", target });
            else assistantTarget = target;
        }

        private string TakeAssistantTarget()
        {
            string target = assistantTarget;
            assistantTarget = null;
            return target;
        }

        public void NotifyAssistantStatus()
        {
            if (!windowReady || IsDisposed || !IsHandleCreated) return;
            if (InvokeRequired)
            {
                BeginInvoke((Action)NotifyAssistantStatus);
                return;
            }

            VoiceAssistantController voice = voiceService?.Invoke();
            DesktopAgentCoordinator computer = computerService?.Invoke();
            if (voice == null || computer == null) return;
            Post(new
            {
                evt = "assistant-status",
                voiceEnabled = voice.IsEnabled,
                voiceStatus = voice.StatusText,
                computerEnabled = computer.IsEnabled,
                computerStatus = computer.StatusText
            });
        }

        private async Task<object> HandleAssistantSettings(Dictionary<string, object> request)
        {
            VoiceAssistantController voice = voiceService?.Invoke();
            DesktopAgentCoordinator computer = computerService?.Invoke();
            if (voice == null || computer == null) throw new InvalidOperationException("助手暂不可用。");

            switch (Value(request, "action"))
            {
                case "read":
                    return new { voice = ReadVoiceSettings(voice), computer = ReadComputerSettings(computer) };
                case "voice-save":
                    VoiceAssistantSettings settings = voice.Settings;
                    settings.Enabled = AssistantFlag(request, "enabled");
                    settings.PythonPath = Value(request, "pythonPath").Trim();
                    settings.ChatModel = Value(request, "chatModel").Trim();
                    settings.OllamaUrl = Value(request, "ollamaUrl").Trim();
                    settings.FollowUpSeconds = AssistantNumber(request, "followUpSeconds", 5, 120);
                    settings.TtsVoice = AssistantNumber(request, "ttsVoice", 0, VoiceSettingsStore.GetTtsVoiceOptions().Count - 1);
                    settings.TtsRate = AssistantNumber(request, "ttsRate", -10, 10);
                    settings.CaptionSeconds = AssistantNumber(request, "captionSeconds", 3, 60);
                    settings.CommandRoutingEnabled = AssistantFlag(request, "commandRoutingEnabled");
                    settings.CommandCaptionEnabled = AssistantFlag(request, "commandCaptionEnabled");
                    if (settings.OllamaUrl.Length > 0) ValidateAssistantUrl(settings.OllamaUrl, "Ollama");
                    voice.ApplySettings(settings);
                    voiceSaved?.Invoke();
                    return ReadVoiceSettings(voice);
                case "computer-save":
                    return SaveComputerSettings(request, computer);
                case "computer-key":
                    // Let WebView2 finish dispatching before entering the modal WinForms message loop.
                    await Task.Yield();
                    return EditAssistantKey(request);
                case "computer-discard":
                    primaryKeyDraft = fallbackKeyDraft = null;
                    return ReadComputerSettings(computer);
                case "computer-test":
                    string endpoint = Value(request, "primaryBaseUrl").Trim();
                    string model = Value(request, "primaryModel").Trim();
                    string key = primaryKeyDraft ?? computer.Secrets.PrimaryApiKey;
                    ValidateAssistantModel(endpoint, model, "主模型");
                    if (String.IsNullOrWhiteSpace(key)) throw new InvalidOperationException("请先填写主模型 API 密钥。");
                    try
                    {
                        await new OpenAiCompatibleAgentClient(endpoint, model, key).TestAsync(CancellationToken.None);
                    }
                    catch (Exception)
                    {
                        throw new InvalidOperationException("连接测试失败，请检查 API 地址、模型、密钥和网络。");
                    }
                    return null;
                default:
                    throw new InvalidOperationException("未知助手设置操作。");
            }
        }

        private static object ReadVoiceSettings(VoiceAssistantController voice)
        {
            VoiceAssistantSettings settings = voice.Settings;
            return new
            {
                enabled = settings.Enabled, status = voice.StatusText,
                pythonPath = settings.PythonPath, chatModel = settings.ChatModel, ollamaUrl = settings.OllamaUrl,
                followUpSeconds = settings.FollowUpSeconds, ttsVoice = settings.TtsVoice, ttsRate = settings.TtsRate,
                captionSeconds = settings.CaptionSeconds, commandRoutingEnabled = settings.CommandRoutingEnabled,
                commandCaptionEnabled = settings.CommandCaptionEnabled,
                voices = VoiceSettingsStore.GetTtsVoiceOptions().Select(option => new { id = option.Id, label = option.DisplayName }).ToArray()
            };
        }

        private static object ReadComputerSettings(DesktopAgentCoordinator computer)
        {
            DesktopAgentSettings settings = computer.Settings;
            DesktopAgentSecrets secrets = computer.Secrets;
            return new
            {
                enabled = settings.Enabled, status = computer.StatusText, mode = (int)settings.Mode,
                primaryBaseUrl = settings.PrimaryBaseUrl, primaryModel = settings.PrimaryModel,
                primaryConfigured = !String.IsNullOrWhiteSpace(secrets.PrimaryApiKey),
                fallbackEnabled = settings.FallbackEnabled, fallbackBaseUrl = settings.FallbackBaseUrl,
                fallbackModel = settings.FallbackModel, fallbackConfigured = !String.IsNullOrWhiteSpace(secrets.FallbackApiKey),
                confirmLowRiskActions = settings.ConfirmLowRiskActions, maxSteps = settings.MaxSteps
            };
        }

        private object SaveComputerSettings(Dictionary<string, object> request, DesktopAgentCoordinator computer)
        {
            DesktopAgentSettings settings = computer.Settings;
            DesktopAgentSecrets secrets = computer.Secrets;
            settings.Enabled = AssistantFlag(request, "enabled");
            settings.Mode = (DesktopAgentMode)AssistantNumber(request, "mode", 0, 2);
            settings.PrimaryBaseUrl = Value(request, "primaryBaseUrl").Trim();
            settings.PrimaryModel = Value(request, "primaryModel").Trim();
            settings.FallbackEnabled = AssistantFlag(request, "fallbackEnabled");
            settings.FallbackBaseUrl = Value(request, "fallbackBaseUrl").Trim();
            settings.FallbackModel = Value(request, "fallbackModel").Trim();
            settings.ConfirmLowRiskActions = AssistantFlag(request, "confirmLowRiskActions");
            settings.MaxSteps = AssistantNumber(request, "maxSteps", 1, 30);
            secrets.PrimaryApiKey = primaryKeyDraft ?? secrets.PrimaryApiKey;
            secrets.FallbackApiKey = fallbackKeyDraft ?? secrets.FallbackApiKey;
            if (!String.IsNullOrWhiteSpace(secrets.PrimaryApiKey))
                ValidateAssistantModel(settings.PrimaryBaseUrl, settings.PrimaryModel, "主模型");
            if (settings.FallbackEnabled && !String.IsNullOrWhiteSpace(secrets.FallbackApiKey))
                ValidateAssistantModel(settings.FallbackBaseUrl, settings.FallbackModel, "回退模型");
            computer.ApplySettings(settings, secrets);
            primaryKeyDraft = fallbackKeyDraft = null;
            computerSaved?.Invoke();
            return ReadComputerSettings(computer);
        }

        private object EditAssistantKey(Dictionary<string, object> request)
        {
            string slot = Value(request, "slot");
            if (slot != "primary" && slot != "fallback") throw new InvalidOperationException("未知密钥类型。");
            string label = slot == "primary" ? "主模型" : "回退模型";

            using (Form editor = new Form())
            using (TextBox field = new TextBox { UseSystemPasswordChar = true, Dock = DockStyle.Fill, MaxLength = 4096 })
            {
                editor.Text = label + " API 密钥";
                editor.ClientSize = new System.Drawing.Size(440, 116);
                editor.FormBorderStyle = FormBorderStyle.FixedDialog;
                editor.StartPosition = FormStartPosition.CenterParent;
                editor.ShowInTaskbar = false;
                editor.MinimizeBox = editor.MaximizeBox = false;
                var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12), RowCount = 3, ColumnCount = 1 };
                var buttons = new FlowLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, FlowDirection = FlowDirection.RightToLeft };
                var accept = new Button { Text = "确定", DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "取消", DialogResult = DialogResult.Cancel };
                var clear = new Button { Text = "清除密钥", AutoSize = true, DialogResult = DialogResult.Ignore };
                buttons.Controls.AddRange(new Control[] { accept, cancel, clear });
                layout.Controls.Add(new Label { Text = "输入新密钥，随后在面板中保存。", AutoSize = true }, 0, 0);
                layout.Controls.Add(field, 0, 1);
                layout.Controls.Add(buttons, 0, 2);
                editor.Controls.Add(layout);
                editor.AcceptButton = accept;
                editor.CancelButton = cancel;
                accept.Enabled = false;
                field.TextChanged += (sender, args) => accept.Enabled = !String.IsNullOrWhiteSpace(field.Text);

                DialogResult result = editor.ShowDialog(this);
                if (result != DialogResult.OK && result != DialogResult.Ignore)
                    return new { changed = false, configured = false };
                string draft = result == DialogResult.Ignore ? "" : field.Text.Trim();
                if (slot == "primary") primaryKeyDraft = draft;
                else fallbackKeyDraft = draft;
                return new { changed = true, configured = draft.Length > 0 };
            }
        }

        private static bool AssistantFlag(Dictionary<string, object> request, string key)
        {
            object value;
            if (request.TryGetValue(key, out value) && value is bool) return (bool)value;
            throw new InvalidOperationException("助手开关值无效。");
        }

        private static int AssistantNumber(Dictionary<string, object> request, string key, int min, int max)
        {
            int value;
            if (Int32.TryParse(Value(request, key), NumberStyles.Integer, CultureInfo.InvariantCulture, out value) &&
                value >= min && value <= max) return value;
            throw new InvalidOperationException("助手设置的数值超出范围。");
        }

        private static Uri ValidateAssistantUrl(string value, string label)
        {
            Uri url;
            if (Uri.TryCreate(value, UriKind.Absolute, out url) && String.IsNullOrEmpty(url.UserInfo) &&
                (url.Scheme == Uri.UriSchemeHttps || url.Scheme == Uri.UriSchemeHttp)) return url;
            throw new InvalidOperationException(label + " API 地址必须是有效的 HTTP 或 HTTPS 地址。");
        }

        private static void ValidateAssistantModel(string endpoint, string model, string label)
        {
            ValidateAssistantUrl(endpoint, label);
            if (String.IsNullOrWhiteSpace(model)) throw new InvalidOperationException("请输入" + label + "名称。");
        }
    }
}
