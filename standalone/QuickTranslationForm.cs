using System;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace NoNoStandalone
{
    internal enum QuickTranslationDirection
    {
        EnglishToChinese,
        ChineseToEnglish
    }

    internal sealed class QuickTranslationForm : Form
    {
        public const string HotkeyAction = "quick-translation";
        private const string DirectionPreference = "quick-translation-direction";
        private const string ModelCaption = "当前使用模型：";

        private readonly OpenAiScreenTranslationProvider provider = new OpenAiScreenTranslationProvider();
        private readonly QuickTranslationInput input = new QuickTranslationInput();
        private readonly ComboBox direction = new ComboBox();
        private readonly TextBox result = new TextBox();
        private readonly Label modelStatus = new Label();
        private readonly Label status = new Label();
        private readonly Button copy = new Button();
        private CancellationTokenSource operation;

        public QuickTranslationForm()
        {
            Text = "快捷翻译";
            Font = SystemFonts.MessageBoxFont;
            AutoScaleMode = AutoScaleMode.Dpi;
            ClientSize = new Size(480, 310);
            MinimumSize = new Size(430, 300);
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            MinimizeBox = false;
            MaximizeBox = false;

            direction.DropDownStyle = ComboBoxStyle.DropDownList;
            direction.AccessibleName = "翻译方向";
            direction.Items.AddRange(new object[] { "英 → 中（简体）", "中 → 英" });
            direction.SelectedIndex = LoadLastDirection();
            direction.Dock = DockStyle.Fill;

            input.AccessibleName = "翻译输入";
            input.AccessibleDescription = "Enter 翻译，Ctrl+Enter 换行，Esc 关闭。";
            input.Dock = DockStyle.Fill;
            input.SubmitRequested += async delegate { await SubmitAsync(); };
            input.TextChanged += delegate { ClearResult(); };

            result.Multiline = true;
            result.ReadOnly = true;
            result.ScrollBars = ScrollBars.Vertical;
            result.AccessibleName = "翻译结果";
            result.Dock = DockStyle.Fill;

            ConfigureButton(copy, "复制译文");
            copy.Enabled = false;
            copy.Click += delegate
            {
                try
                {
                    Clipboard.SetText(result.Text);
                    status.Text = "已复制译文。";
                }
                catch (ExternalException)
                {
                    status.Text = "剪贴板正忙，请稍后再试。";
                }
            };

            modelStatus.Dock = DockStyle.Fill;
            modelStatus.TextAlign = ContentAlignment.MiddleLeft;
            modelStatus.AutoEllipsis = true;
            modelStatus.Margin = new Padding(3, 0, 3, 0);
            status.Dock = DockStyle.Fill;
            status.TextAlign = ContentAlignment.MiddleLeft;
            status.AutoEllipsis = true;
            status.Margin = new Padding(3, 0, 3, 0);

            TableLayoutPanel layout = new TableLayoutPanel
            {
                Dock = DockStyle.Fill,
                Padding = new Padding(12, 8, 12, 8),
                ColumnCount = 2,
                RowCount = 5
            };
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100F));
            layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 102F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 34F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 55F));
            layout.RowStyles.Add(new RowStyle(SizeType.Percent, 45F));
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 36F));

            layout.Controls.Add(direction, 0, 0);
            layout.SetColumnSpan(direction, 2);
            AddFullWidth(layout, modelStatus, 1);
            AddFullWidth(layout, input, 2);
            AddFullWidth(layout, result, 3);
            layout.Controls.Add(status, 0, 4);
            layout.Controls.Add(copy, 1, 4);
            Controls.Add(layout);

            SetModelCaption(null);

            direction.SelectedIndexChanged += delegate
            {
                ClearResult();
                try
                {
                    PanelStorage.SavePreference(DirectionPreference, direction.SelectedIndex == 1 ? "zh-en" : "en-zh");
                }
                catch (IOException) { status.Text = "翻译方向仅在本窗口保留。"; }
                catch (UnauthorizedAccessException) { status.Text = "翻译方向仅在本窗口保留。"; }
            };
        }

        public void ShowPopup(Rectangle workingArea)
        {
            if (!Visible || !workingArea.Contains(Bounds))
            {
                Location = CenterIn(workingArea);
            }
            if (!Visible)
            {
                RefreshModelStatus();
                Show();
                Location = CenterIn(workingArea);
            }

            Activate();
            input.Focus();
        }

        protected override bool ProcessDialogKey(Keys keyData)
        {
            if (keyData == Keys.Escape && !input.IsComposing)
            {
                Close();
                return true;
            }
            return base.ProcessDialogKey(keyData);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && operation != null)
            {
                CancellationTokenSource pending = operation;
                operation = null;
                pending.Cancel();
            }
            base.Dispose(disposing);
        }

        private async Task SubmitAsync()
        {
            if (operation != null || String.IsNullOrWhiteSpace(input.Text))
            {
                return;
            }
            if (input.TextLength > OpenAiScreenTranslationProvider.QuickTextMaxLength)
            {
                status.Text = "每次最多 " + OpenAiScreenTranslationProvider.QuickTextMaxLength + " 字符，请分段翻译。";
                return;
            }

            using (var current = new CancellationTokenSource())
            {
                operation = current;
                ClearResult();
                SetBusy(true);
                try
                {
                    var source = input.Text;
                    var pair = direction.SelectedIndex == 1
                        ? QuickTranslationDirection.ChineseToEnglish
                        : QuickTranslationDirection.EnglishToChinese;
                    var service = ScreenTranslationSettingsStore.Load();
                    var secrets = ScreenTranslationSettingsStore.LoadSecrets();
                    SetModelCaption(service.Model);
                    if (ScreenTranslationSettingsStore.Validate(service, secrets).Length > 0)
                    {
                        status.Text = "请先到 NoNo 面板「设置 → 翻译服务」配置模型和服务。";
                        return;
                    }

                    status.Text = "翻译中…";
                    string translated = await provider.TranslateTextAsync(source, pair, service, secrets, current.Token);
                    if (operation == current && !IsDisposed)
                    {
                        result.Text = translated.Replace("\r\n", "\n").Replace('\r', '\n').Replace("\n", "\r\n");
                        copy.Enabled = true;
                        status.Text = "翻译完成。";
                    }
                }
                catch (OperationCanceledException) when (current.IsCancellationRequested)
                {
                    // Closing the window cancels the request and discards its result.
                }
                catch (InvalidOperationException ex)
                {
                    if (operation == current && !IsDisposed)
                    {
                        status.Text = ex.Message;
                    }
                }
                catch (Exception)
                {
                    if (operation == current && !IsDisposed)
                    {
                        status.Text = "翻译失败，请检查服务设置后重试。";
                    }
                }
                finally
                {
                    if (operation == current && !IsDisposed)
                    {
                        operation = null;
                        SetBusy(false);
                    }
                }
            }
        }

        private void SetBusy(bool busy)
        {
            input.ReadOnly = busy;
            direction.Enabled = !busy;
        }

        private void ClearResult()
        {
            result.Clear();
            copy.Enabled = false;
            status.Text = "";
        }

        private static int LoadLastDirection()
        {
            try { return PanelStorage.LoadPreference(DirectionPreference) == "zh-en" ? 1 : 0; }
            catch (IOException) { return 0; }
            catch (UnauthorizedAccessException) { return 0; }
        }

        private void RefreshModelStatus()
        {
            try
            {
                var service = ScreenTranslationSettingsStore.Load();
                SetModelCaption(service.Model);
                status.Text = ScreenTranslationSettingsStore.Validate(service, ScreenTranslationSettingsStore.LoadSecrets());
            }
            catch (IOException) { status.Text = "读取翻译设置失败，请检查服务设置。"; }
            catch (UnauthorizedAccessException) { status.Text = "读取翻译设置失败，请检查服务设置。"; }
        }

        private void SetModelCaption(string model)
        {
            modelStatus.Text = ModelCaption + (String.IsNullOrWhiteSpace(model) ? "未选择模型" : model.Trim());
        }

        private Point CenterIn(Rectangle area)
        {
            return new Point(area.X + Math.Max(0, (area.Width - Width) / 2),
                area.Y + Math.Max(0, (area.Height - Height) / 2));
        }

        private static void AddFullWidth(TableLayoutPanel layout, Control control, int row)
        {
            layout.Controls.Add(control, 0, row);
            layout.SetColumnSpan(control, 2);
        }

        private static void ConfigureButton(Button button, string text)
        {
            button.Text = text;
            button.Dock = DockStyle.Fill;
        }
    }

    internal sealed class QuickTranslationInput : TextBox
    {
        private const int WmImeStartComposition = 0x010D;
        private const int WmImeEndComposition = 0x010E;
        private readonly Label placeholder = new PlaceholderLabel();

        public event EventHandler SubmitRequested;
        public bool IsComposing { get; private set; }

        public QuickTranslationInput()
        {
            Multiline = true;
            AcceptsReturn = true;
            ScrollBars = ScrollBars.Vertical;

            // EM_SETCUEBANNER does not support multiline edit controls.
            placeholder.Text = "输入要翻译的内容";
            placeholder.AutoSize = true;
            placeholder.Location = new Point(2, 1);
            placeholder.ForeColor = SystemColors.GrayText;
            placeholder.TabStop = false;
            Controls.Add(placeholder);
            UpdatePlaceholder();
        }

        protected override void OnTextChanged(EventArgs e)
        {
            base.OnTextChanged(e);
            UpdatePlaceholder();
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (!IsComposing && e.KeyCode == Keys.Enter)
            {
                if (e.Modifiers == Keys.Control)
                {
                    e.SuppressKeyPress = true;
                    if (!ReadOnly)
                    {
                        SelectedText = Environment.NewLine;
                    }
                    return;
                }
                if (e.Modifiers == Keys.None)
                {
                    e.SuppressKeyPress = true;
                    if (!ReadOnly)
                    {
                        SubmitRequested?.Invoke(this, EventArgs.Empty);
                    }
                    return;
                }
            }
            base.OnKeyDown(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WmImeStartComposition)
            {
                IsComposing = true;
                UpdatePlaceholder();
            }
            base.WndProc(ref m);
            if (m.Msg == WmImeEndComposition)
            {
                IsComposing = false;
                UpdatePlaceholder();
            }
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            IsComposing = false;
            UpdatePlaceholder();
        }

        private void UpdatePlaceholder()
        {
            if (placeholder != null)
            {
                placeholder.Visible = TextLength == 0 && !IsComposing;
            }
        }

        private sealed class PlaceholderLabel : Label
        {
            protected override void WndProc(ref Message m)
            {
                const int WmNcHitTest = 0x0084;
                const int HtTransparent = -1;
                if (m.Msg == WmNcHitTest)
                {
                    // Clicks over the placeholder still go to the text box.
                    m.Result = (IntPtr)HtTransparent;
                    return;
                }
                base.WndProc(ref m);
            }
        }
    }
}
