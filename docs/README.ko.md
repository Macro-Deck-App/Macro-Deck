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
  <b>한국어</b> ·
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

**스마트폰, 태블릿, 웹 브라우저를 PC 컨트롤 화면으로 바꿔 보세요.**

한 번의 탭으로 OBS 장면을 전환하고, 마이크를 음소거하고, 음악을 제어하고, 매크로를 실행하세요. Windows, macOS, Linux용 무료 오픈 소스입니다. 앱이 필요 없으며 최신 브라우저라면 모두 사용할 수 있습니다.

<p align="center">
  다운로드:
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">브라우저에서 체험하기</a> ·
  <a href="https://macro-deck.app/">웹사이트</a> ·
  <a href="https://docs.macro-deck.app/guide/">사용자 가이드</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="모니터, iPad, 소형 터치 디스플레이에 Macro Deck이 표시된 책상. 모든 화면에 음악, 시계, 날씨, 볼륨 슬라이더, 버튼이 있는 같은 덱이 보입니다" width="900" />
</p>

## 설치

제어하려는 컴퓨터에 Macro Deck을 설치하세요.

- **Windows**: 설치 프로그램 또는 포터블 ZIP
- **macOS**: Apple 칩이 탑재된 Mac의 macOS 14 이상
- **Linux**: Debian 및 Ubuntu용 APT 저장소, 기타 배포판용 RPM 패키지 또는 AppImage

모든 다운로드는 [설치 가이드](https://docs.macro-deck.app/guide/installation/)에 있습니다. 설치한 다음 휴대폰, 태블릿 또는 브라우저가 있는 다른 기기에서 덱을 여세요.

<details>
<summary>Debian 및 Ubuntu에 APT로 설치</summary>

Macro Deck은 64비트 x86 시스템용 APT 저장소에서 제공됩니다.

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

이후 업데이트는 `sudo apt upgrade`로 받을 수 있습니다. 사전 릴리스도 받으려면 `Suites: beta`를 사용하세요.

</details>

## Macro Deck의 차별점

### 할 수 있는 일

| 용도 | 예시 | 내장 연동 |
| --- | --- | --- |
| 방송 | 장면 전환, 소스 표시 및 숨기기, 오디오 음소거, 채팅 확인 | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| 음악 및 오디오 | 재생 중인 곡 확인, 일시 정지 및 건너뛰기, 음량 변경, 마이크 음소거 | Spotify, YouTube Music Desktop App, Jellyfin, 시스템, Voicemeeter (Windows) |
| 음성 채팅 | 마이크 음소거, 스피커 끄기, 음성 채널 참가 및 나가기 | Discord |
| 스마트 홈 | 조명, 블라인드, 온도 조절기 제어, 장면 및 스크립트 실행 | Home Assistant |
| PC 제어 | 앱 실행, 키 입력, 마우스 이동, 명령 실행, 컴퓨터 잠금 및 종료 | 시스템, 키보드, 마우스, AutoHotkey (Windows) |
| 캘린더 및 이메일 | 예정된 일정과 읽지 않은 이메일 확인 | Google Calendar, Outlook Calendar, 이메일(IMAP) |

덱을 프로필과 폴더로 정리하고 버튼, 슬라이더, 시계, 그래프 같은 위젯으로 채워 보세요. Macro Deck 스토어의 플러그인으로 더 많은 연동을 추가할 수 있습니다.

<p align="center">
  <img src="../.github/images/deck.webp" alt="버튼, 시계, 볼륨 슬라이더, 날씨, 음악 플레이어, CPU 사용량 그래프가 있는 Macro Deck 덱 편집기" width="900" />
</p>

### 웹 클라이언트

휴대폰, 태블릿 또는 컴퓨터의 브라우저에서 덱을 여세요. 기기에 아무것도 설치할 필요가 없으며 같은 네트워크에 있기만 하면 됩니다. 웹 클라이언트는 브라우저 기반 게임 오버레이에서도 작동합니다.

HTTPS를 사용하면 웹 클라이언트를 앱(PWA)으로 설치할 수도 있습니다.

### 컴패니언 앱

컴패니언 앱은 Android와 iOS용 네이티브 앱으로, 선택 사항입니다. 한 번만 구매하면 되며, 구매는 Macro Deck 개발에 도움이 됩니다.

| 플랫폼 | 다운로드 |
| --- | --- |
| Android | [Google Play에서 다운로드](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store에서 다운로드](https://apps.apple.com/app/id6810664560) |

### 보안을 우선하는 플러그인 생태계

Macro Deck 스토어의 플러그인은 게시 전에 검토를 거치고 스토어가 서명합니다. Macro Deck은 플러그인을 설치할 때 서명을 확인하고, 다른 곳에서 받은 서명되지 않은 플러그인을 설치하기 전에 경고합니다.

## Macro Deck용 개발

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck은 플러그인과 연동을 만들기 위한 공개 플러그인 SDK, 도구 및 문서를 제공합니다.

- [개발자 문서](https://docs.macro-deck.app/)
- [플러그인 템플릿](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [코딩 에이전트용 에이전트 스킬](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [엔지니어링 문서](../engineering/README.md)
- [개발 환경 설정](../engineering/development/setup.md)

## 기여 및 커뮤니티

기여와 피드백을 환영합니다. 변경 사항을 제출하기 전에 [기여 가이드라인](../CONTRIBUTING.md)을 읽어 주세요.

- [GitHub 이슈](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord 커뮤니티](https://discord.macro-deck.app/)
- [Macro Deck 웹사이트](https://macro-deck.app/)

## 스타 기록

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="스타 기록 차트" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## 라이선스

Macro Deck은 [Apache License 2.0](../LICENSE)에 따라 라이선스가 부여된 오픈 소스 소프트웨어입니다. 추가 법적 고지는 [NOTICE](../NOTICE)를, Macro Deck에 포함된 타사 구성 요소와 그 라이선스는 [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES)를 참조하세요.

## 상표 및 브랜딩

Macro Deck 이름, 로고 및 브랜딩 자산은 Apache License 2.0의 적용 대상이 아닙니다. 이들은 Macro Deck 프로젝트에만 독점적으로 라이선스가 부여됩니다. 포크 및 기타 파생 제품은 자체 이름과 브랜딩을 사용해야 하며, 로고, 아이콘 및 기타 브랜딩 자산을 교체해야 합니다. [NOTICE](../NOTICE)를 참조하세요.

## 특별 감사

JetBrains는 Macro Deck 개발에 사용되는 라이선스를 제공합니다.
