using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace NoNoStandalone
{
    internal static class QuickTranslationSelfTest
    {
        public static int Run()
        {
            var report = new StringBuilder();
            int exit = 0;
            try
            {
                TestHotkeyMigration();
                report.AppendLine("Ctrl+Alt+Y legacy default migrates to Ctrl+Alt+U; custom and disabled bindings preserved: PASS");
                TestKeyboard();
                report.AppendLine("Enter=submit; Ctrl+Enter=newline; IME composition suppresses submission: PASS");
                TestCompactForm();
                report.AppendLine("Compact form: model caption, no submit button or headings, placeholder on empty focused input: PASS");
                TestDirectionAsync(QuickTranslationDirection.EnglishToChinese, "Hello.\r\n\r\nWorld.",
                    "from English into Simplified Chinese", "你好。\n\n世界。").GetAwaiter().GetResult();
                report.AppendLine("EN -> ZH, request and result paragraph breaks: PASS");
                TestDirectionAsync(QuickTranslationDirection.ChineseToEnglish, "中\r\n\r\n再见。",
                    "from Chinese into English", "Chinese\n\nGoodbye.").GetAwaiter().GetResult();
                report.AppendLine("ZH -> EN, request and result paragraph breaks: PASS");
                string allResults = TestAllResultsAsync().GetAwaiter().GetResult();
                report.AppendLine("Multiple choices, multiline text, and split text parts in response order: PASS");
                report.AppendLine("All results: " + allResults.Replace("\n", "\\n"));
                TestRejectionAsync("", "请输入").GetAwaiter().GetResult();
                TestRejectionAsync(new string('x', OpenAiScreenTranslationProvider.QuickTextMaxLength + 1), "文字过长")
                    .GetAwaiter().GetResult();
                report.AppendLine("Empty and oversized input rejected before network use: PASS");
                TestErrorAsync(429, "{}", "翻译请求过于频繁").GetAwaiter().GetResult();
                TestErrorAsync(200, "not JSON", "翻译服务未返回有效译文").GetAwaiter().GetResult();
                TestErrorAsync(200, Response("partial", "length"), "译文未生成完整").GetAwaiter().GetResult();
                report.AppendLine("HTTP 429, malformed and truncated result: PASS");
                TestCancellationAsync().GetAwaiter().GetResult();
                report.AppendLine("Cancel after the server received the request: PASS");
                report.AppendLine("Result: PASS");
            }
            catch (Exception ex)
            {
                report.AppendLine("Result: FAIL");
                report.AppendLine(ex.ToString());
                exit = 13;
            }

            File.WriteAllText(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "NoNo-QuickTranslation.selftest.log"),
                report.ToString(), new UTF8Encoding(false));
            return exit;
        }

        private static void TestHotkeyMigration()
        {
            const string action = QuickTranslationForm.HotkeyAction;
            var defaults = HotkeySettingsStore.LoadConfigured(new string[0][]);
            var quick = defaults.Find(item => item.Action == action);
            Require(quick.Enabled && quick.Gesture == "Ctrl+Alt+U", "The new default is not enabled.");
            Require(defaults.Find(item => item.Action == "screen-translation").Gesture == "Ctrl+Alt+T",
                "The screen translation hotkey changed.");

            quick = HotkeySettingsStore.LoadConfigured(new[] { new[] { action, "Alt + Ctrl + y", "1" } })
                .Find(item => item.Action == action);
            Require(quick.Enabled && quick.Gesture == "Ctrl+Alt+U", "A saved legacy default did not migrate.");

            quick = HotkeySettingsStore.LoadConfigured(new[] { new[] { action, "Ctrl+Alt+Y", "0" } })
                .Find(item => item.Action == action);
            Require(!quick.Enabled && quick.Gesture == "Ctrl+Alt+U", "Migration re-enabled a disabled shortcut.");

            quick = HotkeySettingsStore.LoadConfigured(new[] { new[] { action, "Ctrl+Shift+U", "1" } })
                .Find(item => item.Action == action);
            Require(quick.Enabled && quick.Gesture == "Ctrl+Shift+U", "A saved custom shortcut was replaced.");

            quick = HotkeySettingsStore.LoadConfigured(new[] { new[] { action, "Ctrl+Alt+Y", "1", "2" } })
                .Find(item => item.Action == action);
            Require(quick.Enabled && quick.Gesture == "Ctrl+Alt+Y", "An intentional current-version binding changed.");

            var conflict = HotkeySettingsStore.LoadConfigured(new[] {
                new[] { action, "Ctrl+Alt+Y", "1" },
                new[] { "quick-launch", "Ctrl + Alt + U", "1" }
            });
            quick = conflict.Find(item => item.Action == action);
            var launcher = conflict.Find(item => item.Action == "quick-launch");
            Require(!quick.Enabled && quick.Gesture == "Ctrl+Alt+U" && launcher.Enabled &&
                launcher.Gesture == "Ctrl + Alt + U",
                "The new default took over another saved shortcut.");
        }

        private static void TestKeyboard()
        {
            using (var input = new QuickTranslationInput())
            {
                int submits = 0;
                input.SubmitRequested += delegate { submits++; };
                input.Text = "one";
                input.SelectionStart = input.Text.Length;

                Require(Press(input, Keys.Enter).SuppressKeyPress && submits == 1 && input.Text == "one",
                    "Plain Enter did not submit without editing.");
                Require(Press(input, Keys.Control | Keys.Enter).SuppressKeyPress &&
                    submits == 1 && input.Text == "one" + Environment.NewLine, "Ctrl+Enter did not insert a line break.");

                SendMessage(input.Handle, 0x010D, IntPtr.Zero, IntPtr.Zero); // WM_IME_STARTCOMPOSITION
                Require(input.IsComposing && !Press(input, Keys.Enter).SuppressKeyPress && submits == 1,
                    "Enter submitted before IME confirmed the composition.");
                SendMessage(input.Handle, 0x010E, IntPtr.Zero, IntPtr.Zero); // WM_IME_ENDCOMPOSITION
                Require(!input.IsComposing && Press(input, Keys.Enter).SuppressKeyPress && submits == 2,
                    "Enter did not resume submission after composition.");
                input.ReadOnly = true;
                string previous = input.Text;
                Press(input, Keys.Enter);
                Press(input, Keys.Control | Keys.Enter);
                Require(submits == 2 && previous == input.Text, "Typing was not blocked during submission.");
            }
        }

        private static KeyEventArgs Press(QuickTranslationInput input, Keys key)
        {
            var args = new KeyEventArgs(key);
            typeof(QuickTranslationInput).GetMethod("OnKeyDown", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(input, new object[] { args });
            return args;
        }

        private static void TestCompactForm()
        {
            using (var form = new QuickTranslationForm())
            {
                var layout = (TableLayoutPanel)form.Controls[0];
                var modelCaption = (Label)layout.GetControlFromPosition(0, 1);
                var input = (QuickTranslationInput)layout.GetControlFromPosition(0, 2);
                var output = (TextBox)layout.GetControlFromPosition(0, 3);
                Require(layout.RowCount == 5 && layout.Controls.Count == 6 && output.ReadOnly &&
                    layout.GetControlFromPosition(1, 4).Text == "复制译文", "Unexpected controls in compact layout.");
                Require(modelCaption.Text == "当前使用模型：未选择模型", "Missing model caption.");
                typeof(QuickTranslationForm).GetMethod("SetModelCaption", BindingFlags.Instance | BindingFlags.NonPublic)
                    .Invoke(form, new object[] { " test-model " });
                Require(modelCaption.Text == "当前使用模型：test-model", "Configured model caption is incorrect.");

                form.Show();
                input.Focus();
                var placeholder = (Label)input.Controls[0];
                Require(input.Focused && placeholder.Visible && placeholder.Text == "输入要翻译的内容" &&
                    input.TextLength == 0, "The focused empty editor is missing its placeholder.");
                input.Text = "hello";
                Require(!placeholder.Visible, "The placeholder appears over entered text.");
                input.Clear();
                Require(placeholder.Visible, "The placeholder did not return after clearing.");
                SendMessage(input.Handle, 0x010D, IntPtr.Zero, IntPtr.Zero);
                Require(!placeholder.Visible, "The placeholder shows during IME composition.");
                SendMessage(input.Handle, 0x010E, IntPtr.Zero, IntPtr.Zero);
                Require(placeholder.Visible, "The placeholder did not return when empty composition ended.");
            }
        }

        private static async Task TestDirectionAsync(QuickTranslationDirection direction, string input,
            string languagePair, string translation)
        {
            using (var server = new MockService())
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                Task<string> requestTask = server.ServeOnceAsync(200, Response(translation));
                ScreenTranslationSettings settings = server.Settings;
                var result = await new OpenAiScreenTranslationProvider().TranslateTextAsync(
                    input, direction, settings, new ScreenTranslationSecrets(), timeout.Token).ConfigureAwait(false);
                Require(result == translation, "Translation or paragraph breaks changed.");
                Require(settings.TargetLanguage == "日本語", "Quick translation changed the region's target setting.");

                string request = await requestTask.ConfigureAwait(false);
                int separator = request.IndexOf("\r\n\r\n", StringComparison.Ordinal);
                Require(request.StartsWith("POST /v1/chat/completions HTTP/", StringComparison.Ordinal) && separator >= 0,
                    "The request did not use the configured chat endpoint.");

                var json = new JavaScriptSerializer().Deserialize<Dictionary<string, object>>(request.Substring(separator + 4));
                var messages = (System.Collections.IList)json["messages"];
                var system = (Dictionary<string, object>)messages[0];
                var user = (Dictionary<string, object>)messages[1];
                Require((string)json["model"] == "mock-translation" &&
                    (string)system["role"] == "system" && ((string)system["content"]).Contains(languagePair) &&
                    (string)user["role"] == "user" && (string)user["content"] == input,
                    "The request lost its model, direction or verbatim input.");
            }
        }

        private static async Task<string> TestAllResultsAsync()
        {
            using (var server = new MockService())
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                const string fixture = "{\"choices\":[" +
                    "{\"finish_reason\":\"stop\",\"message\":{\"content\":\"你好。\\n\\n世界。\"}}," +
                    "{\"finish_reason\":\"stop\",\"message\":{\"content\":\"  \"}}," +
                    "{\"finish_reason\":\"length\",\"message\":{\"content\":\"截断的译文\"}}," +
                    "{\"finish_reason\":\"stop\",\"message\":{\"content\":[" +
                    "{\"type\":\"text\",\"text\":\"大家\"},{\"type\":\"text\",\"text\":\"好！\"}]}}," +
                    "{\"message\":{\"content\":\"各位好。\"}}]}";
                Task<string> requestTask = server.ServeOnceAsync(200, fixture);
                string result = await new OpenAiScreenTranslationProvider().TranslateTextAsync(
                    "Hello.\r\n\r\nWorld.", QuickTranslationDirection.EnglishToChinese, server.Settings,
                    new ScreenTranslationSecrets(), timeout.Token).ConfigureAwait(false);
                await requestTask.ConfigureAwait(false);
                const string expected = "你好。\n\n世界。\n\n大家好！\n\n各位好。";
                Require(result == expected, "Expected all complete results; actual: " + result.Replace("\n", "\\n"));
                return result;
            }
        }

        private static async Task TestRejectionAsync(string source, string expected)
        {
            try
            {
                await new OpenAiScreenTranslationProvider().TranslateTextAsync(source, QuickTranslationDirection.EnglishToChinese,
                    null, null, CancellationToken.None).ConfigureAwait(false);
            }
            catch (InvalidOperationException ex) when (ex.Message.StartsWith(expected, StringComparison.Ordinal))
            {
                return;
            }
            throw new InvalidOperationException("Input should be rejected before accessing service configuration.");
        }

        private static async Task TestErrorAsync(int code, string body, string expected)
        {
            using (var server = new MockService())
            using (var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                Task<string> requestTask = server.ServeOnceAsync(code, body);
                try
                {
                    await new OpenAiScreenTranslationProvider().TranslateTextAsync("Hello.",
                        QuickTranslationDirection.EnglishToChinese, server.Settings,
                        new ScreenTranslationSecrets(), timeout.Token).ConfigureAwait(false);
                }
                catch (InvalidOperationException ex) when (ex.Message.StartsWith(expected, StringComparison.Ordinal))
                {
                    await requestTask.ConfigureAwait(false);
                    return;
                }
                throw new InvalidOperationException("Expected validation error: " + expected);
            }
        }

        private static async Task TestCancellationAsync()
        {
            using (var server = new MockService())
            using (var cancel = new CancellationTokenSource(TimeSpan.FromSeconds(5)))
            {
                Task holdResponse = server.HoldResponseAsync();
                Task<string> requestTask = server.ReceivedRequest;
                try
                {
                    Task<string> translation = new OpenAiScreenTranslationProvider().TranslateTextAsync("Hello.",
                        QuickTranslationDirection.EnglishToChinese, server.Settings,
                        new ScreenTranslationSecrets(), cancel.Token);
                    Require(await Task.WhenAny(requestTask, translation).ConfigureAwait(false) == requestTask,
                        "Translation finished before the mock server received the request.");
                    await requestTask.ConfigureAwait(false);
                    cancel.Cancel();
                    try
                    {
                        await translation.ConfigureAwait(false);
                    }
                    catch (OperationCanceledException)
                    {
                        return;
                    }
                    throw new InvalidOperationException("The pending HTTP request was not canceled.");
                }
                finally
                {
                    server.ReleaseResponse();
                    server.Dispose();
                    await holdResponse.ConfigureAwait(false);
                }
            }
        }

        private static string Response(string text, string stop = "stop")
        {
            return new JavaScriptSerializer().Serialize(new
            {
                choices = new[] { new { finish_reason = stop, message = new { content = text } } }
            });
        }

        private static void Require(bool condition, string message)
        {
            if (!condition) throw new InvalidOperationException(message);
        }

        [DllImport("user32.dll", EntryPoint = "SendMessageW")]
        private static extern IntPtr SendMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);

        private sealed class MockService : IDisposable
        {
            private readonly TcpListener listener = new TcpListener(IPAddress.Loopback, 0);
            private readonly TaskCompletionSource<string> request = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            private readonly TaskCompletionSource<bool> release = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);

            public ScreenTranslationSettings Settings { get; }

            public MockService()
            {
                listener.Start();
                int port = ((IPEndPoint)listener.LocalEndpoint).Port;
                Settings = new ScreenTranslationSettings
                {
                    ApiBaseUrl = "http://127.0.0.1:" + port + "/v1",
                    Model = "mock-translation",
                    TargetLanguage = "日本語"
                };
            }

            public Task<string> ReceivedRequest => request.Task;

            public async Task<string> ServeOnceAsync(int code, string body)
            {
                using (TcpClient client = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                using (NetworkStream stream = client.GetStream())
                {
                    string raw = await FakeOpenAiTranslationServer.ReadRequestAsync(stream).ConfigureAwait(false);
                    await FakeOpenAiTranslationServer.WriteJsonResponseAsync(
                        stream, code, code == 200 ? "OK" : "Too Many Requests", body).ConfigureAwait(false);
                    return raw;
                }
            }

            public async Task HoldResponseAsync()
            {
                // The cancellation case deliberately keeps the connection open without a response.
                try
                {
                    using (TcpClient client = await listener.AcceptTcpClientAsync().ConfigureAwait(false))
                    using (NetworkStream stream = client.GetStream())
                    {
                        request.TrySetResult(await FakeOpenAiTranslationServer.ReadRequestAsync(stream).ConfigureAwait(false));
                        await release.Task.ConfigureAwait(false);
                    }
                }
                catch (Exception ex) { request.TrySetException(ex); }
            }

            public void ReleaseResponse() { release.TrySetResult(true); }
            public void Dispose()
            {
                ReleaseResponse();
                listener.Stop();
            }
        }
    }
}
