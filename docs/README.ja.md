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
  <b>日本語</b> ·
  <a href="README.ko.md">한국어</a> ·
  <a href="README.nl.md">Nederlands</a> ·
  <a href="README.pl.md">Polski</a> ·
  <a href="README.pt-BR.md">Português (Brasil)</a> ·
  <a href="README.ru.md">Русский</a> ·
  <a href="README.tr.md">Türkçe</a> ·
  <a href="README.uk.md">Українська</a> ·
  <a href="README.zh.md">简体中文</a> ·
  <a href="README.zh-TW.md">繁體中文</a>
</p>

# Macro Deck

[![CI](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/Macro-Deck-App/Macro-Deck)](../LICENSE)
[![OpenSSF Baseline](https://www.bestpractices.dev/projects/15331/baseline)](https://www.bestpractices.dev/projects/15331)
[![Discord Chat](https://badgen.net/discord/online-members/FNndKDN8py)](https://discord.gg/FNndKDN8py)
![Platforms](https://badgen.net/static/platforms/Windows%20%C2%B7%20macOS%20%C2%B7%20Linux)

**スマートフォン、タブレット、Web ブラウザーを、PC のコントロールサーフェスに変えます。**

OBS のシーン切り替え、マイクのミュート、音楽の操作、マクロの実行がワンタップでできます。Windows、macOS、Linux 向けの無料のオープンソースソフトウェアです。アプリは不要で、最新のブラウザーがあれば使えます。

<p align="center">
  ダウンロード:
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">ブラウザーで試す</a> ·
  <a href="https://macro-deck.app/">ウェブサイト</a> ·
  <a href="https://docs.macro-deck.app/guide/">ユーザーガイド</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="モニター、iPad、小型タッチディスプレイに Macro Deck が表示されたデスク。いずれも音楽、時計、天気、音量スライダー、ボタンのある同じデッキを表示しています" width="900" />
</p>

## インストール

操作したいコンピューターに Macro Deck をインストールします。

- **Windows**: インストーラーまたはポータブル ZIP
- **macOS**: Apple シリコン搭載 Mac の macOS 14 以降
- **Linux**: Debian と Ubuntu は APT リポジトリ、その他のディストリビューションは RPM パッケージまたは AppImage

すべてのダウンロードは[インストールガイド](https://docs.macro-deck.app/guide/installation/)にあります。インストール後、スマートフォン、タブレット、またはブラウザーのあるその他のデバイスでデッキを開きます。

<details>
<summary>Debian と Ubuntu に APT でインストールする</summary>

Macro Deck は、64 ビット x86 システム向けに APT リポジトリから入手できます。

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

以降の更新は `sudo apt upgrade` で受け取れます。プレリリース版も受け取るには `Suites: beta` を使用します。

</details>

## Macro Deck の特長

### できること

| 用途 | 例 | 組み込みの連携 |
| --- | --- | --- |
| 配信 | シーンの切り替え、ソースの表示と非表示、音声のミュート、チャットの確認 | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| 音楽と音声 | 再生中の曲の確認、一時停止とスキップ、音量の変更、マイクのミュート | Spotify, YouTube Music Desktop App, Jellyfin, システム, Voicemeeter (Windows) |
| ボイスチャット | マイクのミュート、スピーカーのオフ、ボイスチャンネルへの参加と退出 | Discord |
| スマートホーム | 照明、カバー、サーモスタットの操作、シーンとスクリプトの実行 | Home Assistant |
| PC の操作 | アプリの起動、キー入力、マウスの移動、コマンドの実行、コンピューターのロックとシャットダウン | システム, キーボード, マウス, AutoHotkey (Windows) |
| カレンダーとメール | 今後の予定と未読メールの確認 | Google Calendar, Outlook Calendar, メール (IMAP) |

デッキをプロファイルとフォルダーで整理し、ボタン、スライダー、時計、グラフなどのウィジェットを配置します。Macro Deck ストアのプラグインで連携を追加できます。

<p align="center">
  <img src="../.github/images/deck.webp" alt="ボタン、時計、音量スライダー、天気、音楽プレーヤー、CPU 使用率グラフを配置した Macro Deck のデッキエディター" width="900" />
</p>

### Web クライアント

スマートフォン、タブレット、コンピューターのブラウザーでデッキを開きます。デバイスには何もインストールする必要がなく、同じネットワークに接続するだけです。Web クライアントは、ブラウザーベースのゲームオーバーレイでも動作します。

HTTPS を有効にすると、Web クライアントをアプリ (PWA) としてインストールすることもできます。

### Companion アプリ

Companion アプリは、Android と iOS 向けの任意のネイティブアプリです。買い切りで、購入は Macro Deck の開発の支援になります。

| プラットフォーム | ダウンロード |
| --- | --- |
| Android | [Google Play で手に入れよう](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store からダウンロード](https://apps.apple.com/app/id6810664560) |

### セキュリティを最優先したプラグインエコシステム

Macro Deck ストアのプラグインは、公開前に審査され、ストアによって署名されます。Macro Deck はプラグインのインストール時に署名を検証し、ストア以外から入手した署名のないプラグインをインストールする前に警告します。

## Macro Deck 向けの開発

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck は、プラグインや連携を開発するための公開プラグイン SDK、ツール、ドキュメントを提供しています。

- [開発者向けドキュメント](https://docs.macro-deck.app/)
- [プラグインテンプレート](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [コーディングエージェント向けのエージェントスキル](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [エンジニアリングドキュメント](../engineering/README.md)
- [開発環境のセットアップ](../engineering/development/setup.md)

## コントリビューションとコミュニティ

コントリビューションやフィードバックを歓迎します。変更を提出する前に、[コントリビューションガイドライン](../CONTRIBUTING.md)をお読みください。

- [GitHub issues](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord コミュニティ](https://discord.macro-deck.app/)
- [Macro Deck ウェブサイト](https://macro-deck.app/)

## スター履歴

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="スター履歴チャート" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## ライセンス

Macro Deck は [Apache License 2.0](../LICENSE) の下でライセンスされたオープンソースソフトウェアです。追加の法的通知については [NOTICE](../NOTICE) を、Macro Deck に含まれるサードパーティ製コンポーネントとそのライセンスについては [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) をご覧ください。

## 商標とブランディング

Macro Deck の名称、ロゴ、ブランド素材は Apache License 2.0 の対象外です。これらは Macro Deck プロジェクトにのみ独占的にライセンスされています。フォークやその他の派生製品は、独自の名称とブランディングを使用し、ロゴ、アイコン、その他のブランド素材を置き換える必要があります。[NOTICE](../NOTICE) をご覧ください。

## 謝辞

JetBrains は、Macro Deck の開発に使用するライセンスを提供しています。
