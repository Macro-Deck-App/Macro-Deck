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
  <b>Polski</b> ·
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

Macro Deck to open-source'owy panel makr dla systemów Windows, macOS i Linux, który pozwala tworzyć w pełni konfigurowalne powierzchnie sterowania dla własnych procesów pracy. Konfigurację można uporządkować w profile i foldery, a następnie wypełnić je interaktywnymi widżetami, takimi jak przyciski akcji, suwaki, sterowanie multimediami, wyświetlanie pogody i wiele więcej.

Macro Deck działa na telefonie, tablecie lub zgodnym sprzęcie i pozwala sterować aplikacjami, usługami i urządzeniami z jednego miejsca.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Biurko z Macro Deckiem na monitorze, iPadem i małym wyświetlaczem dotykowym, na których widać ten sam deck z muzyką, zegarem, pogodą, suwakiem głośności i przyciskami" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Strona internetowa</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Pobierz</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Podręcznik użytkownika</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Platformy

Host Macro Deck działa na systemach:

- Windows
- macOS
- Linux

### Debian i Ubuntu

Macro Deck jest dostępny w swoim repozytorium APT dla 64-bitowych systemów x86:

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

Aktualizacje są następnie instalowane przez `sudo apt upgrade`. Ustawienie `Suites: beta` pozwala otrzymywać także wersje przedpremierowe.
Pakiety dla systemów Windows, macOS i innych dystrybucji Linuksa są wymienione w
[przewodniku instalacji](https://docs.macro-deck.app/guide/installation/).

## Co wyróżnia Macro Deck

### Elastyczny z założenia

Można utworzyć wiele profili, uporządkować je za pomocą folderów i zbudować powierzchnie sterowania z interaktywnych widżetów. Widżety mogą być prostymi przyciskami akcji albo bardziej rozbudowanymi kontrolkami i wyświetlaczami, takimi jak suwaki, odtwarzacze multimediów, informacje o pogodzie i wiele więcej.

Procesy pracy można automatyzować, a obsługiwanymi aplikacjami, usługami i urządzeniami sterować przez wbudowane integracje. Macro Deck można też rozszerzać wtyczkami, korzystając z publicznego SDK i protokołu wtyczek.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Edytor decku w Macro Decku z przyciskami, zegarem, suwakiem głośności, pogodą, odtwarzaczem muzyki i wykresem użycia procesora" width="900" />
</p>

### Architektura webowa

Macro Deck opiera się na architekturze webowej. Konfigurację można ustawiać i obsługiwać z dowolnej nowoczesnej przeglądarki w sieci, w tym z nakładek do gier działających w przeglądarce.

Klient webowy może służyć bezpośrednio jako panel makr bez instalowania natywnej aplikacji Companion. Po włączeniu HTTPS można go też zainstalować jako PWA, co stanowi alternatywę dla urządzeń, na które natywna aplikacja Companion nie jest dostępna.

Natywne aplikacje Companion i zgodny sprzęt mogą łączyć się z tym samym hostem Macro Deck.

### Aplikacja Companion

Aplikacja Companion dla Macro Deck jest opcjonalna. To natywna alternatywa dla klienta webowego, która zapewnia lepszą wydajność i dodatkowe funkcje.

Aplikacja Companion jest dostępna za jednorazową opłatą licencyjną. Jej zakup bezpośrednio wspiera dalszy rozwój Macro Deck.

| Platforma | Pobieranie |
| --- | --- |
| Android | [Pobierz z Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Pobierz z App Store](https://apps.apple.com/app/id6810664560) |

### Ekosystem wtyczek z bezpieczeństwem na pierwszym miejscu

Treści udostępniane przez oficjalny Macro Deck Store są sprawdzane przed publikacją. Wtyczki, pakiety ikon, szablony i inne przesłane treści przed akceptacją są sprawdzane pod kątem potencjalnie szkodliwego działania, nieoczekiwanego dostępu do danych i innych zagrożeń bezpieczeństwa.

Zatwierdzone pakiety są hostowane na infrastrukturze Macro Deck i kryptograficznie podpisywane przez Store. Macro Deck weryfikuje ten podpis podczas instalacji i wyraźnie ostrzega, gdy wtyczka lub inny pakiet nie pochodzi z zaufanej ścieżki dystrybucji Store.

Ponieważ Store dystrybuuje sam sprawdzony pakiet, zamiast polegać na pobieraniu kontrolowanym przez dewelopera, deweloper nie może po cichu zastąpić ani zmodyfikować zatwierdzonego pakietu bez ponownego przejścia procesu Store.

Ręczna instalacja i tworzenie wtyczek firm trzecich pozostają możliwe, ale pakiety spoza zaufanej ścieżki dystrybucji Store są wyraźnie odróżnione od pakietów podpisanych przez Store.

## Tworzenie dla Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck udostępnia publiczne SDK wtyczek, narzędzia i dokumentację do tworzenia wtyczek i integracji.

- [Dokumentacja dla deweloperów](https://docs.macro-deck.app/)
- [Szablon wtyczki](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Umiejętności (agent skills) dla agentów programistycznych](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Dokumentacja techniczna](../engineering/README.md)
- [Konfiguracja środowiska deweloperskiego](../engineering/development/setup.md)

## Współtworzenie i społeczność

Wkład i opinie są mile widziane. Przed przesłaniem zmian należy zapoznać się z [zasadami współtworzenia](../CONTRIBUTING.md).

- [Zgłoszenia na GitHubie](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Społeczność na Discordzie](https://discord.macro-deck.app/)
- [Strona internetowa Macro Deck](https://macro-deck.app/)

## Historia gwiazdek

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Wykres historii gwiazdek" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Licencja

Macro Deck to oprogramowanie open source udostępniane na licencji [Apache License 2.0](../LICENSE). Dodatkowe informacje prawne znajdują się w pliku [NOTICE](../NOTICE), a komponenty firm trzecich zawarte w Macro Deck wraz z ich licencjami wymienia plik [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES).

## Znaki towarowe i identyfikacja wizualna

Nazwa, logo i elementy identyfikacji wizualnej Macro Deck nie są objęte licencją Apache License 2.0. Są one licencjonowane wyłącznie projektowi Macro Deck. Forki i inne produkty pochodne muszą używać własnej nazwy i identyfikacji wizualnej oraz zastąpić logo, ikony i inne elementy identyfikacji wizualnej. Zobacz [NOTICE](../NOTICE).

## Specjalne podziękowania

JetBrains udostępnia licencje wykorzystywane przy rozwoju Macro Deck.
