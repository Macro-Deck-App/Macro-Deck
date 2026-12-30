<p align="center">
  <img src="https://assets.macro-deck.app/branding/Macro%20Deck%20Icon.svg" alt="Macro Deck" width="180" />
</p>

<p align="center">
  <a href="../README.md">English</a> ·
  <a href="README.ar.md">العربية</a> ·
  <b>Čeština</b> ·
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
  <a href="README.zh-TW.md">繁體中文</a>
</p>

# Macro Deck

[![CI](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/Macro-Deck-App/Macro-Deck)](../LICENSE)
[![OpenSSF Baseline](https://www.bestpractices.dev/projects/15331/baseline)](https://www.bestpractices.dev/projects/15331)
[![Discord Chat](https://badgen.net/discord/online-members/FNndKDN8py)](https://discord.gg/FNndKDN8py)
![Platforms](https://badgen.net/static/platforms/Windows%20%C2%B7%20macOS%20%C2%B7%20Linux)

**Telefon, tablet nebo webový prohlížeč jako ovládací plocha pro počítač.**

Přepínání scén v OBS, ztlumení mikrofonu, ovládání hudby a spouštění maker jedním klepnutím. Zdarma a open source pro Windows, macOS a Linux. Není potřeba žádná aplikace, stačí libovolný moderní prohlížeč.

<p align="center">
  Stáhnout pro
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Vyzkoušet v prohlížeči</a> ·
  <a href="https://macro-deck.app/">Web</a> ·
  <a href="https://docs.macro-deck.app/guide/">Uživatelská příručka</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Stůl s Macro Deckem na monitoru, iPadem a malým dotykovým displejem, které všechny zobrazují stejný deck s hudbou, hodinami, počasím, posuvníkem hlasitosti a tlačítky" width="900" />
</p>

## Instalace

Macro Deck se instaluje na počítač, který se má ovládat:

- **Windows**: instalátor nebo přenosný ZIP
- **macOS**: macOS 14 nebo novější na Macu s čipem Apple
- **Linux**: repozitář APT pro Debian a Ubuntu, balíček RPM nebo AppImage pro ostatní distribuce

Všechny soubory ke stažení jsou v [průvodci instalací](https://docs.macro-deck.app/guide/installation/). Potom stačí otevřít deck na telefonu, tabletu nebo jiném zařízení s prohlížečem.

<details>
<summary>Instalace na Debian a Ubuntu přes APT</summary>

Macro Deck je pro 64bitové systémy x86 k dispozici ve vlastním repozitáři APT:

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

Aktualizace pak přicházejí přes `sudo apt upgrade`. S `Suites: beta` se instalují i předběžné verze.

</details>

## Čím se Macro Deck liší

### Co všechno jde ovládat

| Využití | Příklady | Vestavěné integrace |
| --- | --- | --- |
| Streamování | Přepínání scén, zobrazení nebo skrytí zdrojů, ztlumení zvuku, sledování chatu | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Hudba a zvuk | Zobrazení přehrávané skladby, pozastavení nebo přeskočení, změna hlasitosti, ztlumení mikrofonu | Spotify, YouTube Music Desktop App, Jellyfin, Systém, Voicemeeter (Windows) |
| Hlasový chat | Ztlumení mikrofonu, ohlušení, připojení k hlasovému kanálu nebo jeho opuštění | Discord |
| Chytrá domácnost | Ovládání světel, rolet a termostatů, spouštění scén a skriptů | Home Assistant |
| Ovládání počítače | Spouštění aplikací, stisk kláves, pohyb myší, spouštění příkazů, uzamčení nebo vypnutí počítače | Systém, Klávesnice, Myš, AutoHotkey (Windows) |
| Kalendář a e-mail | Zobrazení nadcházejících událostí a nepřečtených e-mailů | Google Calendar, Outlook Calendar, E-mail (IMAP) |

Deck lze uspořádat do profilů a složek a naplnit widgety, jako jsou tlačítka, posuvníky, hodiny a grafy. Další integrace přidávají pluginy z Macro Deck Store.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Editor decku v Macro Decku s tlačítky, hodinami, posuvníkem hlasitosti, počasím, hudebním přehrávačem a grafem využití procesoru" width="900" />
</p>

### Webový klient

Deck se otevírá v prohlížeči na telefonu, tabletu nebo počítači. Na zařízení není potřeba nic instalovat, stačí, aby bylo ve stejné síti. Webový klient funguje i v herních overlayích v prohlížeči.

Se zapnutým HTTPS lze webového klienta nainstalovat také jako aplikaci (PWA).

### Aplikace Companion

Aplikace Companion je volitelná nativní aplikace pro Android a iOS. Kupuje se jednorázově a její koupě podporuje vývoj Macro Decku.

| Platforma | Stažení |
| --- | --- |
| Android | [Stáhnout na Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Stáhnout v App Store](https://apps.apple.com/app/id6810664560) |

### Ekosystém pluginů s důrazem na bezpečnost

Pluginy v Macro Deck Store se před zveřejněním kontrolují a Store je podepisuje. Macro Deck podpis při instalaci pluginu ověří a před instalací nepodepsaného pluginu odjinud zobrazí upozornění.

## Vývoj pro Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck poskytuje veřejné SDK pro pluginy, nástroje a dokumentaci pro tvorbu pluginů a integrací.

- [Dokumentace pro vývojáře](https://docs.macro-deck.app/)
- [Šablona pluginu](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Dovednosti (agent skills) pro programovací agenty](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Technická dokumentace](../engineering/README.md)
- [Nastavení vývojového prostředí](../engineering/development/setup.md)

## Přispívání a komunita

Příspěvky a zpětná vazba jsou vítány. Před odesláním změn je potřeba si přečíst [pravidla pro přispívání](../CONTRIBUTING.md).

- [Issues na GitHubu](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Komunita na Discordu](https://discord.macro-deck.app/)
- [Web Macro Deck](https://macro-deck.app/)

## Historie hvězdiček

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Graf historie hvězdiček" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Licence

Macro Deck je open-source software licencovaný pod [Apache License 2.0](../LICENSE). Další právní upozornění jsou v souboru [NOTICE](../NOTICE) a komponenty třetích stran, které Macro Deck obsahuje, včetně jejich licencí, jsou uvedeny v souboru [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES).

## Ochranné známky a branding

Název, logo a prvky brandingu Macro Deck nespadají pod Apache License 2.0. Jsou licencovány výhradně projektu Macro Deck. Forky a další odvozené produkty musí používat vlastní název a branding a nahradit logo, ikony a další prvky brandingu. Viz [NOTICE](../NOTICE).

## Zvláštní poděkování

JetBrains poskytuje licence, které se používají při vývoji Macro Decku.
