<p align="center">
  <img src="https://assets.macro-deck.app/branding/Macro%20Deck%20Icon.svg" alt="Macro Deck" width="180" />
</p>

<p align="center">
  <a href="../README.md">English</a> ·
  <a href="README.ar.md">العربية</a> ·
  <a href="README.cs.md">Čeština</a> ·
  <a href="README.de.md">Deutsch</a> ·
  <a href="README.es.md">Español</a> ·
  <a href="README.fr.md">Français</a> ·
  <a href="README.hi.md">हिन्दी</a> ·
  <a href="README.id.md">Bahasa Indonesia</a> ·
  <a href="README.it.md">Italiano</a> ·
  <a href="README.ja.md">日本語</a> ·
  <a href="README.ko.md">한국어</a> ·
  <a href="README.nl.md">Nederlands</a> ·
  <a href="README.pl.md">Polski</a> ·
  <a href="README.pt-BR.md">Português (Brasil)</a> ·
  <a href="README.ru.md">Русский</a> ·
  <a href="README.tr.md">Türkçe</a> ·
  <a href="README.uk.md">Українська</a> ·
  <b>简体中文</b> ·
  <a href="README.zh-TW.md">繁體中文</a>
</p>

# Macro Deck

[![CI](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/Macro-Deck-App/Macro-Deck)](../LICENSE)
[![OpenSSF Baseline](https://www.bestpractices.dev/projects/15331/baseline)](https://www.bestpractices.dev/projects/15331)
[![Discord Chat](https://badgen.net/discord/online-members/FNndKDN8py)](https://discord.gg/FNndKDN8py)
![Platforms](https://badgen.net/static/platforms/Windows%20%C2%B7%20macOS%20%C2%B7%20Linux)

**把手机、平板电脑或网页浏览器变成电脑的控制面板。**

轻点一下即可切换 OBS 场景、将麦克风静音、控制音乐和运行宏。免费开源，适用于 Windows、macOS 和 Linux。无需安装应用，任何现代浏览器都能使用。

<p align="center">
  下载：
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">在浏览器中试用</a> ·
  <a href="https://macro-deck.app/">官网</a> ·
  <a href="https://docs.macro-deck.app/guide/">用户指南</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="一张桌子上，显示器、iPad 和一块小型触摸屏都在运行 Macro Deck，显示同一个面板，包含音乐、时钟、天气、音量滑块和按键" width="900" />
</p>

## 安装

在要控制的电脑上安装 Macro Deck：

- **Windows**：安装程序或便携版 ZIP
- **macOS**：搭载 Apple 芯片的 Mac，macOS 14 或更高版本
- **Linux**：Debian 和 Ubuntu 使用 APT 软件源，其他发行版使用 RPM 软件包或 AppImage

所有下载都在[安装指南](https://docs.macro-deck.app/guide/installation/)中。安装后，在手机、平板电脑或其他带浏览器的设备上打开面板。

<details>
<summary>在 Debian 和 Ubuntu 上通过 APT 安装</summary>

Macro Deck 可通过其 APT 软件源安装，适用于 64 位 x86 系统：

```bash
sudo install -d -m 0755 /etc/apt/keyrings
sudo curl -fsSLo /etc/apt/keyrings/macro-deck.asc https://packages.macro-deck.app/gpg.asc
sudo tee /etc/apt/sources.list.d/macro-deck.sources > /dev/null <<'EOF'
Types: deb
URIs: https://packages.macro-deck.app
Suites: stable
Components: main
Architectures: amd64
Signed-By: /etc/apt/keyrings/macro-deck.asc
EOF
sudo apt update
sudo apt install macro-deck
```

之后通过 `sudo apt upgrade` 获取更新。使用 `Suites: beta` 还可以接收预发布版本。

</details>

## Macro Deck 的与众不同之处

### 可以做什么

| 用途 | 示例 | 内置集成 |
| --- | --- | --- |
| 直播 | 切换场景、显示或隐藏来源、将音频静音、查看聊天 | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| 音乐和音频 | 查看正在播放的内容、暂停或跳过、调节音量、将麦克风静音 | Spotify, YouTube Music Desktop App, Jellyfin, 系统, Voicemeeter (Windows) |
| 语音聊天 | 麦克风静音、拒听、加入或离开语音频道 | Discord |
| 智能家居 | 控制灯光、窗帘和恒温器，运行场景和脚本 | Home Assistant |
| 电脑控制 | 启动应用、按下按键、移动鼠标、运行命令、锁定电脑或关机 | 系统, 键盘, 鼠标, AutoHotkey (Windows) |
| 日历和电子邮件 | 查看即将到来的日程和未读邮件 | Google Calendar, Outlook Calendar, 电子邮件 (IMAP) |

用配置文件和文件夹组织面板，再放入按键、滑块、时钟和图表等组件。Macro Deck 商店中的插件可添加更多集成。

<p align="center">
  <img src="../.github/images/deck.webp" alt="Macro Deck 面板编辑器，包含按键、时钟、音量滑块、天气、音乐播放器和 CPU 使用率图表" width="900" />
</p>

### 网页客户端

在手机、平板电脑或电脑的浏览器中打开面板。设备上无需安装任何东西，只需处于同一网络。网页客户端也可在基于浏览器的游戏叠加层中使用。

启用 HTTPS 后，还可以将网页客户端安装为应用 (PWA)。

### Companion 应用

Companion 应用是适用于 Android 和 iOS 的可选原生应用。只需一次性购买，购买即可支持 Macro Deck 的开发。

| 平台 | 下载 |
| --- | --- |
| Android | [在 Google Play 上获取](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [在 App Store 下载](https://apps.apple.com/app/id6810664560) |

### 安全优先的插件生态

Macro Deck 商店中的插件在发布前会经过审核，并由商店签名。安装插件时，Macro Deck 会验证签名；安装来自其他来源的未签名插件之前，会发出警告。

## 为 Macro Deck 开发

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck 提供公开的插件 SDK、工具和文档，用于构建插件和集成。

- [开发者文档](https://docs.macro-deck.app/)
- [插件模板](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [面向编程智能体的 Agent 技能](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [工程文档](../engineering/README.md)
- [开发环境设置](../engineering/development/setup.md)

## 贡献与社区

欢迎贡献和反馈。提交更改前，请阅读[贡献指南](../CONTRIBUTING.md)。

- [GitHub issues](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord 社区](https://discord.macro-deck.app/)
- [Macro Deck 官网](https://macro-deck.app/)

## Star 历史

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Star 历史图表" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## 许可证

Macro Deck 是依据 [Apache License 2.0](../LICENSE) 授权的开源软件。其他法律声明请参阅 [NOTICE](../NOTICE)，Macro Deck 所包含的第三方组件及其许可证请参阅 [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES)。

## 商标与品牌

Macro Deck 的名称、标志和品牌素材不在 Apache License 2.0 的涵盖范围内。它们仅授权给 Macro Deck 项目独家使用。复刻版本和其他衍生产品必须使用自己的名称和品牌，并替换标志、图标和其他品牌素材。请参阅 [NOTICE](../NOTICE)。

## 特别鸣谢

JetBrains 为 Macro Deck 的开发提供了所用的许可证。
