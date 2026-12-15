---
title: Compatibility
description: Operating systems, devices and browsers Macro Deck supports.
---

## Computer running Macro Deck

| Operating system | Architecture | Packages |
| --- | --- | --- |
| Windows | x64 | Installer (`.exe`) |
| macOS 14 or later | Apple silicon | App |
| Debian, Ubuntu | x64 | APT repository, `.deb` |
| Other Linux distributions | x64 | `.rpm`, AppImage |

See [Installation](/guide/installation/) for how to install each one.

## Devices you control it from

There are two ways to use a device as your deck:

- **Web client:** opens in a browser on your network, with nothing to install. It also works in
  browser-based game overlays. With HTTPS enabled, you can install it as an app (PWA).
- **Companion app:** the native app for Android 6 or later and iOS 15 or later. See
  [Companion app](/guide/companion-app/) for what it adds over the web client.

Looking for specific devices? See [Recommended devices](/guide/recommended-devices/).

🟢 works well · 🟡 works, with limitations · 🔴 does not work

| OS | Web client | Companion app | Notes |
| --- | :---: | :---: | --- |
| Android 6 or later | 🟢 | 🟢 | |
| Android 4.4 to 5.1 | 🟡 | 🔴 | Some visual effects are missing. |
| Android 4.3 or earlier | 🔴 | 🔴 | The built-in Android browser cannot keep a connection to Macro Deck. |
| iOS 16 or later | 🟢 | 🟢 | |
| iOS 15 | 🟢 | 🟡 | Fine if you already have one. Do not buy one for Macro Deck: the app keeps supporting iOS 15 only as long as Kotlin Multiplatform does and it can still be built for iOS 15 on a current Mac. |
| iOS 9 to 14 | 🟡 | 🔴 | Some visual effects are missing, and on older versions dates and times show as digits. |
| iOS 8 or earlier | 🔴 | 🔴 | |
| Windows, macOS, Linux | 🟢 | | Any current browser. |

## Limitations

### The web client is slower than the companion app

The companion app draws the deck natively: the operating system paints each widget directly. The
web client has to build every widget out of web page elements, and the browser then works out
styles, layout and painting for all of them whenever something changes. On a fast computer you
will hardly notice, but on an older phone or tablet the web client reacts noticeably slower and
uses more battery.

If the web client feels sluggish, set **Rendering** to **Simple** in its settings. That drops
shadows, animations and the history graph, and hides the forecast bars. On devices that support
it, the companion app is the better choice.

**Icon resolution** in the same settings decides how sharp the icons on the deck are loaded.
**Automatic** picks the size from how large each icon is drawn on the screen, counting the screen's
pixel density, and says which size it is using: 128, 256 or 512 px, or for a large tile the icon at
its full size, up to 1024 px. A phone with a sharp screen usually gets 256 or 512 px. Choose a fixed
size if a slow network loads icons too slowly; a fixed size never goes above 512 px, so large tiles
look sharpest on **Automatic**. The desktop app picks the size the same way as **Automatic**.

### HTTPS is needed for some web client features

Installing the web client as an app (PWA) only works when the web client is opened at its
`https://` address, and **Keep display awake** works best there. Turn on HTTPS in
**Settings > Network**. Macro Deck signs its certificate with its own authority, so install and
trust that authority once on every device you use.

### Keeping the display awake

**Keep display awake** uses the browser's own wake lock where it can, which needs the `https://`
address and a browser that supports it. Elsewhere, such as at an `http://` address or in an older
browser, it keeps the display awake by playing a tiny silent video in a loop instead:

- This also stops the Silk browser on an Amazon Echo Show from closing the deck after a while, so
  in Silk the video plays even when the browser's own wake lock is available.
- After the page is reloaded, the browser only lets the video start after a tap. The setting then
  says **Tap anywhere to keep the display awake**, and the first tap anywhere on the deck starts it.
- The video has a silent sound track, so it can pause music playing in another app on the same
  device.
- Not every browser keeps the screen on for a video this small. If the display still turns off,
  open the web client at its `https://` address.

Battery saver can refuse to keep the display awake, and the browser pauses it while the screen is
off.

### Full screen

Turn on **Full screen** under **Display** in the deck's own settings to hide the browser's address
bar and toolbars. This helps on devices that cannot add the web client to their home screen.

- The browser remembers the setting. After the page is reloaded, the browser only lets the deck go
  back to full screen after a tap: the setting then says **Tap anywhere to go back to full screen**,
  and the first tap anywhere on the deck brings it back.
- Leaving full screen yourself, with Esc, the browser's close button or the back gesture, turns the
  setting off. Switching to another app or turning the screen off does not.
- Safari on an iPhone does not support full screen for web pages, so the setting only explains that
  there. Add the web client to the home screen instead.

### USB connections

Android devices can connect over USB with ADB, with the companion app or with the web client at
`http://127.0.0.1` in the device's browser. ADB is turned on in **Settings > ADB** and uses the official
Android platform-tools from Google, about 15 MB. With the Macro Deck app, Android phones and tablets, iPhone and iPad
can also connect over USB without debugging, set up in **Settings > USB connections**; the web client
cannot. See [Connect over USB](/guide/usb-connection/) for the full setup.

### Older browsers

On the older systems marked 🟡 above, the web client runs in a reduced mode: some visual effects,
such as animated widget borders, are missing. Up to iOS 12, clocks use the device's time zone, and
dates and times are shown as digits. Where the browser cannot show WebP pictures, such as Safari before
iOS 14, Macro Deck converts them: animated ones play with fewer colours and without soft transparency.

### Computer requirements

On Linux, Macro Deck controls the keyboard and mouse and detects the focused app through X11. Under Wayland that
runs through XWayland and reaches only some apps, see
[Keyboard actions or Automatic activation do not reach an app on Wayland](/guide/troubleshooting/#keyboard-actions-or-automatic-activation-do-not-reach-an-app-on-wayland).

Macro Deck is built for x64 Windows and Linux and for Apple silicon Macs. There are no builds for
Intel Macs or for ARM versions of Windows and Linux. Actions do not run while the computer is locked, see
[Troubleshooting](/guide/troubleshooting/#buttons-do-nothing-and-devices-show-a-lock-screen). On Linux,
this needs a desktop that reports its lock, such as GNOME or KDE Plasma. Elsewhere actions keep running, see
[Buttons still work while a Linux computer is locked](/guide/troubleshooting/#buttons-still-work-while-a-linux-computer-is-locked).
