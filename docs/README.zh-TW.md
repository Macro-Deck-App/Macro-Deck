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
  <a href="README.zh.md">简体中文</a> ·
  <b>繁體中文</b>
</p>

# Macro Deck

[![CI](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/Macro-Deck-App/Macro-Deck)](../LICENSE)
[![OpenSSF Baseline](https://www.bestpractices.dev/projects/15331/baseline)](https://www.bestpractices.dev/projects/15331)
[![Discord Chat](https://badgen.net/discord/online-members/FNndKDN8py)](https://discord.gg/FNndKDN8py)
![Platforms](https://badgen.net/static/platforms/Windows%20%C2%B7%20macOS%20%C2%B7%20Linux)

**把手機、平板電腦或網頁瀏覽器變成電腦的控制面板。**

輕點一下即可切換 OBS 場景、將麥克風靜音、控制音樂和執行巨集。免費且開放原始碼，適用於 Windows、macOS 和 Linux。不需安裝應用程式，任何現代瀏覽器都能使用。

<p align="center">
  下載：
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">在瀏覽器中試用</a> ·
  <a href="https://macro-deck.app/">官方網站</a> ·
  <a href="https://docs.macro-deck.app/guide/">使用者指南</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="一張桌子上，螢幕、iPad 和一塊小型觸控螢幕都在執行 Macro Deck，顯示同一個面板，包含音樂、時鐘、天氣、音量滑桿和按鍵" width="900" />
</p>

## 安裝

在要控制的電腦上安裝 Macro Deck：

- **Windows**：安裝程式或可攜式 ZIP
- **macOS**：搭載 Apple 晶片的 Mac，macOS 14 或更新版本
- **Linux**：Debian 和 Ubuntu 使用 APT 套件庫，其他發行版使用 RPM 套件或 AppImage

所有下載項目都在[安裝指南](https://docs.macro-deck.app/guide/installation/)中。安裝後，在手機、平板電腦或其他具備瀏覽器的裝置上開啟面板。

<details>
<summary>在 Debian 和 Ubuntu 上透過 APT 安裝</summary>

Macro Deck 可透過其 APT 套件庫安裝，適用於 64 位元 x86 系統：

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

之後透過 `sudo apt upgrade` 取得更新。使用 `Suites: beta` 還可以接收搶先版本。

</details>

## Macro Deck 的與眾不同之處

### 可以做什麼

| 用途 | 範例 | 內建整合 |
| --- | --- | --- |
| 直播 | 切換場景、顯示或隱藏來源、將音訊靜音、查看聊天室 | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| 音樂和音訊 | 查看正在播放的內容、暫停或跳過、調整音量、將麥克風靜音 | Spotify, YouTube Music Desktop App, Jellyfin, 系統, Voicemeeter (Windows) |
| 語音聊天 | 麥克風靜音、拒聽、加入或離開語音頻道 | Discord |
| 智慧家庭 | 控制燈光、窗簾和恆溫器，執行場景和指令碼 | Home Assistant |
| 電腦控制 | 啟動應用程式、按下按鍵、移動滑鼠、執行命令、鎖定電腦或關機 | 系統, 鍵盤, 滑鼠, AutoHotkey (Windows) |
| 行事曆和電子郵件 | 查看即將到來的行程和未讀郵件 | Google Calendar, Outlook Calendar, 電子郵件 (IMAP) |

以設定檔和資料夾整理面板，再放入按鍵、滑桿、時鐘和圖表等小工具。Macro Deck 商店中的外掛可加入更多整合。

<p align="center">
  <img src="../.github/images/deck.webp" alt="Macro Deck 面板編輯器，包含按鍵、時鐘、音量滑桿、天氣、音樂播放器和 CPU 使用率圖表" width="900" />
</p>

### 網頁用戶端

在手機、平板電腦或電腦的瀏覽器中開啟面板。裝置上不需安裝任何東西，只要處於同一網路即可。網頁用戶端也可在以瀏覽器為基礎的遊戲疊加畫面中使用。

啟用 HTTPS 後，還可以將網頁用戶端安裝為應用程式 (PWA)。

### 配套應用程式

配套應用程式是適用於 Android 和 iOS 的選用原生應用程式。只需購買一次，購買即可支持 Macro Deck 的開發。

| 平台 | 下載 |
| --- | --- |
| Android | [在 Google Play 上取得](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [在 App Store 下載](https://apps.apple.com/app/id6810664560) |

### 安全優先的外掛生態系

Macro Deck 商店中的外掛在上架前會經過審查，並由商店簽署。安裝外掛時，Macro Deck 會驗證簽章；安裝來自其他來源的未簽署外掛之前，會發出警告。

## 為 Macro Deck 開發

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck 提供公開的外掛 SDK、工具和文件，用於建構外掛和整合。

- [開發者文件](https://docs.macro-deck.app/)
- [外掛範本](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [供程式設計代理使用的 Agent 技能](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [工程文件](../engineering/README.md)
- [開發環境設定](../engineering/development/setup.md)

## 貢獻與社群

歡迎貢獻和意見回饋。提交變更前，請先閱讀[貢獻指南](../CONTRIBUTING.md)。

- [GitHub issues](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord 社群](https://discord.macro-deck.app/)
- [Macro Deck 官方網站](https://macro-deck.app/)

## Star 歷史

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Star 歷史圖表" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## 授權條款

Macro Deck 是依據 [Apache License 2.0](../LICENSE) 授權的開放原始碼軟體。其他法律聲明請參閱 [NOTICE](../NOTICE)，Macro Deck 所包含的第三方元件及其授權條款請參閱 [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES)。

## 商標與品牌

Macro Deck 的名稱、標誌和品牌素材不在 Apache License 2.0 的涵蓋範圍內。它們僅專屬授權予 Macro Deck 專案。分支版本和其他衍生產品必須使用自己的名稱和品牌，並替換標誌、圖示和其他品牌素材。請參閱 [NOTICE](../NOTICE)。

## 特別感謝

JetBrains 為 Macro Deck 的開發提供了所使用的授權。
