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
  <b>Bahasa Indonesia</b> ·
  <a href="README.it.md">Italiano</a> ·
  <a href="README.ja.md">日本語</a> ·
  <a href="README.ko.md">한국어</a> ·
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

Macro Deck adalah macro pad sumber terbuka untuk Windows, macOS, dan Linux yang memungkinkan pembuatan permukaan kontrol yang sepenuhnya dapat disesuaikan untuk alur kerja Anda. Atur penyiapan ke dalam profil dan folder, lalu isi dengan widget interaktif seperti tombol aksi, penggeser, kontrol media, tampilan cuaca, dan banyak lagi.

Gunakan Macro Deck dari ponsel, tablet, atau perangkat keras yang kompatibel untuk mengendalikan aplikasi, layanan, dan perangkat dari satu tempat.

<p align="center">
  <img src="../.github/images/setup.webp" alt="Meja dengan Macro Deck di monitor, sebuah iPad, dan layar sentuh kecil, semuanya menampilkan dek yang sama dengan musik, jam, cuaca, penggeser volume, dan tombol" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>Situs web</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>Unduh</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>Panduan pengguna</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## Platform

Host Macro Deck berjalan di:

- Windows
- macOS
- Linux

### Debian dan Ubuntu

Macro Deck tersedia dari repositori APT-nya untuk sistem x86 64-bit:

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

Setelah itu, pembaruan diterima melalui `sudo apt upgrade`. Gunakan `Suites: beta` untuk menerima rilis praterbit juga.
Paket untuk Windows, macOS, dan distribusi Linux lainnya tercantum di
[panduan instalasi](https://docs.macro-deck.app/guide/installation/).

## Apa yang membuat Macro Deck berbeda

### Fleksibel sejak awal

Buat beberapa profil, atur dengan folder, dan susun permukaan kontrol dari widget interaktif. Widget dapat berupa tombol aksi sederhana atau kontrol dan tampilan yang lebih kaya seperti penggeser, pemutar media, informasi cuaca, dan banyak lagi.

Otomatiskan alur kerja dan kendalikan aplikasi, layanan, dan perangkat yang didukung melalui integrasi bawaan, atau perluas Macro Deck dengan plugin menggunakan SDK dan protokol plugin publik.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Editor dek Macro Deck dengan tombol, jam, penggeser volume, cuaca, pemutar musik, dan grafik penggunaan CPU" width="900" />
</p>

### Arsitektur berbasis web

Macro Deck dibangun di atas arsitektur berbasis web. Konfigurasikan dan kendalikan penyiapan dari peramban modern mana pun di jaringan Anda, termasuk overlay game berbasis peramban.

Klien web dapat langsung digunakan sebagai macro pad tanpa memasang aplikasi pendamping native. Dengan HTTPS diaktifkan, klien web juga dapat dipasang sebagai PWA, sebagai alternatif untuk perangkat yang tidak memiliki aplikasi pendamping native.

Aplikasi pendamping native dan perangkat keras yang kompatibel dapat terhubung ke host Macro Deck yang sama.

### Aplikasi pendamping

Aplikasi pendamping Macro Deck bersifat opsional. Aplikasi ini merupakan alternatif native untuk klien web yang menawarkan performa lebih baik dan fitur tambahan.

Aplikasi pendamping tersedia dengan biaya lisensi sekali bayar. Membelinya berarti langsung mendukung pengembangan Macro Deck yang berkelanjutan.

| Platform | Unduh |
| --- | --- |
| Android | [Dapatkan di Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Download di App Store](https://apps.apple.com/app/id6810664560) |

### Ekosistem plugin yang mengutamakan keamanan

Konten yang didistribusikan melalui Toko resmi Macro Deck ditinjau sebelum diterbitkan. Plugin, paket ikon, templat, dan konten lain yang dikirimkan diperiksa dari perilaku yang berpotensi berbahaya, akses data yang tidak terduga, dan risiko keamanan lainnya sebelum diterima.

Paket yang disetujui dihosting oleh infrastruktur Macro Deck dan ditandatangani secara kriptografis oleh Toko. Macro Deck memverifikasi tanda tangan ini saat instalasi dan memberikan peringatan yang jelas ketika plugin atau paket lain tidak berasal dari jalur distribusi Toko yang tepercaya.

Karena Toko mendistribusikan paket yang telah ditinjau itu sendiri alih-alih mengandalkan unduhan yang dikendalikan pengembang, paket yang disetujui tidak dapat diganti atau diubah diam-diam oleh pengembangnya tanpa melalui proses Toko lagi.

Instalasi manual dan pengembangan plugin pihak ketiga tetap dimungkinkan, tetapi paket di luar jalur distribusi Toko yang tepercaya dapat dibedakan dengan jelas dari paket yang ditandatangani Toko.

## Mengembangkan untuk Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck menyediakan SDK plugin publik, perkakas, dan dokumentasi untuk membuat plugin dan integrasi.

- [Dokumentasi pengembang](https://docs.macro-deck.app/)
- [Templat plugin](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [Skill agen untuk agen pemrograman](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [Dokumentasi rekayasa](../engineering/README.md)
- [Penyiapan lingkungan pengembangan](../engineering/development/setup.md)

## Kontribusi dan komunitas

Kontribusi dan masukan sangat diterima. Harap baca [panduan kontribusi](../CONTRIBUTING.md) sebelum mengirimkan perubahan.

- [Issue GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Komunitas Discord](https://discord.macro-deck.app/)
- [Situs web Macro Deck](https://macro-deck.app/)

## Riwayat Bintang

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="Grafik riwayat bintang" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## Lisensi

Macro Deck adalah perangkat lunak sumber terbuka yang dilisensikan di bawah [Apache License 2.0](../LICENSE). Lihat [NOTICE](../NOTICE) untuk pemberitahuan hukum tambahan dan [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) untuk komponen pihak ketiga yang disertakan dalam Macro Deck beserta lisensinya.

## Merek dagang dan identitas merek

Nama, logo, dan aset identitas merek Macro Deck tidak tercakup oleh Apache License 2.0. Semua itu dilisensikan
secara eksklusif kepada proyek Macro Deck. Fork dan produk turunan lainnya harus menggunakan nama dan identitas merek
sendiri serta mengganti logo, ikon, dan aset identitas merek lainnya. Lihat [NOTICE](../NOTICE).

## Terima kasih khusus

JetBrains menyediakan lisensi yang digunakan untuk pengembangan Macro Deck.
