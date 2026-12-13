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

Macro Deck ist das Open-Source-Macro-Pad für Windows, macOS und Linux, mit dem du vollständig anpassbare Bedienoberflächen für deine Arbeitsabläufe erstellst. Organisiere dein Setup in Profilen und Ordnern und fülle sie dann mit interaktiven Widgets wie Aktionstasten, Schiebereglern, Mediensteuerungen, Wetteranzeigen und mehr.

Nutze Macro Deck auf deinem Smartphone, Tablet oder kompatibler Hardware, um Anwendungen, Dienste und Geräte von einem Ort aus zu steuern.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Ein Schreibtisch mit Macro Deck auf dem Monitor, einem iPad und einem kleinen Touchdisplay, die alle dasselbe Deck mit Musik, Uhr, Wetter, einem Lautstärkeregler und Tasten zeigen" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Website</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Download</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Benutzerhandbuch</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Plattformen

Der Macro Deck Host läuft unter:

- Windows
- macOS
- Linux

### Debian und Ubuntu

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
Pakete für Windows, macOS und andere Linux-Distributionen findest du in der
[Installationsanleitung](https://docs.macro-deck.app/guide/installation/).

## Was Macro Deck besonders macht

### Flexibel von Grund auf

Erstelle mehrere Profile, organisiere sie in Ordnern und baue deine Bedienoberflächen aus interaktiven Widgets. Widgets können einfache Aktionstasten sein oder umfangreichere Bedienelemente und Anzeigen wie Schieberegler, Mediaplayer, Wetterinformationen und mehr.

Automatisiere Arbeitsabläufe und steuere unterstützte Anwendungen, Dienste und Geräte über eingebaute Integrationen, oder erweitere Macro Deck mit Plugins über das öffentliche Plugin-SDK und Protokoll.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Der Deck-Editor von Macro Deck mit Tasten, einer Uhr, einem Lautstärkeregler, dem Wetter, einem Musikplayer und einem Diagramm der CPU-Auslastung" width="900" />
</p>

### Webbasierte Architektur

Macro Deck ist um eine webbasierte Architektur herum gebaut. Konfiguriere und steuere dein Setup aus jedem modernen Browser in deinem Netzwerk, auch aus browserbasierten Spiel-Overlays.

Der Web-Client lässt sich direkt als Macro-Pad nutzen, ohne eine native Companion-App zu installieren. Mit aktiviertem HTTPS kann er außerdem als PWA installiert werden und ist so eine Alternative für Geräte, für die es keine native Companion-App gibt.

Native Companion-Apps und kompatible Hardware können sich mit demselben Macro Deck Host verbinden.

### Companion-App

Die Macro Deck Companion-App ist optional. Sie ist eine native Alternative zum Web-Client mit besserer Leistung und zusätzlichen Funktionen.

Die Companion-App gibt es gegen eine einmalige Lizenzgebühr. Mit dem Kauf unterstützt du direkt die laufende Entwicklung von Macro Deck.

| Plattform | Download |
| --- | --- |
| Android | [Bei Google Play herunterladen](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Im App Store laden](https://apps.apple.com/app/id6810664560) |

### Ein Plugin-Ökosystem, bei dem Sicherheit an erster Stelle steht

Inhalte, die über den offiziellen Macro Deck Store verteilt werden, werden vor der Veröffentlichung geprüft. Plugins, Symbolpakete, Vorlagen und andere eingereichte Inhalte werden auf potenziell schädliches Verhalten, unerwartete Datenzugriffe und andere Sicherheitsrisiken geprüft, bevor sie angenommen werden.

Freigegebene Pakete werden auf der Infrastruktur von Macro Deck gehostet und vom Store kryptografisch signiert. Macro Deck prüft diese Signatur bei der Installation und warnt deutlich, wenn ein Plugin oder ein anderes Paket nicht aus dem vertrauenswürdigen Verteilungsweg des Stores stammt.

Weil der Store das geprüfte Paket selbst verteilt, statt sich auf einen Download zu verlassen, den der Entwickler kontrolliert, kann ein freigegebenes Paket von seinem Entwickler nicht unbemerkt ersetzt oder verändert werden, ohne erneut den Store-Prozess zu durchlaufen.

Die manuelle Installation und Entwicklung von Drittanbieter-Plugins bleibt möglich, aber Pakete außerhalb des vertrauenswürdigen Verteilungswegs des Stores sind klar von Paketen zu unterscheiden, die vom Store signiert sind.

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
