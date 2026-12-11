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

### Do I need the Companion app?

No. Any browser on your phone or tablet works as a deck, see
[Connect your phone or tablet](/guide/getting-started/#2-connect-your-phone-or-tablet). The app is faster and
adds things like NFC tags and Shortcuts, see [App or web client](/guide/companion-app/#app-or-web-client).

### Does it run on macOS and Linux?

Yes. Macro Deck runs on Windows, macOS 14 or later on Apple silicon, and Linux. See
[Compatibility](/guide/compatibility/).

### Which phone or tablet should I use?

Any phone or tablet with a current browser works. Old tablets make great decks. See
[Recommended devices](/guide/recommended-devices/).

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

### How do I press a hotkey in a game or another app?

Use **Key Combination** from [Keyboard and mouse](/guide/keyboard-and-mouse/). If the app runs as
administrator on Windows, see
[Keyboard actions do nothing in an app started as administrator](/guide/troubleshooting/#keyboard-actions-do-nothing-in-an-app-started-as-administrator).

### Where do I get more icons?

From icon packs in the [Store](/guide/store/), or import your own images, see [Icons](/guide/icons/).

### How do I move my setup to another computer?

Make a backup and restore it there, see [Backups](/guide/backups/). Keep your recovery key, the backup can
not be opened without it.

## Problems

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
