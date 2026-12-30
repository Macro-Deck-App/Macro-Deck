<p align="center">
  <img src="https://assets.macro-deck.app/branding/Macro%20Deck%20Icon.svg" alt="Macro Deck" width="180" />
</p>

<p align="center">
  <a href="../README.md">English</a> ·
  <a href="README.ar.md">العربية</a> ·
  <a href="README.cs.md">Čeština</a> ·
  <b>Deutsch</b> ·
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
  <a href="README.zh-TW.md">繁體中文</a>
</p>

# Macro Deck

[![CI](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/Macro-Deck-App/Macro-Deck)](../LICENSE)
[![OpenSSF Baseline](https://www.bestpractices.dev/projects/15331/baseline)](https://www.bestpractices.dev/projects/15331)
[![Discord Chat](https://badgen.net/discord/online-members/FNndKDN8py)](https://discord.gg/FNndKDN8py)
![Platforms](https://badgen.net/static/platforms/Windows%20%C2%B7%20macOS%20%C2%B7%20Linux)

**Verwandle dein Smartphone, dein Tablet oder deinen Webbrowser in eine Steuerzentrale für deinen PC.**

Wechsle OBS-Szenen, schalte dein Mikrofon stumm, steuere deine Musik und führe Makros mit einem Tippen aus. Kostenlos und Open Source für Windows, macOS und Linux. Keine App nötig, jeder moderne Browser funktioniert.

<p align="center">
  Download für
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Im Browser ausprobieren</a> ·
  <a href="https://macro-deck.app/">Website</a> ·
  <a href="https://docs.macro-deck.app/guide/">Benutzerhandbuch</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Ein Schreibtisch mit Macro Deck auf dem Monitor, einem iPad und einem kleinen Touchdisplay, die alle dasselbe Deck mit Musik, Uhr, Wetter, einem Lautstärkeregler und Tasten zeigen" width="900" />
</p>

## Installation

Installiere Macro Deck auf dem Computer, den du steuern möchtest:

- **Windows**: Installationsprogramm oder portable ZIP-Datei
- **macOS**: macOS 14 oder neuer auf einem Mac mit Apple-Chip
- **Linux**: APT-Repository für Debian und Ubuntu, RPM-Paket oder AppImage für andere Distributionen

Alle Downloads findest du in der [Installationsanleitung](https://docs.macro-deck.app/guide/installation/). Öffne danach das Deck auf deinem Smartphone, Tablet oder einem anderen Gerät mit Browser.

<details>
<summary>Installation unter Debian und Ubuntu mit APT</summary>

Macro Deck ist über sein APT-Repository für 64-Bit-x86-Systeme erhältlich:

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

Updates kommen danach mit `sudo apt upgrade`. Mit `Suites: beta` erhältst du zusätzlich Vorabversionen.

</details>

## Was Macro Deck besonders macht

### Was du damit machen kannst

| Einsatzbereich | Beispiele | Eingebaute Integrationen |
| --- | --- | --- |
| Streaming | Szenen wechseln, Quellen ein- oder ausblenden, Audio stummschalten, den Chat verfolgen | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Musik und Audio | Sehen, was gerade läuft, pausieren oder überspringen, Lautstärke ändern, Mikrofon stummschalten | Spotify, YouTube Music Desktop App, Jellyfin, System, Voicemeeter (Windows) |
| Sprachchat | Mikrofon oder Ton stummschalten, einem Sprachkanal beitreten oder ihn verlassen | Discord |
| Smart Home | Lampen, Rollläden und Thermostate steuern, Szenen und Skripte ausführen | Home Assistant |
| PC-Steuerung | Apps starten, Tasten drücken, die Maus bewegen, Befehle ausführen, den Computer sperren oder herunterfahren | System, Tastatur, Maus, AutoHotkey (Windows) |
| Kalender und E-Mail | Anstehende Termine und ungelesene E-Mails sehen | Google Calendar, Outlook Calendar, E-Mail (IMAP) |

Ordne dein Deck in Profilen und Ordnern und fülle sie mit Widgets wie Tasten, Schiebereglern, Uhren und Diagrammen. Plugins aus dem Macro Deck Store bringen weitere Integrationen mit.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Der Deck-Editor von Macro Deck mit Tasten, einer Uhr, einem Lautstärkeregler, dem Wetter, einem Musikplayer und einem Diagramm der CPU-Auslastung" width="900" />
</p>

### Web-Client

Öffne dein Deck im Browser auf deinem Smartphone, Tablet oder Computer. Auf dem Gerät musst du nichts installieren, es muss nur im selben Netzwerk sein. Der Web-Client funktioniert auch in browserbasierten Spiel-Overlays.

Mit aktiviertem HTTPS kannst du den Web-Client auch als App (PWA) installieren.

### Companion-App

Die Companion-App ist eine optionale native App für Android und iOS. Du kaufst sie einmalig und unterstützt damit die Entwicklung von Macro Deck.

| Plattform | Download |
| --- | --- |
| Android | [Bei Google Play herunterladen](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Im App Store laden](https://apps.apple.com/app/id6810664560) |

### Ein Plugin-Ökosystem, bei dem Sicherheit an erster Stelle steht

Plugins im Macro Deck Store werden vor der Veröffentlichung geprüft und vom Store signiert. Macro Deck prüft die Signatur, wenn du ein Plugin installierst, und warnt dich, bevor es ein unsigniertes Plugin aus einer anderen Quelle installiert.

## Entwickeln für Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck bietet ein öffentliches Plugin-SDK, Werkzeuge und Dokumentation, um Plugins und Integrationen zu entwickeln.

- [Entwicklerdokumentation](https://docs.macro-deck.app/)
- [Plugin-Vorlage](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Agent Skills für Coding-Agents](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Engineering-Dokumentation](../engineering/README.md)
- [Einrichtung der Entwicklungsumgebung](../engineering/development/setup.md)

## Mitwirken und Community

Beiträge und Feedback sind willkommen. Bitte lies die [Richtlinien für Beiträge](../CONTRIBUTING.md), bevor du Änderungen einreichst.

- [GitHub-Issues](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord-Community](https://discord.macro-deck.app/)
- [Website von Macro Deck](https://macro-deck.app/)

## Sterne-Verlauf

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Diagramm des Sterne-Verlaufs" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Lizenz

Macro Deck ist Open-Source-Software und steht unter der [Apache License 2.0](../LICENSE). Weitere rechtliche Hinweise findest du in [NOTICE](../NOTICE), die in Macro Deck enthaltenen Komponenten von Drittanbietern und ihre Lizenzen in [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES).

## Marken und Branding

Der Name, das Logo und die Branding-Elemente von Macro Deck sind nicht von der Apache License 2.0 abgedeckt. Sie sind
ausschließlich an das Projekt Macro Deck lizenziert. Forks und andere abgeleitete Produkte müssen ihren eigenen Namen und ihr eigenes Branding verwenden
und das Logo, die Symbole und die anderen Branding-Elemente ersetzen. Siehe [NOTICE](../NOTICE).

## Besonderer Dank

JetBrains stellt Lizenzen zur Verfügung, die für die Entwicklung von Macro Deck verwendet werden.
