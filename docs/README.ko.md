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

Macro Deck은 Windows, macOS, Linux용 오픈 소스 매크로 패드로, 작업 흐름에 맞게 자유롭게 구성할 수 있는 컨트롤 화면을 만들 수 있습니다. 구성을 프로필과 폴더로 정리한 다음, 액션 버튼, 슬라이더, 미디어 컨트롤, 날씨 표시 등 다양한 대화형 위젯으로 채워 보세요.

휴대폰, 태블릿 또는 호환 하드웨어에서 Macro Deck을 사용해 애플리케이션, 서비스, 기기를 한곳에서 제어할 수 있습니다.

<p align="center">
  <img src="../.github/images/setup.webp" alt="모니터, iPad, 소형 터치 디스플레이에 Macro Deck이 표시된 책상. 모든 화면에 음악, 시계, 날씨, 볼륨 슬라이더, 버튼이 있는 같은 덱이 보입니다" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>웹사이트</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>다운로드</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>사용자 가이드</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## 플랫폼

Macro Deck 호스트는 다음 플랫폼에서 실행됩니다.

- Windows
- macOS
- Linux

### Debian 및 Ubuntu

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
Windows, macOS 및 기타 Linux 배포판용 패키지는
[설치 가이드](https://docs.macro-deck.app/guide/installation/)에 나와 있습니다.

## Macro Deck의 차별점

### 유연한 설계

여러 프로필을 만들고 폴더로 정리한 다음, 대화형 위젯으로 컨트롤 화면을 구성하세요. 위젯은 간단한 액션 버튼일 수도 있고, 슬라이더, 미디어 플레이어, 날씨 정보 등 더 풍부한 컨트롤과 표시 요소일 수도 있습니다.

내장 연동을 통해 작업 흐름을 자동화하고 지원되는 애플리케이션, 서비스, 기기를 제어하거나, 공개 플러그인 SDK와 프로토콜을 사용해 플러그인으로 Macro Deck을 확장할 수 있습니다.

<p align="center">
  <img src="../.github/images/deck.webp" alt="버튼, 시계, 볼륨 슬라이더, 날씨, 음악 플레이어, CPU 사용량 그래프가 있는 Macro Deck 덱 편집기" width="900" />
</p>

### 웹 기반 아키텍처

Macro Deck은 웹 기반 아키텍처로 만들어졌습니다. 브라우저 기반 게임 오버레이를 포함해 네트워크 안의 최신 브라우저라면 어디서든 구성을 설정하고 제어할 수 있습니다.

웹 클라이언트는 네이티브 컴패니언 앱을 설치하지 않고도 바로 매크로 패드로 사용할 수 있습니다. HTTPS를 사용하면 PWA로 설치할 수도 있어, 네이티브 컴패니언 앱을 사용할 수 없는 기기에서 대안이 됩니다.

네이티브 컴패니언 앱과 호환 하드웨어도 같은 Macro Deck 호스트에 연결할 수 있습니다.

### 컴패니언 앱

Macro Deck 컴패니언 앱은 선택 사항입니다. 웹 클라이언트를 대신하는 네이티브 앱으로, 더 나은 성능과 추가 기능을 제공합니다.

컴패니언 앱은 일회성 라이선스 요금으로 이용할 수 있습니다. 구매하시면 Macro Deck의 지속적인 개발을 직접 지원하게 됩니다.

| 플랫폼 | 다운로드 |
| --- | --- |
| Android | [Google Play에서 다운로드](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store에서 다운로드](https://apps.apple.com/app/id6810664560) |

### 보안을 우선하는 플러그인 생태계

공식 Macro Deck 스토어를 통해 배포되는 콘텐츠는 게시 전에 검토를 거칩니다. 플러그인, 아이콘 팩, 템플릿 및 기타 제출된 콘텐츠는 승인되기 전에 잠재적으로 유해한 동작, 예상치 못한 데이터 접근 및 기타 보안 위험이 있는지 검사합니다.

승인된 패키지는 Macro Deck 인프라에서 호스팅되며 스토어가 암호학적으로 서명합니다. Macro Deck은 설치 중에 이 서명을 확인하고, 플러그인이나 기타 패키지가 신뢰할 수 있는 스토어 배포 경로에서 온 것이 아니면 분명하게 경고합니다.

스토어는 개발자가 관리하는 다운로드에 의존하지 않고 검토된 패키지 자체를 배포하므로, 승인된 패키지는 스토어 절차를 다시 거치지 않고는 개발자가 몰래 교체하거나 수정할 수 없습니다.

타사 플러그인의 수동 설치와 개발은 여전히 가능하지만, 신뢰할 수 있는 스토어 배포 경로 밖의 패키지는 스토어에서 서명한 패키지와 분명하게 구별됩니다.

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
