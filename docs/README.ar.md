<p align="center">
  <img src="https://assets.macro-deck.app/branding/Macro%20Deck%20Icon.svg" alt="Macro Deck" width="180" />
</p>

<p align="center">
  <a href="../README.md">English</a> ·
  <b>العربية</b> ·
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

**حوّل هاتفك أو جهازك اللوحي أو متصفح الويب إلى سطح تحكم لجهاز الكمبيوتر.**

بدّل مشاهد OBS واكتم الميكروفون وتحكّم في الموسيقى وشغّل وحدات الماكرو بلمسة واحدة. مجاني ومفتوح المصدر لأنظمة Windows وmacOS وLinux. لا حاجة إلى أي تطبيق، فأي متصفح حديث يكفي.

<p align="center">
  التنزيل لنظام
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">جرّبه في متصفحك</a> ·
  <a href="https://macro-deck.app/">الموقع الإلكتروني</a> ·
  <a href="https://docs.macro-deck.app/guide/">دليل المستخدم</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="مكتب يظهر عليه Macro Deck على الشاشة وجهاز iPad وشاشة لمس صغيرة، وتعرض جميعها اللوحة نفسها مع الموسيقى والساعة والطقس وشريط تمرير لمستوى الصوت وأزرار" width="900" />
</p>

## التثبيت

ثبّت Macro Deck على جهاز الكمبيوتر الذي تريد التحكم فيه:

- **Windows**: برنامج تثبيت أو ملف ZIP محمول
- **macOS**: macOS 14 أو أحدث على جهاز Mac بشريحة Apple
- **Linux**: مستودع APT لتوزيعتي Debian وUbuntu، وحزمة RPM أو AppImage للتوزيعات الأخرى

تجد جميع التنزيلات في [دليل التثبيت](https://docs.macro-deck.app/guide/installation/). بعد ذلك افتح اللوحة على هاتفك أو جهازك اللوحي أو أي جهاز آخر به متصفح.

<details>
<summary>التثبيت على Debian وUbuntu باستخدام APT</summary>

يتوفر Macro Deck من مستودع APT الخاص به لأنظمة x86 بمعمارية 64 بت:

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

بعد ذلك تصل التحديثات عبر `sudo apt upgrade`. استخدم `Suites: beta` لتلقّي الإصدارات التجريبية أيضًا.

</details>

## ما الذي يميّز Macro Deck

### ما الذي يمكنك فعله

| الاستخدام | أمثلة | التكاملات المدمجة |
| --- | --- | --- |
| البث المباشر | تبديل المشاهد، وإظهار المصادر أو إخفاؤها، وكتم الصوت، ومتابعة الدردشة | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| الموسيقى والصوت | معرفة ما يُشغَّل الآن، والإيقاف المؤقت أو التخطي، وتغيير مستوى الصوت، وكتم الميكروفون | Spotify, YouTube Music Desktop App, Jellyfin, النظام, Voicemeeter (Windows) |
| الدردشة الصوتية | كتم الميكروفون، وكتم السماع، والانضمام إلى قناة صوتية أو مغادرتها | Discord |
| المنزل الذكي | التحكم في الأضواء والستائر ومنظّمات الحرارة، وتشغيل المشاهد والنصوص البرمجية | Home Assistant |
| التحكم في الكمبيوتر | تشغيل التطبيقات، والضغط على المفاتيح، وتحريك الفأرة، وتنفيذ الأوامر، وقفل الكمبيوتر أو إيقاف تشغيله | النظام, لوحة المفاتيح, الفأرة, AutoHotkey (Windows) |
| التقويم والبريد الإلكتروني | عرض الأحداث القادمة والرسائل غير المقروءة | Google Calendar, Outlook Calendar, البريد الإلكتروني (IMAP) |

نظّم لوحتك في ملفات تعريف ومجلدات، واملأها بأدوات مثل الأزرار وأشرطة التمرير والساعات والرسوم البيانية. تضيف المكوّنات الإضافية من متجر Macro Deck مزيدًا من التكاملات.

<p align="center">
  <img src="../.github/images/deck.webp" alt="محرر اللوحة في Macro Deck مع أزرار وساعة وشريط تمرير لمستوى الصوت والطقس ومشغّل موسيقى ورسم بياني لاستخدام المعالج" width="900" />
</p>

### عميل الويب

افتح لوحتك في متصفح على هاتفك أو جهازك اللوحي أو الكمبيوتر. لا يلزم تثبيت أي شيء على الجهاز، ويكفي أن يكون على الشبكة نفسها. يعمل عميل الويب أيضًا في تراكبات الألعاب القائمة على المتصفح.

عند تفعيل HTTPS يمكنك أيضًا تثبيت عميل الويب كتطبيق (PWA).

### تطبيق المرافقة

تطبيق المرافقة تطبيق أصلي اختياري لنظامي Android وiOS. يُشترى مرة واحدة، ويدعم شراؤه تطوير Macro Deck.

| المنصة | التنزيل |
| --- | --- |
| Android | [احصل عليه من Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [نزّله من App Store](https://apps.apple.com/app/id6810664560) |

### منظومة مكوّنات إضافية تضع الأمان أولًا

تُراجَع المكوّنات الإضافية في متجر Macro Deck قبل نشرها ويوقّعها المتجر. يتحقق Macro Deck من التوقيع عند تثبيت مكوّن إضافي، ويحذّرك قبل تثبيت مكوّن إضافي غير موقّع من مصدر آخر.

## التطوير لـ Macro Deck

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

يوفّر Macro Deck حزمة SDK عامة للمكوّنات الإضافية وأدوات ووثائق لبناء المكوّنات الإضافية والتكاملات.

- [وثائق المطوّرين](https://docs.macro-deck.app/)
- [قالب المكوّن الإضافي](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [مهارات الوكلاء لوكلاء البرمجة](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [الوثائق الهندسية](../engineering/README.md)
- [إعداد بيئة التطوير](../engineering/development/setup.md)

## المساهمة والمجتمع

نرحّب بالمساهمات والملاحظات. يُرجى قراءة [إرشادات المساهمة](../CONTRIBUTING.md) قبل إرسال التغييرات.

- [مشكلات GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [مجتمع Discord](https://discord.macro-deck.app/)
- [موقع Macro Deck الإلكتروني](https://macro-deck.app/)

## سجل النجوم

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="مخطط سجل النجوم" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## الترخيص

Macro Deck برنامج مفتوح المصدر مرخّص بموجب [Apache License 2.0](../LICENSE). راجع [NOTICE](../NOTICE) للاطلاع على الإشعارات القانونية الإضافية، و[THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) للاطلاع على مكوّنات الجهات الخارجية التي يتضمنها Macro Deck وتراخيصها.

## العلامات التجارية والهوية التجارية

لا يشمل Apache License 2.0 اسم Macro Deck وشعاره وأصول هويته التجارية. فهي مرخّصة حصريًا لمشروع Macro Deck. ويجب على النسخ المتفرعة (Forks) وغيرها من المنتجات المشتقة استخدام اسمها وهويتها التجارية الخاصة، واستبدال الشعار والأيقونات وغيرها من أصول الهوية التجارية. راجع [NOTICE](../NOTICE).

## شكر خاص

توفّر JetBrains تراخيص تُستخدم في تطوير Macro Deck.
