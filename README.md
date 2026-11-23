# 诺诺（NoNo）

> 一只会陪你写代码、跟随 Codex 工作状态的 Windows 桌面电子宠物。

[下载最新版本](https://github.com/lfeternity/nono/releases/latest) · [查看 v1.0.4](https://github.com/lfeternity/nono/releases/tag/v1.0.4) · [安全策略](https://github.com/lfeternity/nono/security/policy)

![诺诺动作总览](run-nono/qa/contact-sheet.png)

诺诺是一只为 Codex Desktop 和 Windows 开发环境设计的轻量桌面伙伴。它拥有白色圆润机身、黑色屏幕脸、青蓝色发光眼睛和兔耳式能量天线，会根据空闲、运行、等待、审阅和失败等状态切换动画。

除了作为 Codex 自定义宠物使用，项目还提供独立 Windows 桌宠、Codex 状态联动、本地语音对话，以及带安全边界的电脑助手功能。

## 主要功能

- **九种动画状态**：覆盖空闲、移动、招手、跳跃、失败、等待、运行和审阅。
- **独立 Windows 桌宠**：支持拖动、右键菜单、动作切换、设置面板和单实例运行。
- **Codex 状态联动**：读取状态桥接文件，并在没有状态文件时进行保守的进程状态判断。
- **本地语音助手**：使用 Qwen3-ASR、Silero VAD、Kokoro TTS 和可选的本地 Ollama 对话模型。
- **框选区域翻译**：在任意桌面应用上框选文字，使用本地 PP-OCRv5 识别并原位显示译文。
- **电脑助手**：结合 Windows UI Automation、受控系统工具和 Codex App Server 完成明确授权的电脑任务。
- **隐私与安全控制**：敏感字段脱敏、危险操作拦截、确认机制、紧急停止和本地凭据加密。

## 预览

| 空闲 | 处理中 | 等待输入 |
| --- | --- | --- |
| ![空闲](run-nono/qa/previews/idle.gif) | ![处理中](run-nono/qa/previews/running.gif) | ![等待输入](run-nono/qa/previews/waiting.gif) |

| 招手 | 跳跃 | 失败 |
| --- | --- | --- |
| ![招手](run-nono/qa/previews/waving.gif) | ![跳跃](run-nono/qa/previews/jumping.gif) | ![失败](run-nono/qa/previews/failed.gif) |

完整动作画廊位于 [`run-nono/qa/action-gallery.html`](run-nono/qa/action-gallery.html)。

## 下载与安装

### 使用 Windows 安装包

推荐普通用户直接安装最新的 MSI：

- [NoNo v1.0.4 Windows x64 安装包](https://github.com/lfeternity/nono/releases/download/v1.0.4/NoNo-Desktop-Pet-1.0.4-x64.msi)
- 文件大小：约 2.71 MB
- SHA-256：`3A8A64BE2D4C9E8487DBEA5D23C4B3EE059196C722B4869780444067D15C8834`

安装要求：

- Windows 10 或 Windows 11，x64 系统
- .NET Framework 4.8 或更高版本

安装完成后，从开始菜单或桌面快捷方式启动 `NoNo Desktop Pet`。安装程序为当前用户安装，不要求写入系统级程序目录。

### 作为 Codex 自定义宠物安装

仓库中的 [`nono`](nono) 目录包含可直接使用的宠物资源：

```text
nono/
  avatar.json
  pet.json
  spritesheet.webp
```

当前 Codex Desktop 通常读取：

```text
%USERPROFILE%\.codex\avatars\nono\
  avatar.json
  spritesheet.webp
```

旧版或兼容模式可能读取：

```text
%USERPROFILE%\.codex\pets\nono\
  pet.json
  spritesheet.webp
```

复制完成后，重启 Codex Desktop，或在设置中刷新自定义宠物列表。

## 动画状态

精灵图尺寸为 `1536 x 1872`，使用 `192 x 208` 的单元格布局。

| 行 | 状态 | 用途 |
| --- | --- | --- |
| 0 | `idle` | 默认待机和轻微漂浮 |
| 1 | `running-right` | 向右移动或被向右拖动 |
| 2 | `running-left` | 向左移动或被向左拖动 |
| 3 | `waving` | 招手和问候 |
| 4 | `jumping` | 跳跃和积极反馈 |
| 5 | `failed` | 失败或错误反馈 |
| 6 | `waiting` | 等待用户输入 |
| 7 | `running` | Codex 正在处理任务 |
| 8 | `review` | 检查、审阅或提交前确认 |

最终精灵图位于 [`run-nono/final/spritesheet.webp`](run-nono/final/spritesheet.webp)，验证结果位于 [`run-nono/final/validation.json`](run-nono/final/validation.json)。

## Codex 状态联动

在桌宠右键菜单中打开 `Codex 状态`，或在设置面板中启用 `自动跟随`。程序会优先读取以下状态文件：

```text
%APPDATA%\NoNoStandalone\codex-status.txt
%APPDATA%\NoNoStandalone\codex-status.json
%USERPROFILE%\.codex\codex-status.txt
%USERPROFILE%\.codex\codex-status.json
当前目录\.codex\status.txt
当前目录\.codex\status.json
```

文本文件可以直接写入状态名：

```text
running
```

JSON 文件支持 `state`、`status`、`phase`、`activity` 或 `codexState` 字段：

```json
{
  "state": "waiting"
}
```

联动状态支持 `idle`、`running`、`waiting`、`review` 和 `failed`。没有状态文件时，程序只根据本机 Codex 相关进程和前台窗口进行保守判断。

## 剪贴板图片文字识别

面板的剪贴板图片页使用本地 `PP-OCRv5 Server Det + Server Rec` 提取文字，并使用 `en_PP-OCRv5 Mobile Rec` 复核代码、URL、账号和数字标点等 ASCII 技术文本，不会上传剪贴板图片。识别过程会保留原始分辨率，对小图放大、对大图重叠分块，对低置信度文字块增强后重试，并为下划线等低位标点扩展识别区域。模型不可用时依次降级到 PP-OCRv5 Mobile 和 Windows OCR。

首次识别需要初始化模型，后续图片会复用同一引擎。历史图片可以点击 `重新识别` 使用当前模型刷新结果；复制按钮只复制成功识别的正文，不会把错误信息作为正文复制。

## 框选区域翻译

右键桌宠并选择 `翻译框选区域`，随后在冻结的当前显示器画面上拖动鼠标。松开左键后，诺诺会识别选区文字、批量翻译，并在原文字位置显示译文。覆盖层工具栏可以复制全部译文或关闭结果，`Esc` 和鼠标右键可以取消框选。

OCR 使用安装包自带的 PP-OCRv5 Mobile 模型，在本机离线运行，不需要 Python，也不会把屏幕截图发送给翻译服务。翻译需要一个 OpenAI Chat Completions 兼容接口；可在右键菜单的 `区域翻译设置` 中配置目标语言、API 地址、模型和密钥。

推荐的免费本地翻译配置：

```text
API 地址：http://127.0.0.1:11434/v1
模型：qwen3:4b-instruct-2507-q4_K_M
API 密钥：留空
```

使用已安装的 Ollama 时，可先下载模型：

```powershell
ollama pull qwen3:4b-instruct-2507-q4_K_M
```

也可以配置远程 OpenAI 兼容服务。远程地址必须使用 HTTPS 并提供 API 密钥；程序只提交经过本地敏感信息过滤的 OCR 文本和无屏幕语义的段落 ID。PP-OCRv5 不可用时会降级到 Windows OCR，该异常路径会在系统临时目录短暂写入选区图片，并在识别结束后立即删除。

## 本地语音助手

语音功能默认关闭。启用后可以说 `nono`、`诺诺` 或 `你好 nono` 唤醒，也可以从右键菜单点击 `现在说话`。

首次配置需要：

- Python 3.13 和 Windows Python Launcher（`py.exe`）
- 可用的麦克风权限
- 下载模型所需的网络连接和磁盘空间

在项目根目录运行：

```powershell
.\voice\setup.ps1 -InstallOllama -PullChatModel
```

脚本会在 `voice` 目录内创建独立虚拟环境，并下载：

- Qwen3-ASR 0.6B 语音识别模型，约 1.9 GB
- Kokoro v1.1 语音合成模型，约 348 MB
- 可选的 Ollama 和 `qwen3:4b-instruct-2507-q4_K_M` 对话模型

运行时数据保存在以下本地目录，这些目录不会提交到 Git：

```text
voice/.venv/
voice/cache/
voice/models/
voice/ollama/
```

语音音频只在内存中处理，不保存原始录音。未配置云端屏幕模型时，普通语音对话可以完全使用本地模型。

## 电脑助手

电脑助手用于执行范围明确、可验证的 Windows 操作。复杂任务可以交给本机 Codex 规划，再通过诺诺提供的类型化工具执行。

主要能力包括：

- 启动和聚焦应用、管理普通窗口
- 媒体控制、浏览器打开网址和搜索
- 读取受支持目录中的文件信息
- 在确认后执行剪贴板、文件写入、复制、移动或重命名
- 结合截图和 UI Automation 查看桌面状态
- 使用 `Ctrl+Alt+Escape` 立即停止当前任务

安全边界包括：

- 支付、转账、购买和下单操作会被阻止
- 不提供删除文件或清空回收站工具
- 不读取密码、令牌、私钥等凭据
- 不修改安全软件、管理员设置或系统安全策略
- 敏感输入框和凭据相关界面会被脱敏或拒绝处理
- 状态变更根据设置进入建议或确认流程

电脑助手需要本机已安装并登录 Codex CLI。若启用云端屏幕分析，桌面截图和可见界面信息会发送给用户自行配置的模型服务商；启用前请确认其隐私政策和数据处理方式。

相关实现可查看：

- [`standalone/CodexComputerSafety.cs`](standalone/CodexComputerSafety.cs)
- [`standalone/CodexComputerPolicy.cs`](standalone/CodexComputerPolicy.cs)
- [`standalone/CodexComputerTools.cs`](standalone/CodexComputerTools.cs)

## 从源码构建

构建环境：

- Windows x64
- .NET SDK
- .NET Framework 4.8 参考程序集
- PowerShell

构建独立桌宠：

```powershell
dotnet build .\standalone\NoNoStandalone.csproj -c Release
```

输出文件：

```text
standalone\bin\Release\net48\NoNo-Standalone.exe
```

构建完整 MSI 和 EXE 安装包：

```powershell
.\installer\build.ps1
```

脚本会构建桌宠、WiX MSI 和一键 EXE 安装器，并将 `NoNo-Desktop-Pet-1.0.5-x64.msi`、`NoNo-Desktop-Pet-Setup-1.0.5-x64.exe` 与便携版 EXE 输出到 `release` 目录。双击 EXE 只显示安装进度，不显示安装向导，完成后会自动启动诺诺。构建过程会提取 EXE 的内嵌 MSI 并核对 SHA-256。WiX SDK 和 .NET Framework 参考程序集会通过 NuGet 自动还原。

## 自检

桌宠构建完成后，可以运行：

```powershell
.\standalone\bin\Release\net48\NoNo-Standalone.exe --self-test
.\standalone\bin\Release\net48\NoNo-Standalone.exe --codex-computer-self-test
.\standalone\bin\Release\net48\NoNo-Standalone.exe --screen-translation-self-test
.\standalone\bin\Release\net48\NoNo-Standalone.exe --clipboard-ocr-self-test
```

区域翻译深度自检会真实加载 PP-OCRv5、识别固定测试图，并通过本地伪服务验证 OpenAI 兼容响应和 `response_format` 降级逻辑。结果写入输出目录下的 `NoNo-ScreenTranslation.selftest.log`。

语音协议自检：

```powershell
.\voice\.venv\Scripts\python.exe .\voice\voice_service.py --self-test
```

精灵图已经通过项目验证：

- WebP 尺寸为 `1536 x 1872`
- 单元格尺寸为 `192 x 208`
- 未使用单元格保持透明
- 九种动作均有对应帧和 GIF 预览

## 项目结构

```text
.
├─ .github/              GitHub 安全策略
├─ installer/            WiX 安装器项目和构建脚本
├─ nono/                 Codex 自定义宠物发布资源
├─ patch-inspect/        Windows/WSL 自定义宠物路径补丁参考
├─ run-nono/             精灵图、动作帧、预览和验证结果
├─ standalone/           Windows 桌宠和电脑助手源码
├─ tools/                资源同步工具
└─ voice/                本地语音服务和安装脚本
```

`dist`、`release`、编译输出、语音模型、虚拟环境、缓存、日志和本机配置均由 `.gitignore` 排除。

## Windows 与 WSL

部分 Codex Desktop 版本在 Windows 与 WSL 混合路径环境下可能无法发现自定义宠物。遇到问题时：

1. 确认宠物文件位于当前 Codex 版本实际读取的 `avatars` 或 `pets` 目录。
2. 重启 Codex Desktop，并刷新自定义宠物列表。
3. 不要直接修改 WindowsApps 中的原始 Codex 安装目录。
4. 如需排查路径兼容问题，参考 [`patch-inspect`](patch-inspect) 中的说明和脚本。

## 隐私与安全

- API 密钥不会写入仓库或普通偏好设置文件。
- 本地保存的云端模型 API 密钥使用 Windows DPAPI `CurrentUser` 加密。
- 区域翻译截图默认只在内存中处理，发送给翻译服务的只有经过过滤的 OCR 文本。
- 麦克风音频默认不保存、不上传。
- 审计日志不记录文件正文、剪贴板正文或凭据内容。
- 原始参考素材、生成任务记录、本机路径和模型缓存不会上传到仓库。

发现安全问题时，请不要创建公开 Issue。请阅读[安全策略](https://github.com/lfeternity/nono/security/policy)，并使用 GitHub 私密漏洞报告。

## 参与项目

普通缺陷和功能建议可以通过 [GitHub Issues](https://github.com/lfeternity/nono/issues) 提交。准备代码或资源贡献前，请阅读[贡献指南](CONTRIBUTING.md)。提交日志、截图和配置文件前，请移除个人信息、API 密钥与本机路径。

## 许可证

本项目采用 [MIT License](LICENSE) 开源，可以自由使用、复制、修改和分发，但必须保留许可证和版权声明。

仓库中带有独立许可证或版权声明的第三方代码与资料，继续遵循其各自的授权条款。
