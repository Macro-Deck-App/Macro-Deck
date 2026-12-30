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
  <b>Türkçe</b> ·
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

**Telefonunuzu, tabletinizi veya web tarayıcınızı bilgisayarınız için bir kontrol yüzeyine dönüştürün.**

Tek dokunuşla OBS sahnelerini değiştirin, mikrofonunuzu sessize alın, müziğinizi kontrol edin ve makroları çalıştırın. Windows, macOS ve Linux için ücretsiz ve açık kaynaklıdır. Uygulama gerekmez, herhangi bir modern tarayıcı yeterlidir.

<p align="center">
  İndir:
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Tarayıcıda deneyin</a> ·
  <a href="https://macro-deck.app/">Web sitesi</a> ·
  <a href="https://docs.macro-deck.app/guide/">Kullanıcı kılavuzu</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Monitörde Macro Deck, bir iPad ve küçük bir dokunmatik ekran bulunan bir masa; hepsi müzik, saat, hava durumu, ses düzeyi kaydırıcısı ve düğmelerden oluşan aynı deck'i gösteriyor" width="900" />
</p>

## Kurulum

Macro Deck'i kontrol etmek istediğiniz bilgisayara kurun:

- **Windows**: yükleyici veya taşınabilir ZIP
- **macOS**: Apple çipli bir Mac'te macOS 14 veya üzeri
- **Linux**: Debian ve Ubuntu için APT deposu, diğer dağıtımlar için RPM paketi veya AppImage

Tüm indirmeler [kurulum kılavuzunda](https://docs.macro-deck.app/guide/installation/) bulunur. Ardından deck'i telefonunuzda, tabletinizde veya tarayıcısı olan başka bir aygıtta açın.

<details>
<summary>Debian ve Ubuntu'da APT ile kurulum</summary>

Macro Deck, 64 bit x86 sistemler için kendi APT deposundan edinilebilir:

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

Güncellemeler bundan sonra `sudo apt upgrade` ile gelir. Ön sürümleri de almak için `Suites: beta` kullanın.

</details>

## Macro Deck'i farklı kılan nedir

### Neler yapabilirsiniz

| Kullanım alanı | Örnekler | Yerleşik entegrasyonlar |
| --- | --- | --- |
| Yayıncılık | Sahne değiştirme, kaynakları gösterme veya gizleme, sesi kapatma, sohbeti takip etme | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Müzik ve ses | Çalan parçayı görme, duraklatma veya atlama, ses düzeyini değiştirme, mikrofonu sessize alma | Spotify, YouTube Music Desktop App, Jellyfin, Sistem, Voicemeeter (Windows) |
| Sesli sohbet | Mikrofonu sessize alma, sağırlaştırma, ses kanalına katılma veya kanaldan ayrılma | Discord |
| Akıllı ev | Işıkları, perdeleri ve termostatları kontrol etme, sahneleri ve betikleri çalıştırma | Home Assistant |
| Bilgisayar kontrolü | Uygulama başlatma, tuşlara basma, fareyi hareket ettirme, komut çalıştırma, bilgisayarı kilitleme veya kapatma | Sistem, Klavye, Fare, AutoHotkey (Windows) |
| Takvim ve e-posta | Yaklaşan etkinlikleri ve okunmamış e-postaları görme | Google Calendar, Outlook Calendar, E-posta (IMAP) |

Deck'inizi profillere ve klasörlere ayırın, ardından bunları düğmeler, kaydırıcılar, saatler ve grafikler gibi widget'larla doldurun. Macro Deck Store'daki eklentiler daha fazla entegrasyon ekler.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Düğmeler, saat, ses düzeyi kaydırıcısı, hava durumu, müzik çalar ve CPU kullanım grafiği içeren Macro Deck deck düzenleyicisi" width="900" />
</p>

### Web istemcisi

Deck'inizi telefonunuzdaki, tabletinizdeki veya bilgisayarınızdaki bir tarayıcıda açın. Aygıta bir şey yüklemeniz gerekmez, yalnızca aynı ağda olması yeterlidir. Web istemcisi tarayıcı tabanlı oyun katmanlarında da çalışır.

HTTPS etkinleştirildiğinde web istemcisini uygulama (PWA) olarak da yükleyebilirsiniz.

### Yardımcı uygulama

Yardımcı uygulama, Android ve iOS için isteğe bağlı bir yerel uygulamadır. Bir kez satın alınır ve Macro Deck'in geliştirilmesini destekler.

| Platform | İndirme |
| --- | --- |
| Android | [Google Play'den edinin](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store'dan indirin](https://apps.apple.com/app/id6810664560) |

### Güvenliği ön planda tutan eklenti ekosistemi

Macro Deck Store'daki eklentiler yayımlanmadan önce incelenir ve Mağaza tarafından imzalanır. Macro Deck, bir eklenti yüklediğinizde imzayı doğrular ve başka bir kaynaktan gelen imzasız bir eklentiyi yüklemeden önce sizi uyarır.

## Macro Deck için geliştirme

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck, eklenti ve entegrasyon geliştirmek için herkese açık bir eklenti SDK'sı, araçlar ve belgeler sunar.

- [Geliştirici belgeleri](https://docs.macro-deck.app/)
- [Eklenti şablonu](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Kodlama ajanları için ajan becerileri (agent skills)](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Mühendislik belgeleri](../engineering/README.md)
- [Geliştirme ortamı kurulumu](../engineering/development/setup.md)

## Katkı ve topluluk

Katkılar ve geri bildirimler memnuniyetle karşılanır. Değişiklik göndermeden önce lütfen [katkı yönergelerini](../CONTRIBUTING.md) okuyun.

- [GitHub sorunları](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord topluluğu](https://discord.macro-deck.app/)
- [Macro Deck web sitesi](https://macro-deck.app/)

## Yıldız geçmişi

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Yıldız geçmişi grafiği" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Lisans

Macro Deck, [Apache License 2.0](../LICENSE) altında lisanslanan açık kaynaklı bir yazılımdır. Ek yasal bildirimler için [NOTICE](../NOTICE) dosyasına, Macro Deck'in içerdiği üçüncü taraf bileşenler ve lisansları için [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) dosyasına bakın.

## Ticari markalar ve marka kimliği

Macro Deck adı, logosu ve marka varlıkları Apache License 2.0 kapsamında değildir. Bunlar yalnızca Macro Deck projesine lisanslanmıştır. Çatallar (fork) ve türetilmiş diğer ürünler kendi adlarını ve marka kimliklerini kullanmalı, logoyu, simgeleri ve diğer marka varlıklarını değiştirmelidir. Bkz. [NOTICE](../NOTICE).

## Özel teşekkürler

JetBrains, Macro Deck'in geliştirilmesinde kullanılan lisansları sağlamaktadır.
