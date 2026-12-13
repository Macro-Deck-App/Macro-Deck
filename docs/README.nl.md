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

Macro Deck is het opensource-macropad voor Windows, macOS en Linux waarmee je volledig aanpasbare bedieningspanelen voor je workflows maakt. Deel je opstelling in met profielen en mappen en vul ze daarna met interactieve widgets, zoals actieknoppen, schuifregelaars, mediabediening, weerweergaven en meer.

Gebruik Macro Deck op je telefoon, tablet of compatibele hardware om applicaties, diensten en apparaten vanaf één plek te bedienen.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Een bureau met Macro Deck op de monitor, een iPad en een klein aanraakscherm, die allemaal hetzelfde deck tonen met muziek, de klok, het weer, een volumeschuifregelaar en knoppen" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Website</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Downloaden</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Gebruikershandleiding</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Platformen

De Macro Deck-host draait op:

- Windows
- macOS
- Linux

### Debian en Ubuntu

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
Pakketten voor Windows, macOS en andere Linux-distributies staan in de
[installatiehandleiding](https://docs.macro-deck.app/guide/installation/).

## Wat Macro Deck anders maakt

### Flexibel van opzet

Maak meerdere profielen, orden ze met mappen en bouw je bedieningspanelen op uit interactieve widgets. Widgets kunnen eenvoudige actieknoppen zijn of uitgebreidere bedieningselementen en weergaven, zoals schuifregelaars, mediaspelers, weerinformatie en meer.

Automatiseer workflows en bedien ondersteunde applicaties, diensten en apparaten via ingebouwde integraties, of breid Macro Deck uit met plug-ins via de openbare plug-in-SDK en het bijbehorende protocol.

<p align="center">
  <img src="../.github/images/deck.webp" alt="De deck-editor van Macro Deck met knoppen, een klok, een volumeschuifregelaar, het weer, een muziekspeler en een grafiek van het CPU-gebruik" width="900" />
</p>

### Webgebaseerde architectuur

Macro Deck is opgebouwd rond een webgebaseerde architectuur. Configureer en bedien je opstelling vanuit elke moderne browser in je netwerk, inclusief browsergebaseerde game-overlays.

De webclient kan direct als macropad worden gebruikt zonder een native companion-app te installeren. Met HTTPS ingeschakeld kan hij ook als PWA worden geïnstalleerd, als alternatief voor apparaten waarvoor geen native companion-app beschikbaar is.

Native companion-apps en compatibele hardware kunnen verbinding maken met dezelfde Macro Deck-host.

### Companion-app

De Macro Deck companion-app is optioneel. Het is een native alternatief voor de webclient met betere prestaties en extra functies.

De companion-app is beschikbaar voor een eenmalige licentieprijs. Met een aankoop steun je direct de verdere ontwikkeling van Macro Deck.

| Platform | Downloaden |
| --- | --- |
| Android | [Ontdek het op Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Download in de App Store](https://apps.apple.com/app/id6810664560) |

### Een plug-in-ecosysteem met veiligheid voorop

Content die via de officiële Macro Deck Store wordt verspreid, wordt vóór publicatie beoordeeld. Plug-ins, pictogrammenpakketten, sjablonen en andere ingediende content worden vóór acceptatie gecontroleerd op mogelijk schadelijk gedrag, onverwachte toegang tot gegevens en andere beveiligingsrisico's.

Goedgekeurde pakketten worden gehost op de infrastructuur van Macro Deck en cryptografisch ondertekend door de Store. Macro Deck controleert deze handtekening tijdens de installatie en waarschuwt duidelijk wanneer een plug-in of ander pakket niet afkomstig is via het vertrouwde distributiekanaal van de Store.

Omdat de Store het beoordeelde pakket zelf verspreidt in plaats van te vertrouwen op een download die de ontwikkelaar beheert, kan een goedgekeurd pakket niet ongemerkt door de ontwikkelaar worden vervangen of gewijzigd zonder opnieuw het Store-proces te doorlopen.

Handmatige installatie en ontwikkeling van plug-ins van derden blijven mogelijk, maar pakketten buiten het vertrouwde distributiekanaal van de Store zijn duidelijk te onderscheiden van pakketten die door de Store zijn ondertekend.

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
