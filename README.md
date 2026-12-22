# Orin-v2rayN v1.3.0

**English** | [简体中文](README.zh-CN.md)

> Orin-v2rayN is a simplified, modern desktop frontend for v2rayN with a clean adaptive dark/light UI, while keeping the original v2rayN backend, configuration, subscription, routing and core functionality.

## Screenshots

> Privacy note: node names, subscription/provider details, server addresses, exit IPs and geolocation shown in these documentation screenshots have been mosaicked or replaced with neutral privacy labels.

### Dashboard

![Orin-v2rayN dashboard with live IP purity score; node and location details are redacted](docs/screenshots/dashboard.png)

### Embedded IP lookup

![Orin-v2rayN embedded IP查询 page; IP addresses, access type and location are redacted](docs/screenshots/ip-lookup.png)

### Proxy · node cards

![Orin-v2rayN proxy page; node titles, server addresses and subscription name are mosaicked](docs/screenshots/profiles.png)

### Settings

![Orin-v2rayN settings hub with grouped controls; the sidebar node name is mosaicked](docs/screenshots/settings.png)

## What's new in v1.3.0

- **Redesigned modern UI** while retaining original charcoal + warm-orange dark identity and the bright power button in both running and stopped states. Light mode keeps the airy daylight palette.
- **Animated aurora backdrop**: cached blue/cyan radial light textures drift across the entire window on smooth opposing paths. Runs around 24 fps only while the window is active and visible; pauses when hidden or deactivated. Hardware rendering is used for the modern UI.
- **Fluid interactions**:
  - Pointer-reactive subtle card tilt with spring return and a faint cool-white radial reflection.
  - High-damping capsule-to-panel morph for the routing selector.
  - Single-layer shared-element card → node detail bottom-sheet transition with staged content reveal.
  - Draggable bottom sheet with rubber-band damping, velocity projection, spring snap anchors and dismiss gesture.
  - Button press compression to 0.96 with inner shading and damped overshoot on release.
- **SpringCascade list entrance**: first visible wave (up to 18 children) is pre-hidden before paint and fades/slides upward once with staggered delay. No initial flash or repeated fade.
- **Live latency sync**: dashboard “当前延迟” follows the running node's live delay value; real-connection tests started from the proxy page update the dashboard immediately.
- Optional rotating conic borders / breathing card backlight from an earlier prototype were removed by design.
- Removed bottom-sheet instructional hint and avoided aggressive memory-tuning experiments; retained efficient hardware rendering and low-frequency ambient animation.

## What's new in v1.2.0

- Added a refresh button beside the theme palette in the embedded ip.net.coffee view. It reloads the current web page, shows a brief rotating refresh indicator, matches the site's light/dark colors and stays available on supported ip.net.coffee subpages.

## What's new in v1.1.1

- The modern Orin interface now follows Windows dark/light mode automatically and switches live while running. Explicit Light/Dark choices in the original theme settings are honoured too.
- The embedded IP查询 view follows the same theme instead of being forced to dark.
- The in-app update check for v2rayN now targets `DevinWu66/Orin-v2rayN` releases and verifies the downloaded package is an Orin build before launching the updater. Upstream 2dust packages are rejected, preventing the stock interface from replacing Orin.
- No change to the documentation screenshots.

## What's new in v1.1.0

