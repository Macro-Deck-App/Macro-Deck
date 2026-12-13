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
  <b>हिन्दी</b> ·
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

Macro Deck, Windows, macOS और Linux के लिए एक ओपन-सोर्स मैक्रो पैड है, जिससे आप अपने वर्कफ़्लो के लिए पूरी तरह अनुकूलन योग्य कंट्रोल सरफ़ेस बना सकते हैं। अपने सेटअप को प्रोफ़ाइल और फ़ोल्डर में व्यवस्थित करें, फिर उन्हें क्रिया बटन, स्लाइडर, मीडिया कंट्रोल, मौसम डिस्प्ले जैसे इंटरैक्टिव विजेट से भरें।

अपने फ़ोन, टैबलेट या संगत हार्डवेयर से Macro Deck का उपयोग करें और एप्लिकेशन, सेवाओं और डिवाइस को एक ही जगह से नियंत्रित करें।

<p align="center">
  <img src="../.github/images/setup.webp" alt="एक डेस्क, जिस पर मॉनिटर, iPad और एक छोटे टच डिस्प्ले पर Macro Deck दिख रहा है; सभी पर संगीत, घड़ी, मौसम, वॉल्यूम स्लाइडर और बटनों वाला एक ही डेक है" width="900" />
</p>

<p align="center">
  <a href="https://macro-deck.app/"><b>वेबसाइट</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/"><b>डाउनलोड</b></a> ·
  <a href="https://docs.macro-deck.app/guide/"><b>उपयोगकर्ता गाइड</b></a> ·
  <a href="https://discord.macro-deck.app/"><b>Discord</b></a>
</p>

## प्लेटफ़ॉर्म

Macro Deck होस्ट इन पर चलता है:

- Windows
- macOS
- Linux

### Debian और Ubuntu

Macro Deck, 64-बिट x86 सिस्टम के लिए अपनी APT रिपॉज़िटरी से उपलब्ध है:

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

