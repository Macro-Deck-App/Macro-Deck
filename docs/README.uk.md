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
  <a href="README.ru.md">Русский</a> ·
  <a href="README.tr.md">Türkçe</a> ·
  <b>Українська</b> ·
  <a href="README.zh.md">简体中文</a> ·
  <a href="README.zh-TW.md">繁體中文</a>
</p>

# Macro Deck

[![CI](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml/badge.svg?branch=main)](https://github.com/Macro-Deck-App/Macro-Deck/actions/workflows/ci.yml)
[![License](https://img.shields.io/github/license/Macro-Deck-App/Macro-Deck)](../LICENSE)
[![OpenSSF Baseline](https://www.bestpractices.dev/projects/15331/baseline)](https://www.bestpractices.dev/projects/15331)
[![Discord Chat](https://badgen.net/discord/online-members/FNndKDN8py)](https://discord.gg/FNndKDN8py)
![Platforms](https://badgen.net/static/platforms/Windows%20%C2%B7%20macOS%20%C2%B7%20Linux)

**Перетворіть смартфон, планшет або веб-браузер на панель керування вашим ПК.**

Перемикайте сцени OBS, вимикайте мікрофон, керуйте музикою та запускайте макроси одним дотиком. Безкоштовно та з відкритим кодом для Windows, macOS і Linux. Застосунок не потрібен, підійде будь-який сучасний браузер.

<p align="center">
  Завантажити для
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Спробувати у браузері</a> ·
  <a href="https://macro-deck.app/">Вебсайт</a> ·
  <a href="https://docs.macro-deck.app/guide/">Посібник користувача</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Робочий стіл із Macro Deck на моніторі, iPad і невеликим сенсорним дисплеєм — на всіх та сама панель із музикою, годинником, погодою, повзунком гучності та кнопками" width="900" />
</p>

## Встановлення

Встановіть Macro Deck на комп'ютер, яким хочете керувати:

- **Windows**: інсталятор або портативний ZIP-архів
- **macOS**: macOS 14 або новіша на Mac із чипом Apple
- **Linux**: APT-репозиторій для Debian і Ubuntu, пакет RPM або AppImage для інших дистрибутивів

Усі завантаження зібрано в [посібнику зі встановлення](https://docs.macro-deck.app/guide/installation/). Потім відкрийте панель на телефоні, планшеті або будь-якому іншому пристрої з браузером.

<details>
<summary>Встановлення в Debian і Ubuntu через APT</summary>

Macro Deck доступний у власному APT-репозиторії для 64-бітних систем x86:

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

Після цього оновлення надходять через `sudo apt upgrade`. Вкажіть `Suites: beta`, щоб отримувати також попередні випуски.

</details>

## Чим вирізняється Macro Deck

### Що можна робити

| Призначення | Приклади | Вбудовані інтеграції |
| --- | --- | --- |
| Стримінг | Перемикати сцени, показувати або приховувати джерела, вимикати звук, стежити за чатом | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Музика та звук | Бачити, що грає, ставити на паузу або пропускати, змінювати гучність, вимикати мікрофон | Spotify, YouTube Music Desktop App, Jellyfin, Система, Voicemeeter (Windows) |
| Голосовий чат | Вимикати мікрофон або звук, приєднуватися до голосового каналу чи виходити з нього | Discord |
| Розумний дім | Керувати світлом, жалюзі й термостатами, запускати сцени та скрипти | Home Assistant |
| Керування ПК | Запускати застосунки, натискати клавіші, рухати мишею, виконувати команди, блокувати або вимикати комп'ютер | Система, Клавіатура, Миша, AutoHotkey (Windows) |
| Календар і пошта | Бачити майбутні події та непрочитані листи | Google Calendar, Outlook Calendar, Пошта (IMAP) |

Розподіліть панель на профілі та папки й наповніть їх віджетами: кнопками, повзунками, годинниками та графіками. Плагіни з Магазину Macro Deck додають інші інтеграції.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Редактор панелі Macro Deck із кнопками, годинником, повзунком гучності, погодою, музичним програвачем і графіком завантаження процесора" width="900" />
</p>

### Веб-клієнт

Відкрийте панель у браузері на телефоні, планшеті або комп'ютері. На пристрій нічого не потрібно встановлювати, він лише має бути в тій самій мережі. Веб-клієнт працює і в браузерних ігрових оверлеях.

Якщо ввімкнено HTTPS, веб-клієнт також можна встановити як застосунок (PWA).

### Супутній застосунок

Супутній застосунок необов'язковий. Це нативний застосунок для Android та iOS. Він купується один раз, і покупка підтримує розробку Macro Deck.

| Платформа | Завантаження |
| --- | --- |
| Android | [Завантажте з Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Завантажте в App Store](https://apps.apple.com/app/id6810664560) |

### Екосистема плагінів із пріоритетом безпеки

Плагіни в Магазині Macro Deck перевіряються перед публікацією та підписуються Магазином. Macro Deck перевіряє підпис під час встановлення плагіна й попереджає перед встановленням непідписаного плагіна з іншого джерела.

## Розробка для Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck надає публічний SDK для плагінів, інструменти та документацію для створення плагінів та інтеграцій.

- [Документація для розробників](https://docs.macro-deck.app/)
- [Шаблон плагіна](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Навички для агентів програмування](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Інженерна документація](../engineering/README.md)
- [Налаштування середовища розробки](../engineering/development/setup.md)

## Участь і спільнота

Ми раді вашому внеску та відгукам. Будь ласка, прочитайте [настанови щодо участі](../CONTRIBUTING.md), перш ніж надсилати зміни.

- [Задачі на GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Спільнота в Discord](https://discord.macro-deck.app/)
- [Вебсайт Macro Deck](https://macro-deck.app/)

## Історія зірок

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Графік історії зірок" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Ліцензія

Macro Deck — програмне забезпечення з відкритим кодом, що розповсюджується за ліцензією [Apache License 2.0](../LICENSE). Додаткові юридичні повідомлення наведено у файлі [NOTICE](../NOTICE), а сторонні компоненти, що входять до складу Macro Deck, та їхні ліцензії — у файлі [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES).

## Торговельні марки та фірмовий стиль

Назва, логотип і елементи фірмового стилю Macro Deck не підпадають під дію Apache License 2.0. Вони
ліцензовані виключно проєкту Macro Deck. Форки та інші похідні продукти мають використовувати власну назву
та фірмовий стиль, а також замінити логотип, значки та інші елементи фірмового стилю. Див. [NOTICE](../NOTICE).

## Особлива подяка

JetBrains надає ліцензії, які використовуються для розробки Macro Deck.
