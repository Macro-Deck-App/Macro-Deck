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

Macro Deck 是適用於 Windows、macOS 和 Linux 的開放原始碼巨集鍵盤，可為各種工作流程建立完全可自訂的控制面板。以設定檔和資料夾整理整個配置，再於其中放入互動式小工具，例如動作按鍵、滑桿、媒體控制、天氣顯示等。

透過手機、平板電腦或相容硬體使用 Macro Deck，在同一處控制應用程式、服務和裝置。

<p align="center">
  <img src="../.github/images/setup.webp" alt="一張桌子上，螢幕、iPad 和一塊小型觸控螢幕都在執行 Macro Deck，顯示同一個面板，包含音樂、時鐘、天氣、音量滑桿和按鍵" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>官方網站</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>下載</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>使用者指南</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## 平台

Macro Deck 主機可在以下平台執行：

- Windows
- macOS
- Linux

### Debian 和 Ubuntu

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
適用於 Windows、macOS 和其他 Linux 發行版的套件列於
[安裝指南](https://docs.macro-deck.app/guide/installation/)中。

## Macro Deck 的與眾不同之處

### 靈活的設計

建立多個設定檔，以資料夾加以整理，並用互動式小工具打造控制面板。小工具可以是簡單的動作按鍵，也可以是更豐富的控制項和顯示，例如滑桿、媒體播放器、天氣資訊等。

透過內建整合將工作流程自動化，並控制支援的應用程式、服務和裝置；也可以運用公開的外掛 SDK 和協定，以外掛擴充 Macro Deck。

<p align="center">
  <img src="../.github/images/deck.webp" alt="Macro Deck 面板編輯器，包含按鍵、時鐘、音量滑桿、天氣、音樂播放器和 CPU 使用率圖表" width="900" />
</p>

### 以網頁為基礎的架構

Macro Deck 以網頁架構為基礎打造。可在同一網路中的任何現代瀏覽器上設定和控制整個配置，包括以瀏覽器為基礎的遊戲疊加畫面。

網頁用戶端不必安裝原生配套應用程式，即可直接當作巨集鍵盤使用。啟用 HTTPS 後，還可以將其安裝為 PWA，為沒有原生配套應用程式的裝置提供替代方案。

原生配套應用程式和相容硬體可以連線到同一個 Macro Deck 主機。

### 配套應用程式

Macro Deck 配套應用程式為選用項目。它是網頁用戶端的原生替代方案，效能更好，並提供更多功能。

配套應用程式需支付一次性授權費用。購買即可直接支持 Macro Deck 的持續開發。

| 平台 | 下載 |
| --- | --- |
| Android | [在 Google Play 上取得](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [在 App Store 下載](https://apps.apple.com/app/id6810664560) |

### 安全優先的外掛生態系

透過官方 Macro Deck 商店發布的內容在上架前都會經過審查。外掛、圖示包、範本和其他提交的內容在獲准前，都會檢查是否有潛在的有害行為、非預期的資料存取和其他安全風險。

核准的套件託管於 Macro Deck 的基礎設施上，並由商店進行加密簽署。Macro Deck 在安裝時會驗證此簽章；若外掛或其他套件並非來自受信任的商店發布管道，會明確發出警告。

由於商店發布的是經過審查的套件本身，而不仰賴開發者控制的下載來源，因此開發者無法在未重新經過商店流程的情況下，悄悄替換或修改已核准的套件。

仍然可以手動安裝和開發第三方外掛，但受信任的商店發布管道以外的套件，可與經商店簽署的套件明確區分。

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
