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

Macro Deck; Windows, macOS ve Linux için açık kaynaklı bir makro paneldir ve iş akışlarınız için tamamen özelleştirilebilir kontrol yüzeyleri oluşturmanızı sağlar. Düzeninizi profillere ve klasörlere ayırın, ardından bunları eylem düğmeleri, kaydırıcılar, medya kontrolleri, hava durumu göstergeleri ve daha fazlası gibi etkileşimli widget'larla doldurun.

Uygulamaları, hizmetleri ve aygıtları tek bir yerden kontrol etmek için Macro Deck'i telefonunuzdan, tabletinizden veya uyumlu bir donanımdan kullanın.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Monitörde Macro Deck, bir iPad ve küçük bir dokunmatik ekran bulunan bir masa; hepsi müzik, saat, hava durumu, ses düzeyi kaydırıcısı ve düğmelerden oluşan aynı deck'i gösteriyor" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Web sitesi</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>İndir</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Kullanıcı kılavuzu</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Platformlar

Macro Deck ana bilgisayarı şu sistemlerde çalışır:

- Windows
- macOS
- Linux

### Debian ve Ubuntu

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
Windows, macOS ve diğer Linux dağıtımları için paketler
[kurulum kılavuzunda](https://docs.macro-deck.app/guide/installation/) listelenmiştir.

## Macro Deck'i farklı kılan nedir

### Esneklik için tasarlandı

Birden fazla profil oluşturun, bunları klasörlerle düzenleyin ve kontrol yüzeylerinizi etkileşimli widget'lardan oluşturun. Widget'lar basit eylem düğmeleri ya da kaydırıcılar, medya oynatıcılar, hava durumu bilgileri ve daha fazlası gibi daha zengin kontroller ve göstergeler olabilir.

İş akışlarını otomatikleştirin ve desteklenen uygulamaları, hizmetleri ve aygıtları yerleşik entegrasyonlar aracılığıyla kontrol edin ya da herkese açık eklenti SDK'sı ve protokolüyle Macro Deck'i eklentilerle genişletin.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Düğmeler, saat, ses düzeyi kaydırıcısı, hava durumu, müzik çalar ve CPU kullanım grafiği içeren Macro Deck deck düzenleyicisi" width="900" />
</p>

### Web tabanlı mimari

Macro Deck, web tabanlı bir mimari üzerine kuruludur. Düzeninizi, tarayıcı tabanlı oyun katmanları da dahil olmak üzere ağınızdaki herhangi bir modern tarayıcıdan yapılandırın ve kontrol edin.

Web istemcisi, yerel bir yardımcı uygulama yüklemeden doğrudan makro panel olarak kullanılabilir. HTTPS etkinleştirildiğinde PWA olarak da yüklenebilir; bu da yerel yardımcı uygulamanın bulunmadığı aygıtlar için bir alternatif sunar.

Yerel yardımcı uygulamalar ve uyumlu donanımlar aynı Macro Deck ana bilgisayarına bağlanabilir.

### Yardımcı uygulama

Macro Deck yardımcı uygulaması isteğe bağlıdır. Daha iyi performans ve ek özellikler sunan, web istemcisine yerel bir alternatiftir.

Yardımcı uygulama, tek seferlik bir lisans ücretiyle edinilebilir. Satın almak, Macro Deck'in süregelen geliştirilmesini doğrudan destekler.

| Platform | İndirme |
| --- | --- |
| Android | [Google Play'den edinin](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store'dan indirin](https://apps.apple.com/app/id6810664560) |

### Güvenliği ön planda tutan eklenti ekosistemi

Resmi Macro Deck Store üzerinden dağıtılan içerik, yayımlanmadan önce incelenir. Eklentiler, simge paketleri, şablonlar ve gönderilen diğer içerikler kabul edilmeden önce olası zararlı davranışlara, beklenmeyen veri erişimine ve diğer güvenlik risklerine karşı denetlenir.

Onaylanan paketler Macro Deck altyapısında barındırılır ve Mağaza tarafından kriptografik olarak imzalanır. Macro Deck bu imzayı kurulum sırasında doğrular ve bir eklenti ya da başka bir paket güvenilir Mağaza dağıtım yolundan gelmediğinde açıkça uyarır.

Mağaza, geliştiricinin kontrolündeki bir indirmeye güvenmek yerine incelenen paketin kendisini dağıttığı için onaylanmış bir paket, Mağaza sürecinden yeniden geçmeden geliştiricisi tarafından sessizce başka bir paketle değiştirilemez veya düzenlenemez.

Üçüncü taraf eklentilerin elle kurulması ve geliştirilmesi mümkün olmaya devam eder; ancak güvenilir Mağaza dağıtım yolunun dışındaki paketler, Mağaza tarafından imzalanmış paketlerden açıkça ayırt edilebilir.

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
