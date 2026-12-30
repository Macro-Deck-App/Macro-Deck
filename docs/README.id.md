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

**Ubah ponsel, tablet, atau peramban web menjadi permukaan kontrol untuk PC.**

Ganti adegan OBS, bisukan mikrofon, kendalikan musik, dan jalankan makro dengan sekali ketuk. Gratis dan sumber terbuka untuk Windows, macOS, dan Linux. Tidak perlu aplikasi, peramban modern apa pun bisa digunakan.

<p align="center">
  Unduh untuk
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">Coba di peramban</a> ·
  <a href="https://macro-deck.app/">Situs web</a> ·
  <a href="https://docs.macro-deck.app/guide/">Panduan pengguna</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="Meja dengan Macro Deck di monitor, sebuah iPad, dan layar sentuh kecil, semuanya menampilkan dek yang sama dengan musik, jam, cuaca, penggeser volume, dan tombol" width="900" />
</p>

## Instalasi

Instal Macro Deck di komputer yang ingin dikendalikan:

- **Windows**: penginstal atau ZIP portabel
- **macOS**: macOS 14 atau yang lebih baru di Mac dengan chip Apple
- **Linux**: repositori APT untuk Debian dan Ubuntu, paket RPM atau AppImage untuk distribusi lainnya

Semua unduhan tersedia di [panduan instalasi](https://docs.macro-deck.app/guide/installation/). Setelah itu, buka dek di ponsel, tablet, atau perangkat lain yang memiliki peramban.

<details>
<summary>Instal di Debian dan Ubuntu dengan APT</summary>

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

</details>

## Apa yang membuat Macro Deck berbeda

### Yang bisa dilakukan

| Kegunaan | Contoh | Integrasi bawaan |
| --- | --- | --- |
| Streaming | Mengganti adegan, menampilkan atau menyembunyikan sumber, membisukan audio, mengikuti obrolan | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| Musik dan audio | Melihat lagu yang diputar, menjeda atau melewati, mengubah volume, membisukan mikrofon | Spotify, YouTube Music Desktop App, Jellyfin, Sistem, Voicemeeter (Windows) |
| Obrolan suara | Membisukan mikrofon, menonaktifkan suara, bergabung ke saluran suara atau keluar darinya | Discord |
| Rumah pintar | Mengendalikan lampu, penutup jendela, dan termostat, menjalankan adegan dan skrip | Home Assistant |
| Kontrol PC | Membuka aplikasi, menekan tombol, menggerakkan mouse, menjalankan perintah, mengunci atau mematikan komputer | Sistem, Keyboard, Mouse, AutoHotkey (Windows) |
| Kalender dan email | Melihat acara mendatang dan email yang belum dibaca | Google Calendar, Outlook Calendar, Email (IMAP) |

Atur dek ke dalam profil dan folder, lalu isi dengan widget seperti tombol, penggeser, jam, dan grafik. Plugin dari Toko Macro Deck menambahkan lebih banyak integrasi.

<p align="center">
  <img src="../.github/images/deck.webp" alt="Editor dek Macro Deck dengan tombol, jam, penggeser volume, cuaca, pemutar musik, dan grafik penggunaan CPU" width="900" />
</p>

### Klien web

Buka dek di peramban pada ponsel, tablet, atau komputer. Tidak ada yang perlu dipasang di perangkat, cukup berada di jaringan yang sama. Klien web juga berfungsi di overlay game berbasis peramban.

Dengan HTTPS diaktifkan, klien web juga dapat dipasang sebagai aplikasi (PWA).

### Aplikasi pendamping

Aplikasi pendamping adalah aplikasi native opsional untuk Android dan iOS. Aplikasi ini cukup dibeli sekali dan mendukung pengembangan Macro Deck.

| Platform | Unduh |
| --- | --- |
| Android | [Dapatkan di Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [Download di App Store](https://apps.apple.com/app/id6810664560) |

### Ekosistem plugin yang mengutamakan keamanan

Plugin di Toko Macro Deck ditinjau sebelum diterbitkan dan ditandatangani oleh Toko. Macro Deck memverifikasi tanda tangan saat plugin dipasang dan memberi peringatan sebelum memasang plugin tanpa tanda tangan dari sumber lain.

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
