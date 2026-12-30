<p align="center">
  <img src="https://assets.macro-deck.app/branding/Macro%20Deck%20Icon.svg" alt="Macro Deck" width="180" />
</p>

<p align="center">
  <a href="../README.md">English</a> ·
  <a href="README.ar.md">العربية</a> ·
  <a href="README.cs.md">Čeština</a> ·
  <a href="README.de.md">Deutsch</a> ·
  <b>Español</b> ·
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

**Convierte tu teléfono, tu tablet o tu navegador web en una superficie de control para tu PC.**

Cambia de escena en OBS, silencia tu micrófono, controla tu música y ejecuta macros con un toque. Gratis y de código abierto para Windows, macOS y Linux. No hace falta ninguna app, funciona con cualquier navegador moderno.

<p align="center">
  Descargar para
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Pruébalo en tu navegador</a> ·
  <a href="https://macro-deck.app/">Sitio web</a> ·
  <a href="https://docs.macro-deck.app/guide/">Guía de usuario</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Un escritorio con Macro Deck en el monitor, un iPad y una pequeña pantalla táctil, todos mostrando el mismo deck con música, el reloj, el tiempo, un control deslizante de volumen y botones" width="900" />
</p>

## Instalación

Instala Macro Deck en el ordenador que quieres controlar:

- **Windows**: instalador o ZIP portátil
- **macOS**: macOS 14 o posterior en un Mac con chip de Apple
- **Linux**: repositorio APT para Debian y Ubuntu, paquete RPM o AppImage para otras distribuciones

Todas las descargas están en la [guía de instalación](https://docs.macro-deck.app/guide/installation/). Después, abre el deck en tu teléfono, tu tablet o cualquier otro dispositivo con navegador.

<details>
<summary>Instalar en Debian y Ubuntu con APT</summary>

Macro Deck está disponible desde su repositorio APT para sistemas x86 de 64 bits:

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

Después, las actualizaciones llegan con `sudo apt upgrade`. Usa `Suites: beta` para recibir también las versiones preliminares.

</details>

## Qué hace diferente a Macro Deck

### Qué puedes hacer

| Uso | Ejemplos | Integraciones incluidas |
| --- | --- | --- |
| Streaming | Cambiar de escena, mostrar u ocultar fuentes, silenciar el audio, seguir el chat | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Música y audio | Ver qué está sonando, pausar o saltar, cambiar el volumen, silenciar el micrófono | Spotify, YouTube Music Desktop App, Jellyfin, Sistema, Voicemeeter (Windows) |
| Chat de voz | Silenciar, ensordecer, entrar en un canal de voz o salir de él | Discord |
| Hogar inteligente | Controlar luces, persianas y termostatos, ejecutar escenas y scripts | Home Assistant |
| Control del PC | Abrir aplicaciones, pulsar teclas, mover el ratón, ejecutar comandos, bloquear o apagar el ordenador | Sistema, Teclado, Ratón, AutoHotkey (Windows) |
| Calendario y correo | Ver los próximos eventos y los correos sin leer | Google Calendar, Outlook Calendar, Correo (IMAP) |

Organiza tu deck en perfiles y carpetas, y llénalos con widgets como botones, controles deslizantes, relojes y gráficos. Los complementos del Macro Deck Store añaden más integraciones.

<p align="center">
  <img src="../.github/images/deck.webp" alt="El editor del deck de Macro Deck con botones, un reloj, un control deslizante de volumen, el tiempo, un reproductor de música y un gráfico del uso de la CPU" width="900" />
</p>

### Cliente web

Abre tu deck en un navegador en tu teléfono, tu tablet o tu ordenador. No hay que instalar nada en el dispositivo, solo tiene que estar en la misma red. El cliente web también funciona en overlays de juegos basados en el navegador.

Con HTTPS activado, también puedes instalar el cliente web como app (PWA).

### App Companion

La app Companion es una app nativa opcional para Android e iOS. Se compra una sola vez y apoya el desarrollo de Macro Deck.

| Plataforma | Descarga |
| --- | --- |
| Android | [Disponible en Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Descárgala en el App Store](https://apps.apple.com/app/id6810664560) |

### Un ecosistema de complementos con la seguridad como prioridad

Los complementos del Macro Deck Store se revisan antes de publicarse y el Store los firma. Macro Deck verifica la firma cuando instalas un complemento y te avisa antes de instalar uno sin firmar de otro origen.

## Desarrollar para Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck ofrece un SDK público de complementos, herramientas y documentación para crear complementos e integraciones.

- [Documentación para desarrolladores](https://docs.macro-deck.app/)
- [Plantilla de complemento](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Agent skills para agentes de programación](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Documentación técnica](../engineering/README.md)
- [Configuración del entorno de desarrollo](../engineering/development/setup.md)

## Contribuciones y comunidad

Las contribuciones y los comentarios son bienvenidos. Lee las [pautas de contribución](../CONTRIBUTING.md) antes de enviar cambios.

- [Issues de GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Comunidad de Discord](https://discord.macro-deck.app/)
- [Sitio web de Macro Deck](https://macro-deck.app/)

## Historial de estrellas

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Gráfico del historial de estrellas" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Licencia

Macro Deck es software de código abierto publicado bajo la [Apache License 2.0](../LICENSE). Consulta [NOTICE](../NOTICE) para ver avisos legales adicionales y [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) para ver los componentes de terceros que incluye Macro Deck y sus licencias.

## Marcas comerciales e identidad de marca

El nombre, el logotipo y los recursos de marca de Macro Deck no están cubiertos por la Apache License 2.0. Se otorgan bajo licencia
exclusivamente al proyecto Macro Deck. Los forks y otros productos derivados deben usar su propio nombre e identidad de marca
y sustituir el logotipo, los iconos y los demás recursos de marca. Consulta [NOTICE](../NOTICE).

## Agradecimientos especiales

JetBrains proporciona licencias que se usan para el desarrollo de Macro Deck.
