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
  <a href="README.nl.md">Nederlands</a> ·
  <a href="README.pl.md">Polski</a> ·
  <b>Português (Brasil)</b> ·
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

**Transforme seu celular, seu tablet ou seu navegador web em uma superfície de controle para o seu PC.**

Troque de cena no OBS, silencie o microfone, controle sua música e execute macros com um toque. Gratuito e de código aberto para Windows, macOS e Linux. Nenhum aplicativo é necessário, qualquer navegador moderno funciona.

<p align="center">
  Baixar para
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Experimente no navegador</a> ·
  <a href="https://macro-deck.app/">Site</a> ·
  <a href="https://docs.macro-deck.app/guide/">Guia do usuário</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Uma mesa com o Macro Deck no monitor, um iPad e uma pequena tela sensível ao toque, todos mostrando o mesmo deck com música, o relógio, o clima, um controle deslizante de volume e botões" width="900" />
</p>

## Instalação

Instale o Macro Deck no computador que deseja controlar:

- **Windows**: instalador ou ZIP portátil
- **macOS**: macOS 14 ou posterior em um Mac com chip Apple
- **Linux**: repositório APT para Debian e Ubuntu, pacote RPM ou AppImage para outras distribuições

Todos os downloads estão no [guia de instalação](https://docs.macro-deck.app/guide/installation/). Depois, abra o deck no celular, no tablet ou em qualquer outro dispositivo com navegador.

<details>
<summary>Instalar no Debian e no Ubuntu com APT</summary>

O Macro Deck está disponível no próprio repositório APT para sistemas x86 de 64 bits:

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

As atualizações passam a chegar com `sudo apt upgrade`. Use `Suites: beta` para receber também as versões de pré-lançamento.

</details>

## O que torna o Macro Deck diferente

### O que dá para fazer

| Uso | Exemplos | Integrações nativas |
| --- | --- | --- |
| Streaming | Trocar de cena, mostrar ou ocultar fontes, silenciar o áudio, acompanhar o chat | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Música e áudio | Ver o que está tocando, pausar ou pular, ajustar o volume, silenciar o microfone | Spotify, YouTube Music Desktop App, Jellyfin, Sistema, Voicemeeter (Windows) |
| Chat de voz | Silenciar o microfone, ensurdecer, entrar em um canal de voz ou sair dele | Discord |
| Casa inteligente | Controlar luzes, persianas e termostatos, executar cenas e scripts | Home Assistant |
| Controle do PC | Abrir aplicativos, pressionar teclas, mover o mouse, executar comandos, bloquear ou desligar o computador | Sistema, Teclado, Mouse, AutoHotkey (Windows) |
| Calendário e e-mail | Ver os próximos eventos e os e-mails não lidos | Google Calendar, Outlook Calendar, E-mail (IMAP) |

Organize seu deck em perfis e pastas e preencha-os com widgets como botões, controles deslizantes, relógios e gráficos. Os plugins da Loja do Macro Deck adicionam mais integrações.

<p align="center">
  <img src="../.github/images/deck.webp" alt="O editor de deck do Macro Deck com botões, um relógio, um controle deslizante de volume, o clima, um player de música e um gráfico de uso da CPU" width="900" />
</p>

### Cliente web

Abra seu deck em um navegador no celular, no tablet ou no computador. Não é preciso instalar nada no dispositivo, ele só precisa estar na mesma rede. O cliente web também funciona em overlays de jogos baseados em navegador.

Com HTTPS ativado, também é possível instalar o cliente web como aplicativo (PWA).

### Aplicativo complementar

O aplicativo complementar é um aplicativo nativo opcional para Android e iOS. É uma compra única e apoia o desenvolvimento do Macro Deck.

| Plataforma | Download |
| --- | --- |
| Android | [Disponível no Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Baixar na App Store](https://apps.apple.com/app/id6810664560) |

### Ecossistema de plugins com a segurança em primeiro lugar

Os plugins da Loja do Macro Deck são revisados antes da publicação e assinados pela Loja. O Macro Deck verifica a assinatura na instalação de um plugin e avisa antes de instalar um plugin não assinado de outra origem.

## Desenvolvendo para o Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

O Macro Deck oferece um SDK público de plugins, ferramentas e documentação para criar plugins e integrações.

- [Documentação para desenvolvedores](https://docs.macro-deck.app/)
- [Modelo de plugin](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Skills para agentes de programação](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Documentação de engenharia](../engineering/README.md)
- [Configuração do ambiente de desenvolvimento](../engineering/development/setup.md)

## Contribuição e comunidade

Contribuições e feedback são bem-vindos. Leia as [diretrizes de contribuição](../CONTRIBUTING.md) antes de enviar alterações.

- [Issues no GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Comunidade no Discord](https://discord.macro-deck.app/)
- [Site do Macro Deck](https://macro-deck.app/)

## Histórico de estrelas

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Gráfico do histórico de estrelas" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Licença

O Macro Deck é um software de código aberto licenciado sob a [Apache License 2.0](../LICENSE). Consulte o [NOTICE](../NOTICE) para avisos legais adicionais e o [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) para os componentes de terceiros incluídos no Macro Deck e suas licenças.

## Marcas registradas e identidade visual

O nome, o logotipo e os elementos de identidade visual do Macro Deck não são cobertos pela Apache License 2.0. Eles são licenciados exclusivamente para o projeto Macro Deck. Forks e outros produtos derivados devem usar nome e identidade visual próprios e substituir o logotipo, os ícones e os demais elementos de identidade visual. Consulte o [NOTICE](../NOTICE).

## Agradecimentos especiais

A JetBrains fornece licenças usadas no desenvolvimento do Macro Deck.
