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

Macro Deck — це макропанель із відкритим кодом для Windows, macOS і Linux, яка дає змогу створювати повністю налаштовувані панелі керування для ваших робочих процесів. Розподіліть свою конфігурацію на профілі та папки, а потім наповніть їх інтерактивними віджетами: кнопками дій, повзунками, елементами керування відтворенням, відображенням погоди та багато чим іншим.

Використовуйте Macro Deck із телефона, планшета або сумісного обладнання, щоб керувати застосунками, сервісами та пристроями з одного місця.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Робочий стіл із Macro Deck на моніторі, iPad і невеликим сенсорним дисплеєм — на всіх та сама панель із музикою, годинником, погодою, повзунком гучності та кнопками" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Вебсайт</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Завантажити</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Посібник користувача</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Платформи

Хост Macro Deck працює на:

- Windows
- macOS
- Linux

### Debian і Ubuntu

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
Пакети для Windows, macOS та інших дистрибутивів Linux наведено в
[посібнику зі встановлення](https://docs.macro-deck.app/guide/installation/).

## Чим вирізняється Macro Deck

### Гнучкість за задумом

Створюйте кілька профілів, упорядковуйте їх за допомогою папок і збирайте панелі керування з інтерактивних віджетів. Віджети можуть бути простими кнопками дій або багатшими елементами керування та відображення: повзунками, медіаплеєрами, інформацією про погоду тощо.

Автоматизуйте робочі процеси й керуйте підтримуваними застосунками, сервісами та пристроями через вбудовані інтеграції або розширюйте Macro Deck плагінами за допомогою публічного SDK і протоколу для плагінів.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Редактор панелі Macro Deck із кнопками, годинником, повзунком гучності, погодою, музичним програвачем і графіком завантаження процесора" width="900" />
</p>

### Вебархітектура

Macro Deck побудовано на вебархітектурі. Налаштовуйте свою конфігурацію та керуйте нею з будь-якого сучасного браузера у вашій мережі, зокрема з браузерних ігрових оверлеїв.

Веб-клієнт можна використовувати безпосередньо як макропанель, не встановлюючи нативний супутній застосунок. Якщо ввімкнено HTTPS, його також можна встановити як PWA — це альтернатива для пристроїв, для яких нативний супутній застосунок недоступний.

Нативні супутні застосунки та сумісне обладнання можуть під'єднуватися до того самого хоста Macro Deck.

### Супутній застосунок

Супутній застосунок Macro Deck необов'язковий. Це нативна альтернатива веб-клієнту, яка забезпечує кращу продуктивність і додаткові можливості.

Супутній застосунок доступний за одноразову плату за ліцензію. Купуючи його, ви безпосередньо підтримуєте подальшу розробку Macro Deck.

| Платформа | Завантаження |
| --- | --- |
| Android | [Завантажте з Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Завантажте в App Store](https://apps.apple.com/app/id6810664560) |

### Екосистема плагінів із пріоритетом безпеки

Вміст, що поширюється через офіційний Магазин Macro Deck, перевіряється перед публікацією. Плагіни, набори значків, шаблони та інший надісланий вміст перевіряються на потенційно шкідливу поведінку, неочікуваний доступ до даних та інші загрози безпеці, перш ніж їх буде прийнято.

Схвалені пакети розміщуються в інфраструктурі Macro Deck і криптографічно підписуються Магазином. Macro Deck перевіряє цей підпис під час встановлення та чітко попереджає, якщо плагін або інший пакет отримано не через довірений канал поширення Магазину.

Оскільки Магазин поширює сам перевірений пакет, а не покладається на завантаження, яке контролює розробник, розробник не може непомітно замінити чи змінити схвалений пакет, не пройшовши процес Магазину знову.

Ручне встановлення та розробка сторонніх плагінів і надалі можливі, але пакети, отримані не через довірений канал поширення Магазину, чітко відрізняються від пакетів, підписаних Магазином.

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
