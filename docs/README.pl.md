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

**Telefon, tablet lub przeglądarka internetowa jako panel sterowania komputerem.**

Przełączanie scen w OBS, wyciszanie mikrofonu, sterowanie muzyką i uruchamianie makr jednym dotknięciem. Bezpłatny i open source dla systemów Windows, macOS i Linux. Żadna aplikacja nie jest potrzebna, wystarczy dowolna nowoczesna przeglądarka.

<p align="center">
  Pobierz dla
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Wypróbuj w przeglądarce</a> ·
  <a href="https://macro-deck.app/">Strona internetowa</a> ·
  <a href="https://docs.macro-deck.app/guide/">Podręcznik użytkownika</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Biurko z Macro Deckiem na monitorze, iPadem i małym wyświetlaczem dotykowym, na których widać ten sam deck z muzyką, zegarem, pogodą, suwakiem głośności i przyciskami" width="900" />
</p>

## Instalacja

Macro Deck należy zainstalować na komputerze, który ma być sterowany:

- **Windows**: instalator lub przenośny plik ZIP
- **macOS**: macOS 14 lub nowszy na Macu z układem Apple
- **Linux**: repozytorium APT dla Debiana i Ubuntu, pakiet RPM lub AppImage dla innych dystrybucji

Wszystkie pliki do pobrania są w [przewodniku instalacji](https://docs.macro-deck.app/guide/installation/). Następnie wystarczy otworzyć deck na telefonie, tablecie lub innym urządzeniu z przeglądarką.

<details>
<summary>Instalacja w systemach Debian i Ubuntu przez APT</summary>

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

</details>

## Co wyróżnia Macro Deck

### Co można zrobić

| Zastosowanie | Przykłady | Wbudowane integracje |
| --- | --- | --- |
| Streaming | Przełączanie scen, pokazywanie lub ukrywanie źródeł, wyciszanie dźwięku, śledzenie czatu | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Muzyka i dźwięk | Podgląd odtwarzanego utworu, wstrzymywanie lub pomijanie, zmiana głośności, wyciszanie mikrofonu | Spotify, YouTube Music Desktop App, Jellyfin, System, Voicemeeter (Windows) |
| Czat głosowy | Wyciszenie mikrofonu, ogłuszenie, dołączanie do kanału głosowego lub opuszczanie go | Discord |
| Inteligentny dom | Sterowanie światłami, roletami i termostatami, uruchamianie scen i skryptów | Home Assistant |
| Sterowanie komputerem | Uruchamianie aplikacji, naciskanie klawiszy, poruszanie myszą, wykonywanie poleceń, blokowanie lub wyłączanie komputera | System, Klawiatura, Mysz, AutoHotkey (Windows) |
| Kalendarz i e-mail | Podgląd nadchodzących wydarzeń i nieprzeczytanych wiadomości | Google Calendar, Outlook Calendar, E-mail (IMAP) |

Deck można uporządkować w profile i foldery, a następnie wypełnić widżetami, takimi jak przyciski, suwaki, zegary i wykresy. Wtyczki z Macro Deck Store dodają kolejne integracje.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Edytor decku w Macro Decku z przyciskami, zegarem, suwakiem głośności, pogodą, odtwarzaczem muzyki i wykresem użycia procesora" width="900" />
</p>

### Klient webowy

Deck otwiera się w przeglądarce na telefonie, tablecie lub komputerze. Na urządzeniu nie trzeba niczego instalować, musi ono tylko być w tej samej sieci. Klient webowy działa też w nakładkach do gier opartych na przeglądarce.

Po włączeniu HTTPS klienta webowego można też zainstalować jako aplikację (PWA).

### Aplikacja Companion

Aplikacja Companion to opcjonalna natywna aplikacja na Androida i iOS. Jej jednorazowy zakup wspiera rozwój Macro Deck.

| Platforma | Pobieranie |
| --- | --- |
| Android | [Pobierz z Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Pobierz z App Store](https://apps.apple.com/app/id6810664560) |

### Ekosystem wtyczek z bezpieczeństwem na pierwszym miejscu

Wtyczki w Macro Deck Store są sprawdzane przed publikacją i podpisywane przez Store. Macro Deck weryfikuje podpis podczas instalacji wtyczki i ostrzega przed zainstalowaniem niepodpisanej wtyczki z innego źródła.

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
