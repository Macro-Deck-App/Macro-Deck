<p align="center">
  <img src="https://assets.macro-deck.app/branding/Macro%20Deck%20Icon.svg" alt="Macro Deck" width="180" />
</p>

<p align="center">
  <b>English</b> ·
  <a href="docs/README.ar.md">العربية</a> ·
  <a href="docs/README.cs.md">Čeština</a> ·
  <a href="docs/README.de.md">Deutsch</a> ·
  <a href="docs/README.es.md">Español</a> ·
  <a href="docs/README.fr.md">Français</a> ·
  <a href="docs/README.hi.md">हिन्दी</a> ·
  <a href="docs/README.id.md">Bahasa Indonesia</a> ·
  <a href="docs/README.it.md">Italiano</a> ·
  <a href="docs/README.ja.md">日本語</a> ·
  <a href="docs/README.ko.md">한국어</a> ·
  <a href="docs/README.nl.md">Nederlands</a> ·
  <a href="docs/README.pl.md">Polski</a> ·
  <a href="docs/README.pt-BR.md">Português (Brasil)</a> ·
  <a href="docs/README.ru.md">Русский</a> ·
  <a href="docs/README.tr.md">Türkçe</a> ·
  <a href="docs/README.uk.md">Українська</a> ·
  <a href="docs/README.zh.md">简体中文</a> ·
  <a href="docs/README.zh-TW.md">繁體中文</a>
</p>

# Macro Deck

[![CI](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/Macro-Deck-App/Macro-Deck)](LICENSE)
[![OpenSSF Baseline](https://www.bestpractices.dev/projects/15331/baseline)](https://www.bestpractices.dev/projects/15331)
[![Discord Chat](https://badgen.net/discord/online-members/FNndKDN8py)](https://discord.gg/FNndKDN8py)
![Platforms](https://badgen.net/static/platforms/Windows%20%C2%B7%20macOS%20%C2%B7%20Linux)

**Turn a phone, tablet, or web browser into a control surface for your PC.**

Switch OBS scenes, mute your mic, control your music and run macros with one tap.
Free and open source for Windows, macOS and Linux. No app required, any modern
browser works.

<p align="center">
  Download for
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Try it in your browser</a> ·
  <a href="https://macro-deck.app/">Website</a> ·
  <a href="https://docs.macro-deck.app/guide/">User guide</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src=".github/images/setup.webp" alt="A desk with Macro Deck on the monitor, an iPad and a small touch display, all showing the same deck with music, the clock, the weather, a volume slider and buttons" width="900" />
</p>

## Install

Install Macro Deck on the computer you want to control:

- **Windows**: installer or portable ZIP
- **macOS**: macOS 14 or later on an Apple silicon Mac
- **Linux**: APT repository for Debian and Ubuntu, RPM package or AppImage for other distributions

The [installation guide](https://docs.macro-deck.app/guide/installation/) has all downloads. Then open the
deck on your phone, tablet or any other device with a browser.

<details>
<summary>Install on Debian and Ubuntu with APT</summary>

Macro Deck is available from its APT repository for 64-bit x86 systems:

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

Updates then arrive with `sudo apt upgrade`. Use `Suites: beta` to receive prereleases as well.

</details>

## What makes Macro Deck different

### What you can do

| Use case | Examples | Built-in integrations |
| --- | --- | --- |
| Streaming | Switch scenes, show or hide sources, mute audio, follow your chat | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Music and audio | See what is playing, pause or skip, change the volume, mute your mic | Spotify, YouTube Music Desktop App, Jellyfin, System, Voicemeeter (Windows) |
| Voice chat | Mute, deafen, join or leave a voice channel | Discord |
| Smart home | Control lights, covers and thermostats, run scenes and scripts | Home Assistant |
| PC control | Launch apps, press keys, move the mouse, run commands, lock or shut down the computer | System, Keyboard, Mouse, AutoHotkey (Windows) |
| Calendar and email | See upcoming events and unread email | Google Calendar, Outlook Calendar, Email (IMAP) |

Arrange your deck in profiles and folders, and fill them with widgets such as buttons, sliders, clocks and
graphs. Plugins from the Macro Deck Store add more integrations.

<p align="center">
  <img src=".github/images/deck.webp" alt="The Macro Deck deck editor with buttons, a clock, a volume slider, the weather, a music player and a CPU usage graph" width="900" />
</p>

### Web Client

Open your deck in a browser on your phone, tablet or computer. There is nothing to install on the device, it
only has to be on the same network. The Web Client also works in browser-based game overlays.

With HTTPS enabled, you can also install the Web Client as an app (PWA).

### Companion App

The Companion App is an optional native app for Android and iOS. It is a one-time purchase and supports the
development of Macro Deck.

| Platform | Download |
| --- | --- |
| Android | [Get it on Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Download on the App Store](https://apps.apple.com/app/id6810664560) |

### Security-first plugin ecosystem

Plugins in the Macro Deck Store are reviewed before they are published, and signed by the Store. Macro Deck
verifies the signature when you install a plugin, and warns you before it installs an unsigned one from
elsewhere.

## Developing for Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck provides a public plugin SDK, tooling and documentation for building plugins and integrations.

- [Developer documentation](https://docs.macro-deck.app/)
- [Plugin template](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Agent skills for coding agents](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Engineering documentation](engineering/README.md)
- [Development setup](engineering/development/setup.md)

## Contributing and community

Contributions and feedback are welcome. Please read the [contribution guidelines](CONTRIBUTING.md) before submitting changes.

- [GitHub issues](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord community](https://discord.macro-deck.app/)
- [Macro Deck website](https://macro-deck.app/)

## Star History

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Star History Chart" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## License

Macro Deck is open-source software licensed under the [Apache License 2.0](LICENSE). See [NOTICE](NOTICE) for additional legal notices and [THIRD-PARTY-NOTICES](THIRD-PARTY-NOTICES) for the third-party components Macro Deck includes and their licenses.

## Trademarks and branding

The Macro Deck name, logo and branding assets are not covered by the Apache License 2.0. They are licensed
exclusively to the Macro Deck project. Forks and other derived products must use their own name and branding
and replace the logo, icons and other branding assets. See [NOTICE](NOTICE).

## Special thanks

JetBrains provides licenses used for Macro Deck development.
