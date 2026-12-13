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

Macro Deck は、Windows、macOS、Linux 向けのオープンソースのマクロパッドです。ワークフローに合わせて自由にカスタマイズできるコントロールサーフェスを作成できます。セットアップをプロファイルとフォルダーで整理し、アクションボタン、スライダー、メディアコントロール、天気表示などのインタラクティブなウィジェットを配置します。

スマートフォン、タブレット、対応ハードウェアから Macro Deck を使い、アプリケーション、サービス、デバイスを 1 か所で操作できます。

<p align="center">
  <img src="../.github/images/setup.webp" alt="モニター、iPad、小型タッチディスプレイに Macro Deck が表示されたデスク。いずれも音楽、時計、天気、音量スライダー、ボタンのある同じデッキを表示しています" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>ウェブサイト</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>ダウンロード</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>ユーザーガイド</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## 対応プラットフォーム

Macro Deck ホストは次のプラットフォームで動作します。

- Windows
- macOS
- Linux

### Debian と Ubuntu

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
Windows、macOS、その他の Linux ディストリビューション向けのパッケージは
[インストールガイド](https://docs.macro-deck.app/guide/installation/)に掲載しています。

## Macro Deck の特長

### 柔軟な設計

複数のプロファイルを作成してフォルダーで整理し、インタラクティブなウィジェットでコントロールサーフェスを組み立てます。ウィジェットには、シンプルなアクションボタンから、スライダー、メディアプレーヤー、天気情報など、より高機能なコントロールや表示まであります。

組み込みの連携を使ってワークフローを自動化し、対応するアプリケーション、サービス、デバイスを操作できます。また、公開されているプラグイン SDK とプロトコルを使って、プラグインで Macro Deck を拡張することもできます。

<p align="center">
  <img src="../.github/images/deck.webp" alt="ボタン、時計、音量スライダー、天気、音楽プレーヤー、CPU 使用率グラフを配置した Macro Deck のデッキエディター" width="900" />
</p>

### Web ベースのアーキテクチャ

Macro Deck は Web ベースのアーキテクチャで構築されています。ブラウザーベースのゲームオーバーレイを含め、ネットワーク上の任意の最新ブラウザーからセットアップを設定・操作できます。

Web クライアントは、ネイティブの Companion アプリをインストールしなくても、そのままマクロパッドとして使用できます。HTTPS を有効にすると PWA としてインストールすることもでき、ネイティブの Companion アプリが提供されていないデバイスの代替手段になります。

ネイティブの Companion アプリと対応ハードウェアは、同じ Macro Deck ホストに接続できます。

### Companion アプリ

Macro Deck Companion アプリは任意です。Web クライアントのネイティブな代替となるアプリで、より高いパフォーマンスと追加機能を備えています。

Companion アプリは、1 回限りのライセンス料で利用できます。購入いただくことが、Macro Deck の継続的な開発への直接の支援になります。

| プラットフォーム | ダウンロード |
| --- | --- |
| Android | [Google Play で手に入れよう](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store からダウンロード](https://apps.apple.com/app/id6810664560) |

### セキュリティを最優先したプラグインエコシステム

公式の Macro Deck ストアで配布されるコンテンツは、公開前に審査されます。プラグイン、アイコンパック、テンプレート、その他の提出コンテンツは、承認される前に、有害となりうる動作、想定外のデータアクセス、その他のセキュリティリスクがないか確認されます。

承認されたパッケージは Macro Deck のインフラストラクチャでホストされ、ストアによって暗号署名されます。Macro Deck はインストール時にこの署名を検証し、プラグインやその他のパッケージが信頼されたストアの配布経路に由来しない場合は、はっきりと警告します。

ストアは開発者が管理するダウンロードに頼らず、審査済みのパッケージそのものを配布するため、承認済みのパッケージを開発者がストアの手続きを再度経ずに密かに差し替えたり変更したりすることはできません。

サードパーティ製プラグインの手動インストールや開発も引き続き可能ですが、信頼されたストアの配布経路以外のパッケージは、ストアが署名したパッケージとはっきり区別できます。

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
