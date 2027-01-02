---
title: Getting started
description: Create your account, connect your phone and build your first button in about ten minutes.
---

In about ten minutes you have Macro Deck running, your phone connected and a first button that opens a
website on your computer. Install Macro Deck first, see [Installation](/guide/installation/).

## 1. Create your account

Start Macro Deck. The first window is **Welcome to Macro Deck**.

1. Enter a **Username** and a **Password** with at least 8 characters, and repeat it under **Confirm
   password**.
2. Choose **Create account**.

This account lives only on your computer. You use it to sign in from a browser or another device, so pick
a password you can type on your phone.

A short tour follows. Go through it with **Next**:

- **Connect to Macro Deck** shows the ways to reach Macro Deck from other devices. You come back to this in
  the next step.
- **Your backup recovery key** shows the key that decrypts your backups. Save it somewhere safe, for example
  in your password manager. You need it to restore a backup on another computer, see [Backups](/guide/backups/).

Finish with **Get started**.

## 2. Connect your phone or tablet

Your phone and your computer have to be in the same network, for example the same Wi-Fi.

1. In Macro Deck on your computer, choose the **Wi-Fi icon** at the top right. The **Network** panel opens
   with a QR code, the addresses of this computer and a **Pairing code**.
2. Scan the QR code with your phone's camera.
   - With the [Companion app](/guide/companion-app/) installed, the app connects right away.
   - Without it, the QR code opens the App Store or Google Play. If you want to try Macro Deck without the
     app, type the **Web Client** address from the panel into your phone's browser instead, for example
     `http://192.168.1.20:8193`.
3. The web client asks for a **Pairing code**. Type the six digits from the **Network** panel. It signs in
   as soon as the sixth digit is in.

You now see the same deck on your phone as on your computer.

:::tip[It does not connect?]
Most of the time it is the firewall or the wrong network. See
[A device cannot connect](/guide/troubleshooting/#a-device-cannot-connect). No Wi-Fi at hand? Connect an
Android phone [over USB](/guide/usb-connection/).
:::

### About the pairing code

A pairing code works once and is valid for 15 minutes. It changes after it is used, after it expires, after
several wrong tries and every time you open the panel. If the web client says the code is wrong or has
expired, check the code in the panel again.

To sign in with your account instead, choose **Password** above the field and enter your username and
password. After several wrong tries, Macro Deck makes you wait a moment before the next one.

## 3. Build your first button

We build a button that opens the Macro Deck website on your computer.

1. Choose **Deck** in the sidebar. If the button at the top right says **Unlock**, choose it. While the deck
   is unlocked you can edit it, and the button says **Lock**.
2. Click an empty cell. **Select Widget Type** opens.
3. Choose **Action Button**. The button appears in the cell.
4. Click the new button to open its editor.
5. Type `Website` as its **Label** and pick an **Icon** if you like.
6. Under **Short Press**, choose **+ Add action** and pick **Open Website** from **System**.
7. Enter `https://macro-deck.app` as the **Website URL**.
8. Choose **Save & Close**.

Now press the button on your phone. The website opens in the default browser of your computer.

:::note
Buttons only run while the deck is locked. On the computer, choose **Lock** to try your button there too.
:::

## 4. Add a folder

One page fills up quickly. Folders give you more pages, and a button opens them.

1. Choose **+ New Folder** at the bottom of the **Folders** list on the right and name it `Media`.
2. Back in your start folder, add another **Action Button** and label it `Media`.
3. Give it the action **Change Folder to** from **Deck** and pick the `Media` folder.
4. In the `Media` folder, add a button with the action **Go Back**, so you can return.

More about this in [Profiles and folders](/guide/profiles-and-folders/).

## What next

- Look at [Ideas and examples](/guide/examples/) for ready-made buttons you can copy: a mute button that
  shows the mic state, OBS scenes, a volume slider, smart home lights and more.
- Connect your apps under **Integrations**, for example [OBS Studio](/guide/obs-studio/),
  [Spotify](/guide/spotify/) or [Home Assistant](/guide/home-assistant/).
- Get more plugins, icon packs and themes from the [Store](/guide/store/).
- Stuck? The [FAQ](/guide/faq/) answers the questions people ask most on Discord.
