# NoNo 国内热点网关

这是面向发布方和本机配置用户的服务，不随 Windows 安装包分发。桌面版直连 BBC World 和 Hacker News，百度千帆与知乎经本服务获取。正式部署不依赖公开示例站点。

## 1. 准备数据源

- **百度千帆：** 在 [百度千帆平台](https://qianfan.cloud.baidu.com/) 开通网页搜索（AI Search / Web Search），确认额度，把 Key 设为网关环境变量 **QIANFAN_API_KEY**。网关使用 `POST https://qianfan.baidubce.com/v2/ai_search/web_search` 按北京时间检索近期单篇报道: 默认先查中新网，合格标题不足 8 条时补查一次新华网。对结果再核验文章链接与时间，过滤首页、栏目、滚动导航、旧闻和重复标题，按新到旧保留不超过 15 条；不以导航页凑数，不显示百度热搜名次。自定义 **NONO_BAIDU_SEARCH_QUERY** 仍要通过同样的文章校验。不要把 Key 写入仓库、桌面端或日志。
- **知乎开放平台：** 在[个人中心](https://developer.zhihu.com/profile)开通[知乎热榜 API](https://developer.zhihu.com/docs?key=hot_list)并生成 Access Secret，设为服务环境变量 **ZHIHU_ACCESS_SECRET**。网关请求官方接口 `GET https://developer.zhihu.com/api/v1/content/hot_list?Limit=30`，带 Bearer 与秒级 Unix 时间戳。保留官方顺序，不转发摘要、缩略图或密钥。下方的自定义 HTTPS 上游只是可选兼容配置；不填不影响官方接口。

知乎上游标准输入示例（至少一条有效条目）：

    {
      "updatedAt": "2026-05-01T10:00:00Z",
      "items": [
        { "itemId": "q-123", "title": "标题", "url": "https://www.zhihu.com/question/123", "rank": 1 }
      ]
    }

## 2. 启动和发布

开发机使用 Node.js 20 或更新版本，无 npm 依赖：

    node --test services/hotspots/server.test.mjs
    node --env-file=/path/to/gateway.env services/hotspots/server.mjs

本服务默认监听 `127.0.0.1:8787`。正式部署以 HTTPS 反向代理到本服务，保留以下路径；生产环境建议配置入口限流，并过滤代理及诊断日志中的凭据。也可以使用本目录 Dockerfile，在容器平台的密钥设置里配置环境变量。部署统一入口后，访问：

| 路径 | 用途 |
| --- | --- |
| `GET /healthz` | 检查网关是否启动、两源是否已配置；不访问上游，也不显示密钥。 |
| `GET /v1/hotspots/baidu` | 验证百度千帆 Key、Web Search 权限、额度与实际字段。 |
| `GET /v1/hotspots/zhihu` | 验证可选的知乎上游。 |

正常响应含 `sourceId`、`status`、`fetchedAt`、`updatedAt` 和 `items`；上游故障时最多保留 24 小时的旧数据，标记为 `stale`。无可用缓存时返回 `429` 或 `503`，并给出 `Retry-After`；没配置的数据源返回 `503` 和 `X-NoNo-Hotspot-Status: unconfigured`。
缓存按来源保存在进程内，正常 15 分钟合并一次请求。若运行多个实例并共享供应商额度，请在入口集中缓存或使用单实例。

## 3. 在当前 Windows 电脑启用

从 NoNo 1.0.40 开始，可在桌面面板的「今日热点 → 编辑配置」直接进入「设置 → 热点数据源」，分别输入百度千帆或知乎凭据。设置页只显示已配置状态，实际输入使用本机掩码窗口，失败或取消不会替换已有的凭据。

本机网关可使用 Windows 自带的 PowerShell 5.1 或 PowerShell 7，需要 Node.js 20 或以上。也可从命令行打开本机密码输入窗口：

    pwsh -NoProfile -STA -File services/hotspots/LocalGateway.ps1 -Action Configure

窗口会先验证百度千帆搜索权限。成功后，Key 由 Windows 当前用户加密保存在本机，不进入命令行、仓库或桌面端页面。脚本只让网关监听 `127.0.0.1:8787`，并为 NoNo 应用该地址；这个固定回环地址是唯一允许的非 HTTPS 网关。由面板启动的配置会立即生效；若在命令行首次更改了网关地址，重开热点页或重启 NoNo。

也可以直接配置知乎热榜：

    pwsh -NoProfile -STA -File services/hotspots/LocalGateway.ps1 -Action ConfigureZhihu

只需填写知乎 Access Secret，不必再次填写千帆 Key。脚本先验证新凭据，再把已配置的数据源一起应用到本机网关。

查询本机状态用 `-Action Status`。已保存凭据时，可在「热点关注 → 国内热点」启动或关闭本机网关。启动后 NoNo 会自动刷新国内热点；关闭后保留地址、凭据和已获取的列表，暂停国内热点刷新。外部网关不受影响。命令行可用 `-Action Start` 启动；`-Action Stop` 默认恢复此前的 NoNo 网关地址，加上 `-KeepEndpoint` 则保留地址。脚本不自行设置开机启动。

## 4. 使用外部 HTTPS 网关

在 Windows 写入 `%APPDATA%\NoNoStandalone\hotspots\gateway.txt`（UTF-8），内容只是一行正式网关 HTTPS 地址，然后重启 NoNo。也可设置启动环境变量 `NONO_HOTSPOTS_GATEWAY`。不要写供应商 Key。

发布方可以在打包前把 `NoNoHotspotsGatewayFile` 环境变量设为只含上述 HTTPS 地址的文件的绝对路径。构建会把这个地址嵌进安装包，用户不需配置。优先顺序为用户的网关文件、启动环境变量、构建内嵌值。未设置时国内榜单会提示未配置，国际新闻和科技榜仍可使用。
