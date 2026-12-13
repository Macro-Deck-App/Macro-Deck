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

Macro Deck es el macro pad de código abierto para Windows, macOS y Linux que te permite crear superficies de control totalmente personalizables para tus flujos de trabajo. Organiza tu configuración en perfiles y carpetas, y luego llénalos con widgets interactivos como botones de acción, controles deslizantes, controles multimedia, indicadores del tiempo y mucho más.

Usa Macro Deck desde tu teléfono, tu tableta o hardware compatible para controlar aplicaciones, servicios y dispositivos desde un solo lugar.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Un escritorio con Macro Deck en el monitor, un iPad y una pequeña pantalla táctil, todos mostrando el mismo deck con música, el reloj, el tiempo, un control deslizante de volumen y botones" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Sitio web</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Descargar</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Guía de usuario</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Plataformas

El host de Macro Deck funciona en:

- Windows
- macOS
- Linux

### Debian y Ubuntu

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
Los paquetes para Windows, macOS y otras distribuciones de Linux aparecen en la
[guía de instalación](https://docs.macro-deck.app/guide/installation/).

## Qué hace diferente a Macro Deck

### Flexible por diseño

Crea varios perfiles, organízalos en carpetas y construye tus superficies de control con widgets interactivos. Los widgets pueden ser simples botones de acción o controles e indicadores más completos, como controles deslizantes, reproductores multimedia, información del tiempo y mucho más.

Automatiza flujos de trabajo y controla aplicaciones, servicios y dispositivos compatibles mediante las integraciones incluidas, o amplía Macro Deck con complementos usando el SDK de complementos y el protocolo públicos.

<p align="center">
  <img src="../.github/images/deck.webp" alt="El editor del deck de Macro Deck con botones, un reloj, un control deslizante de volumen, el tiempo, un reproductor de música y un gráfico del uso de la CPU" width="900" />
</p>

### Arquitectura basada en la web

Macro Deck está construido en torno a una arquitectura basada en la web. Configura y controla tu configuración desde cualquier navegador moderno de tu red, incluidos los overlays de juegos basados en el navegador.

El cliente web puede usarse directamente como macro pad sin instalar una app Companion nativa. Con HTTPS activado, también puede instalarse como PWA, lo que ofrece una alternativa para los dispositivos en los que no hay una app Companion nativa disponible.

Las apps Companion nativas y el hardware compatible pueden conectarse al mismo host de Macro Deck.

### App Companion

La app Companion de Macro Deck es opcional. Es una alternativa nativa al cliente web que ofrece un mejor rendimiento y funciones adicionales.

La app Companion está disponible por un pago único de licencia. Al comprarla apoyas directamente el desarrollo continuo de Macro Deck.

| Plataforma | Descarga |
| --- | --- |
| Android | [Disponible en Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Descárgala en el App Store](https://apps.apple.com/app/id6810664560) |

### Un ecosistema de complementos con la seguridad como prioridad

El contenido distribuido a través del Macro Deck Store oficial se revisa antes de su publicación. Los complementos, paquetes de iconos, plantillas y demás contenido enviado se comprueban en busca de comportamientos potencialmente dañinos, accesos inesperados a datos y otros riesgos de seguridad antes de ser aceptados.

Los paquetes aprobados se alojan en la infraestructura de Macro Deck y el Store los firma criptográficamente. Macro Deck verifica esta firma durante la instalación y avisa claramente cuando un complemento u otro paquete no procede del canal de distribución de confianza del Store.

Como el Store distribuye el propio paquete revisado en lugar de depender de una descarga controlada por el desarrollador, un paquete aprobado no puede ser sustituido ni modificado discretamente por su desarrollador sin volver a pasar por el proceso del Store.

La instalación manual y el desarrollo de complementos de terceros siguen siendo posibles, pero los paquetes que están fuera del canal de distribución de confianza del Store se distinguen claramente de los paquetes firmados por el Store.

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