इसके बाद अपडेट `sudo apt upgrade` से मिलते हैं। प्रीरिलीज़ भी पाने के लिए `Suites: beta` का उपयोग करें।
Windows, macOS और अन्य Linux डिस्ट्रीब्यूशन के पैकेज
[इंस्टॉलेशन गाइड](https://docs.macro-deck.app/guide/installation/) में दिए गए हैं।

## Macro Deck को क्या अलग बनाता है

### डिज़ाइन से ही लचीला

कई प्रोफ़ाइल बनाएँ, उन्हें फ़ोल्डर से व्यवस्थित करें और इंटरैक्टिव विजेट से अपने कंट्रोल सरफ़ेस बनाएँ। विजेट साधारण क्रिया बटन हो सकते हैं, या स्लाइडर, मीडिया प्लेयर, मौसम की जानकारी जैसे अधिक समृद्ध कंट्रोल और डिस्प्ले भी।

बिल्ट-इन एकीकरणों के ज़रिए वर्कफ़्लो को स्वचालित करें और समर्थित एप्लिकेशन, सेवाओं और डिवाइस को नियंत्रित करें, या सार्वजनिक प्लगइन SDK और प्रोटोकॉल का उपयोग करके प्लगइन से Macro Deck का विस्तार करें।

<p align="center">
  <img src="../.github/images/deck.webp" alt="Macro Deck का डेक एडिटर, जिसमें बटन, घड़ी, वॉल्यूम स्लाइडर, मौसम, म्यूज़िक प्लेयर और CPU उपयोग का ग्राफ़ है" width="900" />
</p>

### वेब-आधारित आर्किटेक्चर

Macro Deck एक वेब-आधारित आर्किटेक्चर पर बना है। अपने नेटवर्क पर किसी भी आधुनिक ब्राउज़र से अपने सेटअप को कॉन्फ़िगर और नियंत्रित करें, ब्राउज़र-आधारित गेम ओवरले सहित।

वेब क्लाइंट को नेटिव साथी ऐप इंस्टॉल किए बिना सीधे मैक्रो पैड के रूप में इस्तेमाल किया जा सकता है। HTTPS चालू होने पर इसे PWA के रूप में भी इंस्टॉल किया जा सकता है, जो उन डिवाइस के लिए एक विकल्प देता है जिनके लिए नेटिव साथी ऐप उपलब्ध नहीं है।

नेटिव साथी ऐप और संगत हार्डवेयर उसी Macro Deck होस्ट से कनेक्ट हो सकते हैं।

### साथी ऐप

Macro Deck साथी ऐप वैकल्पिक है। यह वेब क्लाइंट का एक नेटिव विकल्प है, जो बेहतर प्रदर्शन और अतिरिक्त सुविधाएँ देता है।

साथी ऐप एक बार के लाइसेंस शुल्क पर उपलब्ध है। इसे खरीदकर आप सीधे Macro Deck के निरंतर विकास का समर्थन करते हैं।

| प्लेटफ़ॉर्म | डाउनलोड |
| --- | --- |
| Android | [Google Play पर पाएँ](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store से डाउनलोड करें](https://apps.apple.com/app/id6810664560) |

### सुरक्षा को प्राथमिकता देने वाला प्लगइन इकोसिस्टम

आधिकारिक Macro Deck स्टोर के ज़रिए वितरित सामग्री की प्रकाशन से पहले समीक्षा की जाती है। प्लगइन, आइकन पैक, टेम्पलेट और अन्य सबमिट की गई सामग्री को स्वीकार किए जाने से पहले संभावित रूप से हानिकारक व्यवहार, अनपेक्षित डेटा एक्सेस और अन्य सुरक्षा जोखिमों के लिए जाँचा जाता है।

स्वीकृत पैकेज Macro Deck इंफ्रास्ट्रक्चर पर होस्ट किए जाते हैं और स्टोर द्वारा क्रिप्टोग्राफ़िक रूप से साइन किए जाते हैं। Macro Deck इंस्टॉलेशन के दौरान इस सिग्नेचर की पुष्टि करता है और जब कोई प्लगइन या अन्य पैकेज भरोसेमंद स्टोर वितरण पथ से नहीं आता, तो स्पष्ट चेतावनी देता है।

क्योंकि स्टोर डेवलपर द्वारा नियंत्रित डाउनलोड पर निर्भर रहने के बजाय समीक्षा किया गया पैकेज खुद वितरित करता है, इसलिए कोई डेवलपर स्टोर की प्रक्रिया से दोबारा गुज़रे बिना किसी स्वीकृत पैकेज को चुपचाप बदल या संशोधित नहीं कर सकता।

तृतीय-पक्ष प्लगइन का मैन्युअल इंस्टॉलेशन और विकास अब भी संभव है, लेकिन भरोसेमंद स्टोर वितरण पथ से बाहर के पैकेज, स्टोर द्वारा साइन किए गए पैकेजों से स्पष्ट रूप से अलग पहचाने जा सकते हैं।

## Macro Deck के लिए डेवलप करना

[![NuGet](https://img.shields.io/nuget/v/MacroDeck.Sdk?label=MacroDeck.Sdk&logo=nuget)](https://www.nuget.org/packages/MacroDeck.Sdk)

Macro Deck प्लगइन और एकीकरण बनाने के लिए एक सार्वजनिक प्लगइन SDK, टूलिंग और दस्तावेज़ उपलब्ध कराता है।

- [डेवलपर दस्तावेज़](https://docs.macro-deck.app/)
- [प्लगइन टेम्पलेट](https://github.com/Macro-Deck-App/Macro-Deck-Plugin-Template)
- [कोडिंग एजेंट के लिए एजेंट स्किल](https://github.com/Macro-Deck-App/Macro-Deck-Skills)
- [इंजीनियरिंग दस्तावेज़](../engineering/README.md)
- [डेवलपमेंट सेटअप](../engineering/development/setup.md)

## योगदान और समुदाय

योगदान और फ़ीडबैक का स्वागत है। बदलाव सबमिट करने से पहले कृपया [योगदान दिशानिर्देश](../CONTRIBUTING.md) पढ़ें।

- [GitHub इश्यू](https://github.com/Macro-Deck-App/Macro-Deck/issues)
- [Discord समुदाय](https://discord.macro-deck.app/)
- [Macro Deck वेबसाइट](https://macro-deck.app/)

## स्टार इतिहास

<a href="https://www.star-history.com/?repos=macro-deck-app%2Fmacro-deck&type=date&legend=top-left">
 <picture>
   <source media="(prefers-color-scheme: dark)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&theme=dark&legend=top-left" />
   <source media="(prefers-color-scheme: light)" srcset="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
   <img alt="स्टार इतिहास चार्ट" src="https://api.star-history.com/chart?repos=macro-deck-app/macro-deck&type=date&legend=top-left" />
 </picture>
</a>

## लाइसेंस

Macro Deck, [Apache License 2.0](../LICENSE) के तहत लाइसेंस प्राप्त ओपन-सोर्स सॉफ़्टवेयर है। अतिरिक्त कानूनी सूचनाओं के लिए [NOTICE](../NOTICE) देखें, और Macro Deck में शामिल तृतीय-पक्ष घटकों और उनके लाइसेंस के लिए [THIRD-PARTY-NOTICES](../THIRD-PARTY-NOTICES) देखें।

## ट्रेडमार्क और ब्रांडिंग

Macro Deck का नाम, लोगो और ब्रांडिंग एसेट Apache License 2.0 के दायरे में नहीं आते। ये विशेष रूप से Macro Deck प्रोजेक्ट को लाइसेंस किए गए हैं। फ़ोर्क और अन्य व्युत्पन्न उत्पादों को अपने स्वयं के नाम और ब्रांडिंग का उपयोग करना होगा, और लोगो, आइकन और अन्य ब्रांडिंग एसेट बदलने होंगे। [NOTICE](../NOTICE) देखें।

## विशेष धन्यवाद

JetBrains, Macro Deck के विकास में उपयोग होने वाले लाइसेंस प्रदान करता है।
