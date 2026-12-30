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

**Превратите смартфон, планшет или веб-браузер в панель управления вашим ПК.**

Переключайте сцены OBS, выключайте микрофон, управляйте музыкой и запускайте макросы одним касанием. Бесплатно и с открытым исходным кодом для Windows, macOS и Linux. Приложение не требуется, подойдёт любой современный браузер.

<p align="center">
  Скачать для
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Попробовать в браузере</a> ·
  <a href="https://macro-deck.app/">Сайт</a> ·
  <a href="https://docs.macro-deck.app/guide/">Руководство пользователя</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Рабочий стол с Macro Deck на мониторе, iPad и небольшим сенсорным дисплеем — на всех одна и та же панель с музыкой, часами, погодой, ползунком громкости и кнопками" width="900" />
</p>

## Установка

Установите Macro Deck на компьютер, которым хотите управлять:

- **Windows**: установщик или портативный ZIP-архив
- **macOS**: macOS 14 или новее на Mac с чипом Apple
- **Linux**: APT-репозиторий для Debian и Ubuntu, пакет RPM или AppImage для других дистрибутивов

Все загрузки собраны в [руководстве по установке](https://docs.macro-deck.app/guide/installation/). Затем откройте панель на телефоне, планшете или любом другом устройстве с браузером.

<details>
<summary>Установка в Debian и Ubuntu через APT</summary>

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

</details>

## Чем отличается Macro Deck

### Что можно делать

| Назначение | Примеры | Встроенные интеграции |
| --- | --- | --- |
| Стриминг | Переключать сцены, показывать и скрывать источники, отключать звук, следить за чатом | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Музыка и звук | Видеть, что играет, ставить на паузу или пропускать, менять громкость, выключать микрофон | Spotify, YouTube Music Desktop App, Jellyfin, Система, Voicemeeter (Windows) |
| Голосовой чат | Выключать микрофон или звук в наушниках, входить в голосовой канал и выходить из него | Discord |
| Умный дом | Управлять светом, шторами и термостатами, запускать сцены и скрипты | Home Assistant |
| Управление ПК | Запускать приложения, нажимать клавиши, перемещать мышь, выполнять команды, блокировать или выключать компьютер | Система, Клавиатура, Мышь, AutoHotkey (Windows) |
| Календарь и почта | Видеть предстоящие события и непрочитанные письма | Google Calendar, Outlook Calendar, Почта (IMAP) |

Распределите панель по профилям и папкам и наполните их виджетами: кнопками, ползунками, часами и графиками. Плагины из Магазина Macro Deck добавляют другие интеграции.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Редактор панели Macro Deck с кнопками, часами, ползунком громкости, погодой, музыкальным проигрывателем и графиком загрузки процессора" width="900" />
</p>

### Веб-клиент

Откройте панель в браузере на телефоне, планшете или компьютере. На устройство ничего не нужно устанавливать, оно лишь должно быть в той же сети. Веб-клиент работает и в браузерных игровых оверлеях.

При включённом HTTPS веб-клиент также можно установить как приложение (PWA).

### Приложение Companion

Приложение Companion необязательно. Это нативное приложение для Android и iOS. Оно покупается один раз, и покупка поддерживает разработку Macro Deck.

| Платформа | Загрузка |
| --- | --- |
| Android | [Доступно в Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Загрузите в App Store](https://apps.apple.com/app/id6810664560) |

### Экосистема плагинов с приоритетом безопасности

Плагины в Магазине Macro Deck проверяются перед публикацией и подписываются Магазином. Macro Deck проверяет подпись при установке плагина и предупреждает перед установкой неподписанного плагина из другого источника.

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
