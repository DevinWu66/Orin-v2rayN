# Orin-v2rayN v1.2.0

[English](README.md) | **简体中文**

> Orin-v2rayN 是基于 v2rayN 打造的简化版现代 Windows 桌面客户端。它采用简洁现代的深色/浅色自适应 WPF 界面，同时保留原有 v2rayN 后端、配置、订阅、路由、系统代理、TUN 与核心功能。

## 界面预览

> 隐私说明：以下展示截图中涉及节点名称、订阅与套餐信息、服务器地址、出口 IP、接入类型及归属地的内容，均已使用马赛克或中性占位标签打码处理。

### 仪表盘

实时查看内核状态、当前节点、实时上传与下载速率、当前出站、出口位置、IP 纯净度评分及订阅概览。

![Orin-v2rayN 仪表盘；节点名称及位置信息已打码](docs/screenshots/dashboard.png)

### 应用内 IP查询

点击左侧导航“IP查询”即可在软件内直接查看 ip.net.coffee，无需跳出到外部浏览器。页面支持深色主题、站内跳转、载入提示、错误提示及重新载入。

![Orin-v2rayN 内嵌 IP查询页面；IP 地址、接入类型及归属地已打码](docs/screenshots/ip-lookup.png)

### 代理节点

卡片式节点管理，支持订阅分组切换、节点搜索、真连接延迟、混合测试、测速与高级操作。点击卡片即可切换节点，右键可编辑、复制、分享、导出、排序或删除节点。

![Orin-v2rayN 代理页；节点名称、服务器地址与订阅名称已打码](docs/screenshots/profiles.png)

### 设置中心

将网络与核心、订阅、添加节点、维护与数据等原有功能按用途分组，保留 v2rayN 的原生命令与窗口。

![Orin-v2rayN 设置中心；左侧节点名称已打码](docs/screenshots/settings.png)

## v1.2.0 更新内容

- **IP查询新增页面刷新按钮**：位于网页右上角主题调色盘按钮左侧，点击即可重新加载当前 IP 网页；刷新时显示旋转反馈，并自动适配网站深色/浅色配色。按钮仅在应用内嵌的 ip.net.coffee 页面注入，不改动远端网站源码。

## v1.1.1 更新内容

- **界面自动跟随系统深浅色**：新版 Orin 界面会读取 Windows 的深色/浅色设置，并在系统切换时实时更新；原版主题设置中手动选择浅色或深色时也会生效。
- **内嵌网页同步主题**：应用内 IP查询使用相同的浅色/深色偏好，不再固定为深色。
- **修复更新后弹出原版界面**：应用内 v2rayN 的更新检查改为指向 `DevinWu66/Orin-v2rayN` 的发行版，并在启动更新器前校验更新包必须包含 Orin-v2rayN 程序；原版 2dust 更新包会被拒绝，避免覆盖自定义界面。
- **界面截图保持原样**：展示截图无需重新制作。

## v1.1.0 更新内容

- **新增应用内 IP查询**：位于左侧导航“设置”下方，使用 WebView2 内嵌加载 [ip.net.coffee](https://ip.net.coffee/)，支持应用内浏览、重新载入与错误恢复。
- **仪表盘新增出口信息**：在“当前出站”下方展示“当前IP”（国旗与中文位置）以及“IP评分”（网站原始信任分数与等级文案）。
- **自动刷新**：启动应用、切换节点、启停内核及每 45 秒自动更新出口信息；内核停止时改为显示直连出口。
- **界面视觉统一**：统一左右留白、卡片圆角与内边距，固定标签列宽，对齐文字基线轴；优化播放三角、星星、下载箭头等图标的视觉重心。
- **精简界面文案**：移除各页面标题下方的说明小字，以及设置页各分组卡片内的冗余说明。
- **完整保留原有功能**：包括内核启停、系统代理、TUN、路由模式、节点与订阅管理、测速、托盘菜单及经典高级节点管理界面。

## 主要特性

- 简洁的深色/浅色自适应 WPF 界面：侧栏导航、仪表盘、节点卡片与设置中心。
- 内核启停独立于系统代理与 TUN 状态，实时显示上传/下载速度与节点延迟。
- 代理页支持订阅分组、节点搜索、卡片式选择、延迟与测速，以及经典高级视图。
- 托盘图标随系统代理状态变色，提供完整深色右键菜单：系统代理模式、路由模式、TUN、切换节点、重载配置、更新订阅等。
- 支持深色提示浮层及高分辨率应用图标。

## 下载与安装

前往 [GitHub Releases](https://github.com/DevinWu66/Orin-v2rayN/releases/latest) 下载最新版本。

最新发行版文件名：`Orin-v2rayN-v1.2.0-win-x64.zip`

1. 解压压缩包。
2. 保持 `bin` 目录与 `v2rayN.exe` 位于同一目录。
3. 运行 `v2rayN.exe`。首次运行会在程序目录下创建 `guiConfigs` 保存配置。
4. 校验文件完整性：下载发行版中的 `SHA256SUMS.txt`，核对压缩包的 SHA-256。

v1.2.0 压缩包 SHA-256：

```text
e610fdfb55403830c881f476bb0b43a6416d9144469996b6cad82d242619f12b  Orin-v2rayN-v1.2.0-win-x64.zip
```

> 应用内 IP查询页面依赖 Microsoft Edge WebView2 Runtime；Windows 11 及较新的 Windows 10 已预装。其余后端核心与 .NET 运行时已包含在自包含发行版中。

## 从源码构建

构建环境：Windows x64、.NET 10 SDK。

```powershell
git submodule update --init --recursive
dotnet restore v2rayN/v2rayN.sln
dotnet build v2rayN/v2rayN/v2rayN.csproj -c Release
```

发布自包含单文件版本：

```powershell
dotnet publish v2rayN/v2rayN/v2rayN.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=false -p:DebugType=none -o release/publish
```

发布产物 `v2rayN.exe` 是 Windows 桌面程序。发行压缩包中的 `bin` 目录包含配套的 v2rayN 运行时核心，并须与可执行文件保持相对位置。

## 界面截图打码说明

文档截图中的以下信息已做隐私处理：

- 仪表盘当前节点名称、当前 IP 的国旗与归属地、订阅与套餐名称、节点预览名称、侧栏当前节点名称。
- 代理页订阅名称、所有可见节点名称及服务器域名。
- 设置页侧栏当前节点名称。
- IP查询页公网 IPv4 地址、地理位置、接入类型及分流出口地址。

截图中的其余运营商、软件名、协议名与通用按钮文案仅为界面展示。

## 致谢与许可证

- 基于 [2dust/v2rayN](https://github.com/2dust/v2rayN) 的 v2rayN 7.25.6 代码库重新设计前端，遵循 **GPL-3.0** 许可证。
- 感谢 v2rayN、Xray-core、sing-box、mihomo 等开源项目及其贡献者。
- 英文文档见 [README.md](README.md)；上游 v2rayN 的完整说明、平台支持及文档请参阅其原始 [Wiki](https://github.com/2dust/v2rayN/wiki)。
