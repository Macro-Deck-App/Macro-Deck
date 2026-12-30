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
  <b>Nederlands</b> ·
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

**Verander je telefoon, je tablet of je webbrowser in een bedieningspaneel voor je pc.**

Wissel van OBS-scène, demp je microfoon, bedien je muziek en voer macro's uit met één tik. Gratis en opensource voor Windows, macOS en Linux. Geen app nodig, elke moderne browser werkt.

<p align="center">
  Downloaden voor
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Probeer het in je browser</a> ·
  <a href="https://macro-deck.app/">Website</a> ·
  <a href="https://docs.macro-deck.app/guide/">Gebruikershandleiding</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Een bureau met Macro Deck op de monitor, een iPad en een klein aanraakscherm, die allemaal hetzelfde deck tonen met muziek, de klok, het weer, een volumeschuifregelaar en knoppen" width="900" />
</p>

## Installatie

Installeer Macro Deck op de computer die je wilt bedienen:

- **Windows**: installatieprogramma of portable ZIP
- **macOS**: macOS 14 of nieuwer op een Mac met Apple-chip
- **Linux**: APT-repository voor Debian en Ubuntu, RPM-pakket of AppImage voor andere distributies

Alle downloads staan in de [installatiehandleiding](https://docs.macro-deck.app/guide/installation/). Open daarna het deck op je telefoon, je tablet of een ander apparaat met een browser.

<details>
<summary>Installeren op Debian en Ubuntu met APT</summary>

Macro Deck is beschikbaar via de eigen APT-repository voor 64-bits x86-systemen:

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

Updates komen daarna binnen met `sudo apt upgrade`. Gebruik `Suites: beta` om ook voorlopige versies te ontvangen.

</details>

## Wat Macro Deck anders maakt

### Wat je ermee kunt doen

| Toepassing | Voorbeelden | Ingebouwde integraties |
| --- | --- | --- |
| Streamen | Van scène wisselen, bronnen tonen of verbergen, audio dempen, je chat volgen | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Muziek en audio | Zien wat er speelt, pauzeren of overslaan, het volume wijzigen, je microfoon dempen | Spotify, YouTube Music Desktop App, Jellyfin, Systeem, Voicemeeter (Windows) |
| Spraakchat | Microfoon dempen, geluid uitschakelen, een spraakkanaal binnengaan of verlaten | Discord |
| Smart home | Lampen, rolluiken en thermostaten bedienen, scènes en scripts uitvoeren | Home Assistant |
| Pc-bediening | Apps starten, toetsen indrukken, de muis bewegen, opdrachten uitvoeren, de computer vergrendelen of afsluiten | Systeem, Toetsenbord, Muis, AutoHotkey (Windows) |
| Agenda en e-mail | Komende afspraken en ongelezen e-mails bekijken | Google Calendar, Outlook Calendar, E-mail (IMAP) |

Orden je deck in profielen en mappen en vul ze met widgets zoals knoppen, schuifregelaars, klokken en grafieken. Plug-ins uit de Macro Deck Store voegen meer integraties toe.

<p align="center">
  <img src="../.github/images/deck.webp" alt="De deck-editor van Macro Deck met knoppen, een klok, een volumeschuifregelaar, het weer, een muziekspeler en een grafiek van het CPU-gebruik" width="900" />
</p>

### Webclient

Open je deck in een browser op je telefoon, tablet of computer. Je hoeft niets op het apparaat te installeren, het moet alleen in hetzelfde netwerk zitten. De webclient werkt ook in browsergebaseerde game-overlays.

Met HTTPS ingeschakeld kun je de webclient ook als app (PWA) installeren.

### Companion-app

De Companion-app is een optionele native app voor Android en iOS. Het is een eenmalige aankoop die de ontwikkeling van Macro Deck steunt.

| Platform | Downloaden |
| --- | --- |
| Android | [Ontdek het op Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Download in de App Store](https://apps.apple.com/app/id6810664560) |

### Een plug-in-ecosysteem met veiligheid voorop

Plug-ins in de Macro Deck Store worden vóór publicatie beoordeeld en door de Store ondertekend. Macro Deck controleert de handtekening wanneer je een plug-in installeert en waarschuwt je voordat het een niet-ondertekende plug-in van elders installeert.

## Ontwikkelen voor Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck biedt een openbare plug-in-SDK, tools en documentatie voor het bouwen van plug-ins en integraties.

- [Documentatie voor ontwikkelaars](https://docs.macro-deck.app/)
- [Plug-insjabloon](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Agent skills voor coding agents](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Technische documentatie](../engineering/README.md)
- [Ontwikkelomgeving instellen](../engineering/development/setup.md)

## Bijdragen en community

Bijdragen en feedback zijn welkom. Lees de [richtlijnen voor bijdragen](../CONTRIBUTING.md) voordat je wijzigingen indient.

- [GitHub-issues](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord-community](https://discord.macro-deck.app/)
- [Website van Macro Deck](https://macro-deck.app/)

## Sterrengeschiedenis

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Grafiek van de sterrengeschiedenis" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Licentie

Macro Deck is opensourcesoftware onder de [Apache License 2.0](../LICENSE). Zie [NOTICE](../NOTICE) voor aanvullende juridische kennisgevingen en [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) voor de componenten van derden die Macro Deck bevat en hun licenties.

## Handelsmerken en huisstijl

De naam, het logo en de huisstijlelementen van Macro Deck vallen niet onder de Apache License 2.0. Ze zijn uitsluitend in licentie gegeven aan het Macro Deck-project. Forks en andere afgeleide producten moeten hun eigen naam en huisstijl gebruiken en het logo, de pictogrammen en andere huisstijlelementen vervangen. Zie [NOTICE](../NOTICE).

## Speciale dank

JetBrains levert licenties die worden gebruikt voor de ontwikkeling van Macro Deck.
