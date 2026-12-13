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
  <a href="README.pt-BR.md">Português (Brasil)</a> ·
  <b>Русский</b> ·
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

Macro Deck — это макропанель с открытым исходным кодом для Windows, macOS и Linux, позволяющая создавать полностью настраиваемые панели управления для ваших рабочих процессов. Распределите свою конфигурацию по профилям и папкам, а затем наполните их интерактивными виджетами: кнопками действий, ползунками, элементами управления воспроизведением, отображением погоды и многим другим.

Используйте Macro Deck с телефона, планшета или совместимого оборудования, чтобы управлять приложениями, сервисами и устройствами из одного места.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Рабочий стол с Macro Deck на мониторе, iPad и небольшим сенсорным дисплеем — на всех одна и та же панель с музыкой, часами, погодой, ползунком громкости и кнопками" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Сайт</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Скачать</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Руководство пользователя</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Платформы

Хост Macro Deck работает на:

- Windows
- macOS
- Linux

### Debian и Ubuntu

Macro Deck доступен в собственном APT-репозитории для 64-битных систем x86:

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

После этого обновления устанавливаются командой `sudo apt upgrade`. Укажите `Suites: beta`, чтобы получать также предварительные версии.
Пакеты для Windows, macOS и других дистрибутивов Linux перечислены в
[руководстве по установке](https://docs.macro-deck.app/guide/installation/).

## Чем отличается Macro Deck

### Гибкость по замыслу

Создавайте несколько профилей, упорядочивайте их с помощью папок и собирайте панели управления из интерактивных виджетов. Виджеты могут быть простыми кнопками действий или более функциональными элементами управления и отображения: ползунками, медиаплеерами, информацией о погоде и многим другим.

Автоматизируйте рабочие процессы и управляйте поддерживаемыми приложениями, сервисами и устройствами через встроенные интеграции или расширяйте Macro Deck плагинами с помощью публичного SDK и протокола для плагинов.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Редактор панели Macro Deck с кнопками, часами, ползунком громкости, погодой, музыкальным проигрывателем и графиком загрузки процессора" width="900" />
</p>

### Веб-архитектура

Macro Deck построен на веб-архитектуре. Настраивайте свою конфигурацию и управляйте ею из любого современного браузера в вашей сети, в том числе из браузерных игровых оверлеев.

Веб-клиент можно использовать непосредственно как макропанель, не устанавливая нативное приложение Companion. При включённом HTTPS его также можно установить как PWA — это альтернатива для устройств, для которых нативное приложение Companion недоступно.

Нативные приложения Companion и совместимое оборудование могут подключаться к одному и тому же хосту Macro Deck.

### Приложение Companion

Приложение Companion для Macro Deck необязательно. Это нативная альтернатива веб-клиенту, которая обеспечивает более высокую производительность и дополнительные возможности.

Приложение Companion доступно за единоразовую плату за лицензию. Покупая его, вы напрямую поддерживаете дальнейшую разработку Macro Deck.

| Платформа | Загрузка |
| --- | --- |
| Android | [Доступно в Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Загрузите в App Store](https://apps.apple.com/app/id6810664560) |

### Экосистема плагинов с приоритетом безопасности

Содержимое, распространяемое через официальный Магазин Macro Deck, проверяется перед публикацией. Плагины, наборы значков, шаблоны и другое отправленное содержимое проверяются на потенциально вредоносное поведение, неожиданный доступ к данным и другие угрозы безопасности, прежде чем их примут.

Одобренные пакеты размещаются в инфраструктуре Macro Deck и криптографически подписываются Магазином. Macro Deck проверяет эту подпись при установке и явно предупреждает, если плагин или другой пакет получен не по доверенному каналу распространения Магазина.

Поскольку Магазин распространяет сам проверенный пакет, а не полагается на загрузку, контролируемую разработчиком, разработчик не может незаметно заменить или изменить одобренный пакет, не пройдя процесс Магазина заново.

Ручная установка и разработка сторонних плагинов по-прежнему возможны, но пакеты, полученные не по доверенному каналу распространения Магазина, явно отличаются от пакетов, подписанных Магазином.

## Разработка для Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck предоставляет публичный SDK для плагинов, инструменты и документацию для создания плагинов и интеграций.

- [Документация для разработчиков](https://docs.macro-deck.app/)
- [Шаблон плагина](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Навыки для агентов программирования](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Инженерная документация](../engineering/README.md)
- [Настройка среды разработки](../engineering/development/setup.md)

## Участие и сообщество

Мы рады вашему вкладу и отзывам. Пожалуйста, прочитайте [руководство по участию](../CONTRIBUTING.md), прежде чем отправлять изменения.

- [Задачи на GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Сообщество в Discord](https://discord.macro-deck.app/)
- [Сайт Macro Deck](https://macro-deck.app/)

## История звёзд

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="График истории звёзд" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Лицензия

Macro Deck — программное обеспечение с открытым исходным кодом, распространяемое по лицензии [Apache License 2.0](../LICENSE). Дополнительные юридические уведомления приведены в файле [NOTICE](../NOTICE), а сторонние компоненты, входящие в состав Macro Deck, и их лицензии — в файле [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES).

## Товарные знаки и фирменный стиль

Название, логотип и элементы фирменного стиля Macro Deck не подпадают под действие Apache License 2.0. Они
лицензированы исключительно проекту Macro Deck. Форки и другие производные продукты должны использовать собственное
название и фирменный стиль, а также заменить логотип, значки и другие элементы фирменного стиля. См. [NOTICE](../NOTICE).

## Особая благодарность

JetBrains предоставляет лицензии, используемые при разработке Macro Deck.
