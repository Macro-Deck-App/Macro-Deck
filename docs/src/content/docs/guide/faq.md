---
title: FAQ
description: Short answers to the questions people ask most about Macro Deck.
---

Short answers first, the details are linked. Your question is not here? Ask on
[Discord](https://discord.macro-deck.app).

## General

### Is Macro Deck free?

Yes. Macro Deck and its web client are free and open source. The optional
[Companion app](/guide/companion-app/) for Android, iPhone and iPad is a one-time purchase after a free
7-day trial, with no subscription. Buying it supports the development.

### I bought the Companion license but the app still says it is not licensed

Connect the app to Macro Deck on your computer once after the purchase. Macro Deck turns the purchase into
a license and needs internet for that. **Settings > Companion App** shows how far it is. See
[The Companion app stays unlicensed after a purchase](/guide/troubleshooting/#the-companion-app-stays-unlicensed-after-a-purchase).

### Can I buy the license without Google Play or the App Store?

Not right now. The license can only be bought in the app through Google Play or the App Store. You can buy
it on one device and use it on all others, see the [Companion app FAQ](/guide/companion-app/faq/). From
Russia, buying it is currently not possible because of the sanctions. The web client works without a
license.

### Do I need the Companion app?

No. Any browser on your phone or tablet works as a deck, see
[Connect your phone or tablet](/guide/getting-started/#2-connect-your-phone-or-tablet). The app is faster and
adds things like NFC tags and Shortcuts, see [App or web client](/guide/companion-app/#app-or-web-client).

### Does it run on macOS and Linux?

Yes. Macro Deck runs on Windows, macOS 14 or later on Apple silicon, and Linux. See
[Compatibility](/guide/compatibility/).

The Companion app is for Android, iPhone and iPad. On a Linux tablet or any other device, open the web client
in the browser.

### Which phone or tablet should I use?

Any phone or tablet with a current browser works. Old tablets make great decks. See
[Recommended devices](/guide/recommended-devices/).

### My old tablet can't run the Companion app

The app needs Android 6 or iOS 15. Older devices can still use the web client in their browser, Android
4.4 to 5.1 works with a few visual effects missing. Very old devices like the iPad 2 are slow. See
[Compatibility](/guide/compatibility/).

### Can I use a Stream Deck or other hardware?

Hardware decks come in through plugins. Look for your device in the [Store](/guide/store/). Once its plugin
runs, the deck shows up on the [Devices](/guide/devices/) page with a profile of its own.

### I used Macro Deck 2. Can I keep my buttons?

Yes. Macro Deck 3 offers **Migrate from Macro Deck 2?** on its first start. Choose **Migrate now**, or do it
later under **Settings > Migration**. It brings over your profiles, folders, widgets and settings. A few
actions need a second look afterwards, Macro Deck tells you which ones.

## Connecting

### My phone does not connect

Check these three things first:

- Phone and computer are in the same network. Guest Wi-Fi often blocks devices from each other.
- The firewall on the computer allows Macro Deck.
- You use the address from the **Network** panel (the Wi-Fi icon at the top right), not `localhost`.

More in [A device cannot connect](/guide/troubleshooting/#a-device-cannot-connect).

### Can I connect over USB?

Yes, an Android phone over ADB, and with an experimental mode also without USB debugging. See
[Connect over USB](/guide/usb-connection/).

### The web client asks for a pairing code. Where is it?

In Macro Deck on your computer, open the **Network** panel with the Wi-Fi icon at the top right. The code is
under **Pairing code** and works once.

### How do I get back to my computers in the app?

Swipe in from the edge of the screen. On Android the system's back gesture does the same. See
[Using the deck](/guide/companion-app/deck/).

### My buttons do nothing

- On the computer, the deck only runs buttons while it is locked. Choose **Lock** at the top right.
- While the computer itself is locked, Macro Deck does not run actions. See
  [Buttons do nothing and devices show a lock screen](/guide/troubleshooting/#buttons-do-nothing-and-devices-show-a-lock-screen).

## Building your deck

### How do I make a button that toggles something and shows it?

Use an action that provides its own states, such as **Mute / Unmute**, or **State mapping** on a variable.
See [A mute button that shows the real state](/guide/actions/#a-mute-button-that-shows-the-real-state).

### How do I show a value on a button?

Put the variable in the label, for example `{{ vars.system_cpu_usage_percent }}`. See
[Variables](/guide/variables/).

### How do I hold a key down?

Use **Hold Key (Down)** to press the key and **Release Key (Up)** to let it go, for example the first on
**Short Press** and the second on a second press, or both in a **Run Key Sequence** with a **Delay** in
between. See [Keyboard and mouse](/guide/keyboard-and-mouse/).

### How do I do something only when a certain app is in front?

Check the variable `system_focused_app` in an **If / Else** block of your button. The value field suggests the
apps that run, the ones you had in front lately and the ones your folders switch on, so you can pick the app
from the list, see [Actions](/guide/actions/) and [System](/guide/system/).

### How do I press a hotkey in a game or another app?

Use **Key Combination** from [Keyboard and mouse](/guide/keyboard-and-mouse/). If the app runs as
administrator on Windows, see
[Keyboard actions do nothing in an app started as administrator](/guide/troubleshooting/#keyboard-actions-do-nothing-in-an-app-started-as-administrator).

### Where do I get more icons?

From icon packs in the [Store](/guide/store/), or import your own images, see [Icons](/guide/icons/).

### An emoji looks different on my tablet

Emoji are drawn by each device's own font, so Android, iOS and Windows show the same emoji differently, and
some emoji are missing on older devices. Use an icon if it has to look the same everywhere.

### How do I share a profile or import one from someone else?

In the profile menu, choose **Export profile**. You get a `.macroDeckProfile` file with the folders, buttons
and their icons. To import one, use **Import profile from a .macroDeckProfile file** in the same menu.
Folders and single widgets export the same way from their menus. If the import fails, see
[An exported profile, folder or button will not import](/guide/troubleshooting/#an-exported-profile-folder-or-button-will-not-import).

### How do I move my setup to another computer?

Make a backup and restore it there, see [Backups](/guide/backups/). Keep your recovery key, the backup can
not be opened without it.

## Problems

### Macro Deck does not start: "Your Windows doesn't fully support CET"

Your Windows is too old for a security feature your CPU has. Install all Windows updates, on Windows 10 that
means version 22H2 with a recent cumulative update. If you can't update, turn the feature off for Macro Deck
only: **Windows Security > App & browser control > Exploit protection settings > Program settings > Add
program by name**, enter `MacroDeckHost.exe` and turn **Hardware-enforced stack protection** off.

### Ping always shows 0 ms

Your system reports ping in whole milliseconds, so anything under 1 ms shows as 0. That is a good
connection, not a bug.

### Can I still use Macro Deck 2?

Old Macro Deck 2 releases stay on GitHub, but its plugin store is being shut down, so plugins can no longer
be installed there. Move over with the [migration](#i-used-macro-deck-2-can-i-keep-my-buttons) instead.

### Where are the logs?

See [Where to find the logs](/guide/troubleshooting/#where-to-find-the-logs). Attach them when you ask for
help, it saves a lot of guessing.

### A plugin stopped working after an update

Check the plugin's page in the Store for a newer version first. Problems with a plugin go to its creator,
not to the Macro Deck repository: its Store page links to its issues. If a plugin keeps Macro Deck from
starting, see [A plugin keeps Macro Deck from starting or working](/guide/troubleshooting/#a-plugin-keeps-macro-deck-from-starting-or-working).

### Where do I report a bug or ask for a feature?

Open an issue on [GitHub](https://github.com/Macro-Deck-App/Macro-Deck/issues) or ask in the support forum
on [Discord](https://discord.macro-deck.app).
