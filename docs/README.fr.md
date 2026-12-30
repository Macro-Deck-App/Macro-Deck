<p align="center">
  <img src="https://assets.macro-deck.app/branding/Macro%20Deck%20Icon.svg" alt="Macro Deck" width="180" />
</p>

<p align="center">
  <a href="../README.md">English</a> ·
  <a href="README.ar.md">العربية</a> ·
  <a href="README.cs.md">Čeština</a> ·
  <a href="README.de.md">Deutsch</a> ·
  <a href="README.es.md">Español</a> ·
  <b>Français</b> ·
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

**Transforme ton téléphone, ta tablette ou ton navigateur web en surface de contrôle pour ton PC.**

Change de scène dans OBS, coupe ton micro, contrôle ta musique et lance des macros d'un simple appui. Gratuit et open source pour Windows, macOS et Linux. Aucune application requise, n'importe quel navigateur moderne convient.

<p align="center">
  Télécharger pour
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Essayer dans le navigateur</a> ·
  <a href="https://macro-deck.app/">Site web</a> ·
  <a href="https://docs.macro-deck.app/guide/">Guide d'utilisation</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Un bureau avec Macro Deck sur l'écran, un iPad et un petit écran tactile, qui affichent tous le même deck avec de la musique, l'horloge, la météo, un curseur de volume et des boutons" width="900" />
</p>

## Installation

Installe Macro Deck sur l'ordinateur que tu veux contrôler :

- **Windows** : programme d'installation ou ZIP portable
- **macOS** : macOS 14 ou version ultérieure sur un Mac avec puce Apple
- **Linux** : dépôt APT pour Debian et Ubuntu, paquet RPM ou AppImage pour les autres distributions

Tous les téléchargements se trouvent dans le [guide d'installation](https://docs.macro-deck.app/guide/installation/). Ouvre ensuite le deck sur ton téléphone, ta tablette ou tout autre appareil doté d'un navigateur.

<details>
<summary>Installer sur Debian et Ubuntu avec APT</summary>

Macro Deck est disponible depuis son dépôt APT pour les systèmes x86 64 bits :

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

Les mises à jour arrivent ensuite avec `sudo apt upgrade`. Utilise `Suites: beta` pour recevoir aussi les préversions.

</details>

## Ce qui rend Macro Deck différent

### Ce que tu peux faire

| Usage | Exemples | Intégrations incluses |
| --- | --- | --- |
| Streaming | Changer de scène, afficher ou masquer des sources, couper le son, suivre le chat | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Musique et audio | Voir ce qui est en cours de lecture, mettre en pause ou passer au titre suivant, régler le volume, couper le micro | Spotify, YouTube Music Desktop App, Jellyfin, Système, Voicemeeter (Windows) |
| Chat vocal | Couper le micro ou le son entrant, rejoindre ou quitter un salon vocal | Discord |
| Maison connectée | Contrôler les lumières, les volets et les thermostats, lancer des scènes et des scripts | Home Assistant |
| Contrôle du PC | Lancer des applications, appuyer sur des touches, déplacer la souris, exécuter des commandes, verrouiller ou éteindre l'ordinateur | Système, Clavier, Souris, AutoHotkey (Windows) |
| Calendrier et e-mail | Voir les événements à venir et les e-mails non lus | Google Calendar, Outlook Calendar, E-mail (IMAP) |

Organise ton deck en profils et en dossiers, et remplis-les de widgets comme des boutons, des curseurs, des horloges et des graphiques. Les extensions du Macro Deck Store ajoutent d'autres intégrations.

<p align="center">
  <img src="../.github/images/deck.webp" alt="L'éditeur de deck de Macro Deck avec des boutons, une horloge, un curseur de volume, la météo, un lecteur de musique et un graphique d'utilisation du processeur" width="900" />
</p>

### Client web

Ouvre ton deck dans un navigateur sur ton téléphone, ta tablette ou ton ordinateur. Il n'y a rien à installer sur l'appareil, il doit seulement être sur le même réseau. Le client web fonctionne aussi dans les overlays de jeu basés sur un navigateur.

Avec HTTPS activé, tu peux aussi installer le client web comme application (PWA).

### Application Companion

L'application Companion est une application native facultative pour Android et iOS. Elle s'achète une seule fois et soutient le développement de Macro Deck.

| Plateforme | Téléchargement |
| --- | --- |
| Android | [Disponible sur Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Télécharger dans l'App Store](https://apps.apple.com/app/id6810664560) |

### Un écosystème d'extensions axé sur la sécurité

Les extensions du Macro Deck Store sont vérifiées avant leur publication et signées par le Store. Macro Deck contrôle la signature quand tu installes une extension et t'avertit avant d'en installer une non signée provenant d'une autre source.

## Développer pour Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck fournit un SDK public pour les extensions, des outils et de la documentation pour créer des extensions et des intégrations.

- [Documentation pour les développeurs](https://docs.macro-deck.app/)
- [Modèle d'extension](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Compétences pour agents de programmation](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Documentation technique](../engineering/README.md)
- [Configuration de l'environnement de développement](../engineering/development/setup.md)

## Contribution et communauté

Les contributions et les retours sont les bienvenus. Lis les [consignes de contribution](../CONTRIBUTING.md) avant de proposer des modifications.

- [Issues GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Communauté Discord](https://discord.macro-deck.app/)
- [Site web de Macro Deck](https://macro-deck.app/)

## Historique des étoiles

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Graphique de l'historique des étoiles" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Licence

Macro Deck est un logiciel open source distribué sous [Apache License 2.0](../LICENSE). Consulte [NOTICE](../NOTICE) pour les mentions légales supplémentaires et [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) pour les composants tiers inclus dans Macro Deck et leurs licences.

## Marques et identité visuelle

Le nom, le logo et les éléments d'identité visuelle de Macro Deck ne sont pas couverts par l'Apache License 2.0. Leur licence est accordée exclusivement au projet Macro Deck. Les forks et autres produits dérivés doivent utiliser leur propre nom et leur propre identité visuelle, et remplacer le logo, les icônes et les autres éléments d'identité visuelle. Consulte [NOTICE](../NOTICE).

## Remerciements particuliers

JetBrains fournit des licences utilisées pour le développement de Macro Deck.
