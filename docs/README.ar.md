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

Macro Deck هو لوحة ماكرو مفتوحة المصدر لأنظمة Windows وmacOS وLinux، تتيح لك إنشاء أسطح تحكم قابلة للتخصيص بالكامل لسير عملك. نظّم إعدادك في ملفات تعريف ومجلدات، ثم املأها بأدوات تفاعلية مثل أزرار الإجراءات وأشرطة التمرير وعناصر التحكم في الوسائط وعروض الطقس وغيرها.

استخدم Macro Deck من هاتفك أو جهازك اللوحي أو من عتاد متوافق للتحكم في التطبيقات والخدمات والأجهزة من مكان واحد.

<p align="center">
  <img src="../.github/images/setup.webp" alt="مكتب يظهر عليه Macro Deck على الشاشة وجهاز iPad وشاشة لمس صغيرة، وتعرض جميعها اللوحة نفسها مع الموسيقى والساعة والطقس وشريط تمرير لمستوى الصوت وأزرار" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>الموقع الإلكتروني</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>التنزيل</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>دليل المستخدم</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## المنصات

يعمل مضيف Macro Deck على:

- Windows
- macOS
- Linux

### Debian وUbuntu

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
الحزم الخاصة بنظامي Windows وmacOS وتوزيعات Linux الأخرى مدرجة في
[دليل التثبيت](https://docs.macro-deck.app/guide/installation/).

## ما الذي يميّز Macro Deck

### مرن بطبيعة تصميمه

أنشئ عدة ملفات تعريف، ونظّمها باستخدام المجلدات، وابنِ أسطح التحكم الخاصة بك من أدوات تفاعلية. يمكن أن تكون الأدوات أزرار إجراءات بسيطة أو عناصر تحكم وعرض أغنى مثل أشرطة التمرير ومشغّلات الوسائط ومعلومات الطقس وغيرها.

أتمت سير عملك وتحكّم في التطبيقات والخدمات والأجهزة المدعومة عبر التكاملات المدمجة، أو وسّع Macro Deck بالمكوّنات الإضافية باستخدام SDK والبروتوكول العامّين للمكوّنات الإضافية.

<p align="center">
  <img src="../.github/images/deck.webp" alt="محرر اللوحة في Macro Deck مع أزرار وساعة وشريط تمرير لمستوى الصوت والطقس ومشغّل موسيقى ورسم بياني لاستخدام المعالج" width="900" />
</p>

### بنية قائمة على الويب

بُني Macro Deck على بنية قائمة على الويب. اضبط إعدادك وتحكّم فيه من أي متصفح حديث على شبكتك، بما في ذلك تراكبات الألعاب القائمة على المتصفح.

يمكن استخدام عميل الويب مباشرةً كلوحة ماكرو دون تثبيت تطبيق مرافقة أصلي. وعند تفعيل HTTPS يمكن أيضًا تثبيته بصفته PWA، ما يوفّر بديلًا للأجهزة التي لا يتوفر لها تطبيق مرافقة أصلي.

يمكن لتطبيقات المرافقة الأصلية والعتاد المتوافق الاتصال بمضيف Macro Deck نفسه.

### تطبيق المرافقة

تطبيق المرافقة لـ Macro Deck اختياري. وهو بديل أصلي لعميل الويب يقدّم أداءً أفضل وميزات إضافية.

يتوفر تطبيق المرافقة مقابل رسوم ترخيص لمرة واحدة. وشراؤه يدعم مباشرةً التطوير المستمر لـ Macro Deck.

| المنصة | التنزيل |
| --- | --- |
| Android | [احصل عليه من Google Play](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [نزّله من App Store](https://apps.apple.com/app/id6810664560) |

### منظومة مكوّنات إضافية تضع الأمان أولًا

يُراجَع المحتوى الموزَّع عبر متجر Macro Deck الرسمي قبل نشره. تُفحص المكوّنات الإضافية وحزم الأيقونات والقوالب وغيرها من المحتوى المُرسَل بحثًا عن أي سلوك قد يكون ضارًا أو وصول غير متوقع إلى البيانات أو مخاطر أمنية أخرى قبل قبولها.

تُستضاف الحزم المعتمدة على البنية التحتية لـ Macro Deck ويوقّعها المتجر توقيعًا مشفّرًا. يتحقق Macro Deck من هذا التوقيع أثناء التثبيت، ويعرض تحذيرًا واضحًا عندما لا يكون مصدر مكوّن إضافي أو حزمة أخرى مسار التوزيع الموثوق عبر المتجر.

ولأن المتجر يوزّع الحزمة المُراجَعة نفسها بدلًا من الاعتماد على تنزيل يتحكم فيه المطوّر، فلا يمكن للمطوّر استبدال حزمة معتمدة أو تعديلها خفيةً دون المرور بإجراءات المتجر من جديد.

يظل التثبيت اليدوي للمكوّنات الإضافية من جهات خارجية وتطويرها ممكنًا، لكن الحزم الواقعة خارج مسار التوزيع الموثوق عبر المتجر تكون قابلة للتمييز بوضوح عن الحزم الموقّعة من المتجر.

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
