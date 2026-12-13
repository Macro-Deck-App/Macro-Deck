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

Macro Deck é o macro pad de código aberto para Windows, macOS e Linux que permite criar superfícies de controle totalmente personalizáveis para seus fluxos de trabalho. Organize sua configuração em perfis e pastas e depois preencha-os com widgets interativos, como botões de ação, controles deslizantes, controles de mídia, exibições do clima e muito mais.

Use o Macro Deck no celular, no tablet ou em hardware compatível para controlar aplicativos, serviços e dispositivos de um só lugar.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Uma mesa com o Macro Deck no monitor, um iPad e uma pequena tela sensível ao toque, todos mostrando o mesmo deck com música, o relógio, o clima, um controle deslizante de volume e botões" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Site</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Baixar</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Guia do usuário</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Plataformas

O host do Macro Deck roda em:

- Windows
- macOS
- Linux

### Debian e Ubuntu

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
Os pacotes para Windows, macOS e outras distribuições Linux estão listados no
[guia de instalação](https://docs.macro-deck.app/guide/installation/).

## O que torna o Macro Deck diferente

### Flexível por natureza

Crie vários perfis, organize-os em pastas e monte suas superfícies de controle com widgets interativos. Os widgets podem ser simples botões de ação ou controles e exibições mais completos, como controles deslizantes, players de mídia, informações do clima e muito mais.

Automatize fluxos de trabalho e controle aplicativos, serviços e dispositivos compatíveis por meio das integrações nativas, ou estenda o Macro Deck com plugins usando o SDK e o protocolo públicos de plugins.

<p align="center">
  <img src="../.github/images/deck.webp" alt="O editor de deck do Macro Deck com botões, um relógio, um controle deslizante de volume, o clima, um player de música e um gráfico de uso da CPU" width="900" />
</p>

### Arquitetura baseada na web

O Macro Deck é construído sobre uma arquitetura baseada na web. Configure e controle sua configuração a partir de qualquer navegador moderno da sua rede, incluindo overlays de jogos baseados em navegador.

O cliente web pode ser usado diretamente como macro pad, sem instalar um aplicativo complementar nativo. Com HTTPS ativado, ele também pode ser instalado como PWA, oferecendo uma alternativa para dispositivos em que não há aplicativo complementar nativo disponível.

Aplicativos complementares nativos e hardware compatível podem se conectar ao mesmo host do Macro Deck.

### Aplicativo complementar

O aplicativo complementar do Macro Deck é opcional. Ele é uma alternativa nativa ao cliente web, com melhor desempenho e recursos adicionais.

O aplicativo complementar está disponível mediante uma taxa de licença única. Comprá-lo apoia diretamente o desenvolvimento contínuo do Macro Deck.

| Plataforma | Download |
| --- | --- |
| Android | [Disponível no Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Baixar na App Store](https://apps.apple.com/app/id6810664560) |

### Ecossistema de plugins com a segurança em primeiro lugar

O conteúdo distribuído pela Loja oficial do Macro Deck é revisado antes da publicação. Plugins, pacotes de ícones, modelos e outros conteúdos enviados são verificados quanto a comportamentos potencialmente nocivos, acessos inesperados a dados e outros riscos de segurança antes de serem aceitos.

Os pacotes aprovados ficam hospedados na infraestrutura do Macro Deck e são assinados criptograficamente pela Loja. O Macro Deck verifica essa assinatura durante a instalação e avisa claramente quando um plugin ou outro pacote não vem do canal de distribuição confiável da Loja.

Como a própria Loja distribui o pacote revisado, em vez de depender de um download controlado pelo desenvolvedor, um pacote aprovado não pode ser substituído ou modificado silenciosamente pelo desenvolvedor sem passar de novo pelo processo da Loja.

A instalação manual e o desenvolvimento de plugins de terceiros continuam possíveis, mas os pacotes fora do canal de distribuição confiável da Loja são claramente distinguíveis dos pacotes assinados pela Loja.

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
