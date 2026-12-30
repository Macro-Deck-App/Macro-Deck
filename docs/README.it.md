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

**Trasforma il tuo telefono, il tuo tablet o il tuo browser web in una superficie di controllo per il tuo PC.**

Cambia scena in OBS, silenzia il microfono, controlla la musica ed esegui macro con un tocco. Gratuito e open source per Windows, macOS e Linux. Nessuna app necessaria, funziona con qualsiasi browser moderno.

<p align="center">
  Scarica per
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Provalo nel browser</a> ·
  <a href="https://macro-deck.app/">Sito web</a> ·
  <a href="https://docs.macro-deck.app/guide/">Guida utente</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Una scrivania con Macro Deck sul monitor, un iPad e un piccolo display touch, che mostrano tutti lo stesso deck con la musica, l'orologio, il meteo, un cursore del volume e dei pulsanti" width="900" />
</p>

## Installazione

Installa Macro Deck sul computer che vuoi controllare:

- **Windows**: programma di installazione o ZIP portatile
- **macOS**: macOS 14 o versioni successive su un Mac con chip Apple
- **Linux**: repository APT per Debian e Ubuntu, pacchetto RPM o AppImage per le altre distribuzioni

Tutti i download sono nella [guida all'installazione](https://docs.macro-deck.app/guide/installation/). Poi apri il deck sul telefono, sul tablet o su qualsiasi altro dispositivo con un browser.

<details>
<summary>Installare su Debian e Ubuntu con APT</summary>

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

</details>

## Cosa rende diverso Macro Deck

### Cosa puoi fare

| Uso | Esempi | Integrazioni incluse |
| --- | --- | --- |
| Streaming | Cambiare scena, mostrare o nascondere le sorgenti, silenziare l'audio, seguire la chat | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Musica e audio | Vedere cosa è in riproduzione, mettere in pausa o saltare, regolare il volume, silenziare il microfono | Spotify, YouTube Music Desktop App, Jellyfin, Sistema, Voicemeeter (Windows) |
| Chat vocale | Disattivare il microfono o l'audio in entrata, entrare in un canale vocale o uscirne | Discord |
| Casa intelligente | Controllare luci, tapparelle e termostati, eseguire scene e script | Home Assistant |
| Controllo del PC | Avviare app, premere tasti, muovere il mouse, eseguire comandi, bloccare o spegnere il computer | Sistema, Tastiera, Mouse, AutoHotkey (Windows) |
| Calendario ed email | Vedere i prossimi eventi e le email non lette | Google Calendar, Outlook Calendar, Email (IMAP) |

Organizza il tuo deck in profili e cartelle e riempili con widget come pulsanti, cursori, orologi e grafici. I plugin del Macro Deck Store aggiungono altre integrazioni.

<p align="center">
  <img src="../.github/images/deck.webp" alt="L'editor del deck di Macro Deck con pulsanti, un orologio, un cursore del volume, il meteo, un lettore musicale e un grafico dell'utilizzo della CPU" width="900" />
</p>

### Client web

Apri il tuo deck in un browser sul telefono, sul tablet o sul computer. Non c'è nulla da installare sul dispositivo, deve solo essere nella stessa rete. Il client web funziona anche negli overlay di gioco basati su browser.

Con HTTPS attivo, puoi anche installare il client web come app (PWA).

### App Companion

L'app Companion è un'app nativa facoltativa per Android e iOS. Si acquista una sola volta e sostiene lo sviluppo di Macro Deck.

| Piattaforma | Download |
| --- | --- |
| Android | [Disponibile su Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Scarica dall'App Store](https://apps.apple.com/app/id6810664560) |

### Un ecosistema di plugin che mette la sicurezza al primo posto

I plugin del Macro Deck Store vengono esaminati prima della pubblicazione e firmati dallo Store. Macro Deck verifica la firma quando installi un plugin e ti avvisa prima di installarne uno non firmato proveniente da un'altra fonte.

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
