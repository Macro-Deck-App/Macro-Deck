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

Macro Deck je open-source makro panel pro Windows, macOS a Linux, se kterým lze vytvářet plně přizpůsobitelné ovládací plochy pro vlastní pracovní postupy. Sestavu lze uspořádat do profilů a složek a ty pak naplnit interaktivními widgety, jako jsou tlačítka akcí, posuvníky, ovládání médií, zobrazení počasí a další.

Macro Deck lze používat z telefonu, tabletu nebo kompatibilního hardwaru a ovládat tak aplikace, služby a zařízení z jednoho místa.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Stůl s Macro Deckem na monitoru, iPadem a malým dotykovým displejem, které všechny zobrazují stejný deck s hudbou, hodinami, počasím, posuvníkem hlasitosti a tlačítky" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Web</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Stáhnout</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Uživatelská příručka</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Platformy

Hostitel Macro Deck běží na:

- Windows
- macOS
- Linux

### Debian a Ubuntu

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
Balíčky pro Windows, macOS a další linuxové distribuce jsou uvedeny v
[průvodci instalací](https://docs.macro-deck.app/guide/installation/).

## Čím se Macro Deck liší

### Flexibilní už od základu

Lze vytvořit více profilů, uspořádat je pomocí složek a sestavit ovládací plochy z interaktivních widgetů. Widgety mohou být jednoduchá tlačítka akcí nebo bohatší ovládací prvky a zobrazení, jako jsou posuvníky, přehrávače médií, informace o počasí a další.

Pracovní postupy lze automatizovat a podporované aplikace, služby a zařízení ovládat prostřednictvím vestavěných integrací, nebo Macro Deck rozšířit pluginy pomocí veřejného SDK a protokolu pro pluginy.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Editor decku v Macro Decku s tlačítky, hodinami, posuvníkem hlasitosti, počasím, hudebním přehrávačem a grafem využití procesoru" width="900" />
</p>

### Webová architektura

Macro Deck je postaven na webové architektuře. Sestavu lze konfigurovat a ovládat z libovolného moderního prohlížeče v síti, včetně herních overlayů v prohlížeči.

Webový klient lze používat přímo jako makro panel bez instalace nativní aplikace Companion. Se zapnutým HTTPS jej lze nainstalovat také jako PWA, což je alternativa pro zařízení, pro která nativní aplikace Companion k dispozici není.

K jednomu hostiteli Macro Deck se mohou připojit nativní aplikace Companion i kompatibilní hardware.

### Aplikace Companion

Aplikace Companion pro Macro Deck je volitelná. Jde o nativní alternativu k webovému klientovi, která nabízí vyšší výkon a další funkce.

Aplikace Companion je k dispozici za jednorázový licenční poplatek. Její koupě přímo podporuje další vývoj Macro Decku.

| Platforma | Stažení |
| --- | --- |
| Android | [Stáhnout na Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Stáhnout v App Store](https://apps.apple.com/app/id6810664560) |

### Ekosystém pluginů s důrazem na bezpečnost

Obsah distribuovaný přes oficiální Macro Deck Store prochází před zveřejněním kontrolou. Pluginy, sady ikon, šablony a další odeslaný obsah se před přijetím kontrolují na potenciálně škodlivé chování, neočekávaný přístup k datům a další bezpečnostní rizika.

Schválené balíčky jsou hostovány na infrastruktuře Macro Decku a kryptograficky podepsány Storem. Macro Deck tento podpis při instalaci ověřuje a jasně upozorní, když plugin nebo jiný balíček nepochází z důvěryhodné distribuční cesty Store.

Protože Store distribuuje přímo zkontrolovaný balíček a nespoléhá na stahování řízené vývojářem, nemůže vývojář schválený balíček potichu nahradit ani upravit, aniž by znovu prošel procesem Store.

Ruční instalace a vývoj pluginů třetích stran zůstávají možné, ale balíčky mimo důvěryhodnou distribuční cestu Store jsou zřetelně odlišitelné od balíčků podepsaných Storem.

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
