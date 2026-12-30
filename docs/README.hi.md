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

**अपने फ़ोन, टैबलेट या वेब ब्राउज़र को अपने PC के कंट्रोल सरफ़ेस में बदलें।**

एक टैप से OBS के दृश्य बदलें, अपना माइक म्यूट करें, अपना संगीत नियंत्रित करें और मैक्रो चलाएँ। Windows, macOS और Linux के लिए मुफ़्त और ओपन सोर्स। किसी ऐप की ज़रूरत नहीं, कोई भी आधुनिक ब्राउज़र काम करता है।

<p align="center">
  डाउनलोड करें:
  <a href="https://docs.macro-deck.app/guide/installation/#windows"><b>Windows</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#macos"><b>macOS</b></a> ·
  <a href="https://docs.macro-deck.app/guide/installation/#linux"><b>Linux</b></a>
</p>

<p align="center">
  <a href="https://macro-deck.app/">अपने ब्राउज़र में आज़माएँ</a> ·
  <a href="https://macro-deck.app/">वेबसाइट</a> ·
  <a href="https://docs.macro-deck.app/guide/">उपयोगकर्ता गाइड</a> ·
  <a href="https://discord.macro-deck.app/">Discord</a>
</p>

<p align="center">
  <img src="../.github/images/setup.webp" alt="एक डेस्क, जिस पर मॉनिटर, iPad और एक छोटे टच डिस्प्ले पर Macro Deck दिख रहा है; सभी पर संगीत, घड़ी, मौसम, वॉल्यूम स्लाइडर और बटनों वाला एक ही डेक है" width="900" />
</p>

## इंस्टॉल करें

Macro Deck को उस कंप्यूटर पर इंस्टॉल करें जिसे आप नियंत्रित करना चाहते हैं:

- **Windows**: इंस्टॉलर या पोर्टेबल ZIP
- **macOS**: Apple चिप वाले Mac पर macOS 14 या उसके बाद का संस्करण
- **Linux**: Debian और Ubuntu के लिए APT रिपॉज़िटरी, अन्य डिस्ट्रीब्यूशन के लिए RPM पैकेज या AppImage

सभी डाउनलोड [इंस्टॉलेशन गाइड](https://docs.macro-deck.app/guide/installation/) में हैं। इसके बाद अपने फ़ोन, टैबलेट या ब्राउज़र वाले किसी अन्य डिवाइस पर डेक खोलें।

<details>
<summary>Debian और Ubuntu पर APT से इंस्टॉल करें</summary>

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

</details>

## Macro Deck को क्या अलग बनाता है

### आप क्या कर सकते हैं

| उपयोग | उदाहरण | बिल्ट-इन एकीकरण |
| --- | --- | --- |
| स्ट्रीमिंग | दृश्य बदलना, स्रोत दिखाना या छिपाना, ऑडियो म्यूट करना, चैट देखना | OBS Studio, Streamlabs Desktop, Meld Studio, Streamer.bot, Twitch, YouTube |
| संगीत और ऑडियो | क्या चल रहा है यह देखना, रोकना या अगले गाने पर जाना, वॉल्यूम बदलना, माइक म्यूट करना | Spotify, YouTube Music Desktop App, Jellyfin, सिस्टम, Voicemeeter (Windows) |
| वॉइस चैट | माइक म्यूट करना, हेडफ़ोन बंद करना, वॉइस चैनल में शामिल होना या उसे छोड़ना | Discord |
| स्मार्ट होम | लाइट, पर्दे और थर्मोस्टैट नियंत्रित करना, दृश्य और स्क्रिप्ट चलाना | Home Assistant |
| PC नियंत्रण | ऐप खोलना, कुंजियाँ दबाना, माउस हिलाना, कमांड चलाना, कंप्यूटर लॉक या बंद करना | सिस्टम, कीबोर्ड, माउस, AutoHotkey (Windows) |
| कैलेंडर और ईमेल | आने वाले इवेंट और अपठित ईमेल देखना | Google Calendar, Outlook Calendar, ईमेल (IMAP) |

अपने डेक को प्रोफ़ाइल और फ़ोल्डर में व्यवस्थित करें और उन्हें बटन, स्लाइडर, घड़ी और ग्राफ़ जैसे विजेट से भरें। Macro Deck स्टोर के प्लगइन और भी एकीकरण जोड़ते हैं।

<p align="center">
  <img src="../.github/images/deck.webp" alt="Macro Deck का डेक एडिटर, जिसमें बटन, घड़ी, वॉल्यूम स्लाइडर, मौसम, म्यूज़िक प्लेयर और CPU उपयोग का ग्राफ़ है" width="900" />
</p>

### वेब क्लाइंट

अपने फ़ोन, टैबलेट या कंप्यूटर के ब्राउज़र में अपना डेक खोलें। डिवाइस पर कुछ भी इंस्टॉल नहीं करना पड़ता, बस वह उसी नेटवर्क पर होना चाहिए। वेब क्लाइंट ब्राउज़र-आधारित गेम ओवरले में भी काम करता है।

HTTPS चालू होने पर आप वेब क्लाइंट को ऐप (PWA) के रूप में भी इंस्टॉल कर सकते हैं।

### साथी ऐप

साथी ऐप Android और iOS के लिए एक वैकल्पिक नेटिव ऐप है। इसे एक ही बार खरीदना होता है और इससे Macro Deck के विकास को समर्थन मिलता है।

| प्लेटफ़ॉर्म | डाउनलोड |
| --- | --- |
| Android | [Google Play पर पाएँ](https://play.google.com/store/apps/details?id=app.macrodeck.companion) |
| iOS | [App Store से डाउनलोड करें](https://apps.apple.com/app/id6810664560) |

### सुरक्षा को प्राथमिकता देने वाला प्लगइन इकोसिस्टम

Macro Deck स्टोर के प्लगइन की प्रकाशन से पहले समीक्षा की जाती है और स्टोर उन्हें साइन करता है। जब आप कोई प्लगइन इंस्टॉल करते हैं, तो Macro Deck सिग्नेचर की पुष्टि करता है और किसी अन्य स्रोत का बिना साइन वाला प्लगइन इंस्टॉल करने से पहले आपको चेतावनी देता है।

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