- Added an in-app **IP查询** page under Settings, powered by an embedded WebView2 view of [ip.net.coffee](https://ip.net.coffee/). Site links stay inside the app.
- Dashboard now shows the current exit IP location with its flag and a live IP purity score from ip.net.coffee, refreshed on startup, node switches, core restarts and a 45-second timer. When the core is stopped, it reports the direct-network IP.
- Refreshed the shared dark theme: consistent page margins and card spacing, aligned label columns, clearer type hierarchy and optically tuned vector icons.
- Simplified page headers by removing explanatory subtitle copy.

## Highlights

- Rebuilt WPF main shell with sidebar navigation, dashboard, node cards and a grouped settings hub.
- Dashboard with real kernel start/stop control, independent system proxy and TUN states, realtime upload/download speed and live node latency.
- Proxy page with searchable subscription chips, card-based node selection, latency/speed testing and classic advanced view.
- Tray icon with color reflecting system-proxy state and full dark context menu (proxy modes, routing, TUN, node switching, reload, subscription update and more).
- Automatic dark tooltip/toast handling and high-resolution application icon.

## Build

Requirements: Windows x64, .NET 10 SDK, and the Microsoft Edge WebView2 Runtime (preinstalled on Windows 11 and current Windows 10).

    git submodule update --init --recursive
    dotnet restore v2rayN/v2rayN.sln
    dotnet build v2rayN/v2rayN/v2rayN.csproj -c Release

Self-contained single-file publish:

    dotnet publish v2rayN/v2rayN/v2rayN.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:PublishReadyToRun=false -p:DebugType=none -o release/publish

The published v2rayN.exe is a Windows desktop application. Runtime cores are bundled under the bin directory in the release package, matching the upstream v2rayN layout.

## Credits

Based on [2dust/v2rayN](https://github.com/2dust/v2rayN) (GPL-3.0). Orin-v2rayN contains a redesigned WPF frontend based on the v2rayN 7.25.6 codebase.

---

# v2rayN

### A GUI client for Windows, Linux and macOS. Support [Xray](https://github.com/XTLS/Xray-core) and [sing-box](https://github.com/SagerNet/sing-box) and [others](https://github.com/2dust/v2rayN/wiki/List-of-supported-cores)

[![CodeFactor](https://www.codefactor.io/repository/github/2dust/v2rayn/badge)](https://www.codefactor.io/repository/github/2dust/v2rayn)
[![Release](https://img.shields.io/github/v/release/2dust/v2rayN?logo=github&label=Release)](https://github.com/2dust/v2rayN/releases)
[![Downloads](https://img.shields.io/github/downloads/2dust/v2rayN/latest/total?logo=github&label=Downloads)](https://github.com/2dust/v2rayN/releases)
[![Telegram](https://img.shields.io/badge/Telegram-Chat-26A5E4?logo=telegram)](https://t.me/v2rayn)
 
[![Windows](https://img.shields.io/badge/Windows-supported-0078D6?logo=windows)](https://github.com/2dust/v2rayN) 
[![Linux](https://img.shields.io/badge/Linux-supported-FCC624?logo=linux&logoColor=000)](https://github.com/2dust/v2rayN) 
[![macOS](https://img.shields.io/badge/macOS-supported-000000?logo=apple)](https://github.com/2dust/v2rayN) 
[![GPG Signed](https://img.shields.io/badge/GPG-signed-4B32C3?logo=gnuprivacyguard)](https://github.com/2dust/v2rayN)


---

## Download / 下载

Download the latest release here:

在这里下载最新版本：

[https://github.com/2dust/v2rayN/releases](https://github.com/2dust/v2rayN/releases)


> [!TIP]
> v2rayN is the desktop version. For the mobile version, please visit the v2rayNG \
> v2rayN 是电脑版，手机版请访问 v2rayNG
>
> https://github.com/2dust/v2rayNG

---

## Documentation / 使用文档

Read the Wiki for usage guides and configuration details.

请阅读 Wiki 获取使用说明和配置教程。

[https://github.com/2dust/v2rayN/wiki](https://github.com/2dust/v2rayN/wiki)

---

## Supported Platforms / 支持平台

| Platform / 平台 | x64 | x86 | arm64 | riscv64 | loong64 |
| --- | --- | --- | --- | --- | --- |
| Windows | ✅ | ✅ | ✅ | - | - |
| Linux | ✅ | - | ✅ | ✅ | ✅ |
| macOS | ✅ | - | ✅ | - | - |

Minimum OS requirements: [Release files introduction](https://github.com/2dust/v2rayN/wiki/Release-files-introduction) / 最低系统要求：[发布文件介绍](https://github.com/2dust/v2rayN/wiki/Release-files-introduction)

---

## GPG Verification / GPG 签名校验

Release files are signed with GPG to verify authenticity and integrity, helping prevent mirror, ISP, or CDN hijacking.

发布文件已使用 GPG 签名，可用于校验文件真实性与完整性，预防镜像站、运营商或 CDN 劫持。

### Fingerprint / 公钥指纹

```text
7694 5E9F 3E9A 168F 8070 F195 805D 661C
134D FAF6 8903 C199 463C 31E5 AE90 3AE0
```

---

## Community / 社区

Telegram Group / Telegram 群组：

[https://t.me/v2rayN](https://t.me/v2rayN)

Telegram Channel / Telegram 频道：

[https://t.me/github_2dust](https://t.me/github_2dust)
