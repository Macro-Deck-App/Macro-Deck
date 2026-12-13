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

Macro Deck est le macro pad open source pour Windows, macOS et Linux qui te permet de créer des surfaces de contrôle entièrement personnalisables pour tes workflows. Organise ta configuration en profils et en dossiers, puis remplis-les de widgets interactifs comme des boutons d'action, des curseurs, des contrôles multimédias, des affichages météo et bien plus encore.

Utilise Macro Deck depuis ton téléphone, ta tablette ou un matériel compatible pour contrôler des applications, des services et des appareils depuis un seul endroit.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Un bureau avec Macro Deck sur l'écran, un iPad et un petit écran tactile, qui affichent tous le même deck avec de la musique, l'horloge, la météo, un curseur de volume et des boutons" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Site web</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Télécharger</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Guide d'utilisation</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Plateformes

L'hôte Macro Deck fonctionne sous :

- Windows
- macOS
- Linux

### Debian et Ubuntu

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
Les paquets pour Windows, macOS et les autres distributions Linux sont listés dans le
[guide d'installation](https://docs.macro-deck.app/guide/installation/).

## Ce qui rend Macro Deck différent

### Flexible par conception

Crée plusieurs profils, organise-les à l'aide de dossiers et construis tes surfaces de contrôle à partir de widgets interactifs. Les widgets peuvent être de simples boutons d'action ou des contrôles et affichages plus riches comme des curseurs, des lecteurs multimédias, des informations météo et bien plus encore.

Automatise tes workflows et contrôle les applications, services et appareils pris en charge grâce aux intégrations intégrées, ou étends Macro Deck avec des extensions en utilisant le SDK et le protocole publics pour les extensions.

<p align="center">
  <img src="../.github/images/deck.webp" alt="L'éditeur de deck de Macro Deck avec des boutons, une horloge, un curseur de volume, la météo, un lecteur de musique et un graphique d'utilisation du processeur" width="900" />
</p>

### Architecture web

Macro Deck repose sur une architecture web. Configure et contrôle ta configuration depuis n'importe quel navigateur moderne de ton réseau, y compris les overlays de jeu basés sur un navigateur.

Le client web peut être utilisé directement comme macro pad sans installer d'application Companion native. Avec HTTPS activé, il peut aussi être installé en tant que PWA, ce qui offre une alternative pour les appareils sur lesquels aucune application Companion native n'est disponible.

Les applications Companion natives et le matériel compatible peuvent se connecter au même hôte Macro Deck.

### Application Companion

L'application Companion de Macro Deck est facultative. C'est une alternative native au client web qui offre de meilleures performances et des fonctionnalités supplémentaires.

L'application Companion est disponible contre un prix de licence unique. L'acheter soutient directement le développement continu de Macro Deck.

| Plateforme | Téléchargement |
| --- | --- |
| Android | [Disponible sur Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Télécharger dans l'App Store](https://apps.apple.com/app/id6810664560) |

### Un écosystème d'extensions axé sur la sécurité

Le contenu distribué via le Macro Deck Store officiel est vérifié avant sa publication. Les extensions, packs d'icônes, modèles et autres contenus soumis sont contrôlés pour détecter tout comportement potentiellement dangereux, tout accès inattendu aux données et d'autres risques de sécurité avant d'être acceptés.

Les paquets approuvés sont hébergés sur l'infrastructure de Macro Deck et signés cryptographiquement par le Store. Macro Deck vérifie cette signature lors de l'installation et avertit clairement lorsqu'une extension ou un autre paquet ne provient pas du canal de distribution de confiance du Store.

Comme le Store distribue lui-même le paquet vérifié au lieu de s'appuyer sur un téléchargement contrôlé par le développeur, un paquet approuvé ne peut pas être remplacé ou modifié en silence par son développeur sans repasser par le processus du Store.

L'installation manuelle et le développement d'extensions tierces restent possibles, mais les paquets situés hors du canal de distribution de confiance du Store se distinguent clairement des paquets signés par le Store.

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
