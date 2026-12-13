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

Macro Deck 是一款适用于 Windows、macOS 和 Linux 的开源宏键盘，可为各种工作流程创建完全可自定义的控制面板。用配置文件和文件夹组织整个设置，再在其中放入交互式组件，例如动作按键、滑块、媒体控制、天气显示等。

通过手机、平板电脑或兼容硬件使用 Macro Deck，在一处控制应用程序、服务和设备。

<p align="center">
  <img src="../.github/images/setup.webp" alt="一张桌子上，显示器、iPad 和一块小型触摸屏都在运行 Macro Deck，显示同一个面板，包含音乐、时钟、天气、音量滑块和按键" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>官网</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>下载</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>用户指南</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## 平台

Macro Deck 主机可在以下平台运行：

- Windows
- macOS
- Linux

### Debian 和 Ubuntu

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
适用于 Windows、macOS 和其他 Linux 发行版的软件包列在
[安装指南](https://docs.macro-deck.app/guide/installation/)中。

## Macro Deck 的与众不同之处

### 灵活的设计

创建多个配置文件，用文件夹进行组织，并用交互式组件搭建控制面板。组件可以是简单的动作按键，也可以是更丰富的控件和显示，例如滑块、媒体播放器、天气信息等。

通过内置集成实现工作流程自动化，并控制受支持的应用程序、服务和设备；也可以借助公开的插件 SDK 和协议，用插件扩展 Macro Deck。

<p align="center">
  <img src="../.github/images/deck.webp" alt="Macro Deck 面板编辑器，包含按键、时钟、音量滑块、天气、音乐播放器和 CPU 使用率图表" width="900" />
</p>

### 基于 Web 的架构

Macro Deck 基于 Web 架构构建。可在同一网络中的任何现代浏览器上配置和控制整个设置，包括基于浏览器的游戏叠加层。

网页客户端无需安装原生 Companion 应用即可直接用作宏键盘。启用 HTTPS 后，还可以将其安装为 PWA，为没有原生 Companion 应用的设备提供替代方案。

原生 Companion 应用和兼容硬件可以连接到同一个 Macro Deck 主机。

### Companion 应用

Macro Deck Companion 应用是可选的。它是网页客户端的原生替代方案，性能更好，并提供更多功能。

Companion 应用需支付一次性许可费用。购买即可直接支持 Macro Deck 的持续开发。

| 平台 | 下载 |
| --- | --- |
| Android | [在 Google Play 上获取](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [在 App Store 下载](https://apps.apple.com/app/id6810664560) |

### 安全优先的插件生态

通过官方 Macro Deck 商店分发的内容在发布前都会经过审核。插件、图标包、模板和其他提交的内容在获得批准前，都会检查是否存在潜在有害行为、意外的数据访问和其他安全风险。

获批的软件包托管在 Macro Deck 的基础设施上，并由商店进行加密签名。Macro Deck 在安装时会验证该签名；如果插件或其他软件包并非来自受信任的商店分发渠道，会明确发出警告。

由于商店分发的是经过审核的软件包本身，而不依赖开发者控制的下载地址，因此开发者无法在不重新经过商店流程的情况下悄悄替换或修改已获批的软件包。

仍然可以手动安装和开发第三方插件，但受信任的商店分发渠道之外的软件包与经商店签名的软件包可以明确区分。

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
