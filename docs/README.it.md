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
  <b>Italiano</b> ·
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

Macro Deck è il macro pad open source per Windows, macOS e Linux che ti permette di creare superfici di controllo completamente personalizzabili per i tuoi flussi di lavoro. Organizza la tua configurazione in profili e cartelle, poi riempili con widget interattivi come pulsanti di azione, cursori, controlli multimediali, indicatori meteo e altro ancora.

Usa Macro Deck dal tuo telefono, dal tablet o da hardware compatibile per controllare applicazioni, servizi e dispositivi da un unico posto.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Una scrivania con Macro Deck sul monitor, un iPad e un piccolo display touch, che mostrano tutti lo stesso deck con la musica, l'orologio, il meteo, un cursore del volume e dei pulsanti" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Sito web</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Download</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Guida utente</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Piattaforme

L'host di Macro Deck funziona su:

- Windows
- macOS
- Linux

### Debian e Ubuntu

Macro Deck è disponibile dal suo repository APT per sistemi x86 a 64 bit:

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

Gli aggiornamenti arrivano poi con `sudo apt upgrade`. Usa `Suites: beta` per ricevere anche le versioni preliminari.
I pacchetti per Windows, macOS e altre distribuzioni Linux sono elencati nella
[guida all'installazione](https://docs.macro-deck.app/guide/installation/).

## Cosa rende diverso Macro Deck

### Flessibile per natura

Crea più profili, organizzali in cartelle e costruisci le tue superfici di controllo con widget interattivi. I widget possono essere semplici pulsanti di azione oppure controlli e indicatori più ricchi, come cursori, lettori multimediali, informazioni meteo e altro ancora.

Automatizza i flussi di lavoro e controlla applicazioni, servizi e dispositivi supportati tramite le integrazioni incluse, oppure estendi Macro Deck con plugin usando l'SDK per plugin e il protocollo pubblici.

<p align="center">
  <img src="../.github/images/deck.webp" alt="L'editor del deck di Macro Deck con pulsanti, un orologio, un cursore del volume, il meteo, un lettore musicale e un grafico dell'utilizzo della CPU" width="900" />
</p>

### Architettura basata sul web

Macro Deck è costruito attorno a un'architettura basata sul web. Configura e controlla la tua configurazione da qualsiasi browser moderno nella tua rete, compresi gli overlay di gioco basati su browser.

Il client web può essere usato direttamente come macro pad senza installare un'app Companion nativa. Con HTTPS attivo, può anche essere installato come PWA, offrendo un'alternativa per i dispositivi su cui non è disponibile un'app Companion nativa.

Le app Companion native e l'hardware compatibile possono connettersi allo stesso host di Macro Deck.

### App Companion

L'app Companion di Macro Deck è facoltativa. È un'alternativa nativa al client web che offre prestazioni migliori e funzioni aggiuntive.

L'app Companion è disponibile con una licenza a pagamento una tantum. Acquistandola sostieni direttamente lo sviluppo continuo di Macro Deck.

| Piattaforma | Download |
| --- | --- |
| Android | [Disponibile su Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Scarica dall'App Store](https://apps.apple.com/app/id6810664560) |

### Un ecosistema di plugin che mette la sicurezza al primo posto

I contenuti distribuiti tramite il Macro Deck Store ufficiale vengono esaminati prima della pubblicazione. Plugin, pacchetti di icone, modelli e altri contenuti inviati vengono controllati per individuare comportamenti potenzialmente dannosi, accessi imprevisti ai dati e altri rischi per la sicurezza prima di essere accettati.

I pacchetti approvati sono ospitati sull'infrastruttura di Macro Deck e firmati crittograficamente dallo Store. Macro Deck verifica questa firma durante l'installazione e avvisa chiaramente quando un plugin o un altro pacchetto non proviene dal canale di distribuzione attendibile dello Store.

Poiché è lo Store stesso a distribuire il pacchetto esaminato, invece di affidarsi a un download controllato dallo sviluppatore, un pacchetto approvato non può essere sostituito o modificato di nascosto dal suo sviluppatore senza passare di nuovo per il processo dello Store.

L'installazione manuale e lo sviluppo di plugin di terze parti restano possibili, ma i pacchetti al di fuori del canale di distribuzione attendibile dello Store sono chiaramente distinguibili da quelli firmati dallo Store.

## Sviluppare per Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck offre un SDK pubblico per plugin, strumenti e documentazione per creare plugin e integrazioni.

- [Documentazione per sviluppatori](https://docs.macro-deck.app/)
- [Modello di plugin](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Agent skill per agenti di programmazione](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Documentazione tecnica](../engineering/README.md)
- [Configurazione dell'ambiente di sviluppo](../engineering/development/setup.md)

## Contribuire e community

Contributi e feedback sono benvenuti. Leggi le [linee guida per i contributi](../CONTRIBUTING.md) prima di inviare modifiche.

- [Issue su GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Community Discord](https://discord.macro-deck.app/)
- [Sito web di Macro Deck](https://macro-deck.app/)

## Cronologia delle stelle

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Grafico della cronologia delle stelle" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Licenza

Macro Deck è software open source distribuito con licenza [Apache License 2.0](../LICENSE). Consulta [NOTICE](../NOTICE) per ulteriori note legali e [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) per i componenti di terze parti inclusi in Macro Deck e le relative licenze.

## Marchi e branding

Il nome, il logo e gli elementi di branding di Macro Deck non sono coperti dalla Apache License 2.0. Sono concessi in licenza
esclusivamente al progetto Macro Deck. I fork e gli altri prodotti derivati devono usare un nome e un branding propri
e sostituire il logo, le icone e gli altri elementi di branding. Vedi [NOTICE](../NOTICE).

## Ringraziamenti speciali

JetBrains fornisce licenze utilizzate per lo sviluppo di Macro Deck.
