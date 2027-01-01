---
title: Use the deck
description: Gestures, several computers at once, and the settings each connection has in the Companion app.
---

A deck in the app has no buttons around it: you move around with gestures, and everything else is on the
Connections screen.

## Gestures

| Gesture | Does |
| --- | --- |
| One finger sideways | The folder next to this one, among the folders at the same level. |
| One finger up or down | Up to the parent folder, or back down into the folder you came from. |
| Two fingers sideways | The next profile, in the order your [profile list](/guide/profiles-and-folders/#profiles) had when the app connected. |
| Three fingers sideways | The next computer this device is connected to. With [two decks side by side](#two-decks-side-by-side), only the side you swipe on changes. |
| One finger from the edge of the screen | Back to the Connections screen, also from two decks side by side. On Android, the system's back gesture does this. |

A tap on a widget always counts as a press; a swipe only starts once your finger moves. If you would rather
use folder buttons only, turn off **Navigation gestures** in the [app settings](/guide/companion-app/settings/).

Each press vibrates briefly, unless you turn off **Haptic feedback**. iPads have no vibration motor.

## Themes

From Macro Deck 27.1, an open deck uses the theme chosen in Macro Deck on its computer: the colors, the empty
tiles and the background picture. A change shows right away while the deck is open. The dialogs Macro Deck opens
over the deck match it. An accent color you chose yourself in Macro Deck still wins over the one of the theme. If
a theme has only a dark or only a light look, the deck uses that one.

Only the deck changes. The Connections screen, the settings and the rest of the app keep their own look, and
several computers each show their own theme. A folder with its own background color shows that color instead of
the picture.

## Messages from Macro Deck and plugins

Macro Deck, its integrations and plugins can show short messages and ask questions on your devices. A message
appears at the top of the deck and closes by itself or with its close button; at most three are shown at once and
the rest follow. A question opens over the deck, sometimes with fields to fill in, and closes once you pick one
of its buttons, or with the close button when it may be dismissed. If a question has no buttons of its own, **OK**
closes it. Each one says where it comes from, so a plugin can never pass for Macro Deck itself. A question can offer
a list of choices, one under the other: swipe to scroll through it and tap a choice to pick it. Scrolling never
picks one.

![Two messages from Macro Deck at the top of the deck on Android](../../../../assets/guide/companion/android-notifications.png)

The first answer from any of your devices counts and closes the question everywhere. Messages wait while the deck
is not shown, for example on the paywall or while the computer is locked, and appear once it is back, unless
they ran out in the meantime. On iPhone and
iPad a question takes the place of a dialog that was open and the messages at the top are hidden while any sheet
is open.

If what a press starts fails, or the computer refuses it, for example because it is locked, the app says why in a
short message: a toast at the bottom on Android, a banner over the deck on iOS.

A press on a widget that is still loading, right after opening a folder or reconnecting, waits up to two seconds and
then goes through once. If the widget is not ready by then, or you leave the folder first, the press is not run and
the same message appears.

## Links from widgets

Some widgets open a web page when you press them, for example **Open** on an article of a Feeds widget. The
page opens in the default browser of the phone or tablet you pressed on, never on your computer or on another
device showing the same deck. If no app on the device can open it, the app shows the address instead, with
**Copy address** on Android and **Copy Address** on iPhone and iPad. A link only opens while the deck is on
screen: one that arrives after you left the deck or switched to another app is not opened later.

With a Macro Deck version that cannot send links to the app, the widget shows the address in its own dialog
instead.

## Several computers at once

Leaving a deck does not close its connection. Every computer you opened stays connected while the app runs,
shows **Connected** in the list, and opens again instantly. Swipe sideways with three fingers to switch
between them without going back to the list.

**Connect on opening** in the app settings chooses which computer opens by itself when you start the app: the
first one in your list that answers. With only one saved computer, the app opens it.

## Two decks side by side

The decks of two computers can share the screen, on phones and tablets: side by side in landscape, one above the
other in portrait. Both work at the same time, so you can press on one while you hold a slider on the other.

1. Open the deck of the first computer, then go back to the Connections screen.
2. On Android, open the **⋮** menu of the second computer and choose **Open beside** with the name of the first.
   On iPhone and iPad, touch and hold the second computer and choose **Open Beside**.

![The menu of a connection on Android with Open beside Office at the top](../../../../assets/guide/companion/android-open-beside.png)

![The decks of two computers side by side on Android in landscape](../../../../assets/guide/companion/android-split-screen.png)

![The decks of two computers one above the other on an iPhone in portrait](../../../../assets/guide/companion/ios-split-screen.png)

A narrow bar above each deck names the computer it belongs to.

Drag the divider to give one deck more room. It settles in the middle when you let it go close to it. To make both
the same size again, tap the divider and choose **Equal size** (**Equal Size** on iPhone and iPad). To close one of
them, tap the divider and choose **Close** with the computer's name. The other deck fills the screen again, and the
closed one stays connected like any deck you leave.

- Each side has its own folder, profile, theme, messages and dialogs. If one computer has to be signed in to again
  or its connection drops, only its side shows that and you keep using the other.
- The screen has only one brightness and one rotation, so the first deck, on the left or on top, decides both. What
  the other computer sets is kept and applies once its deck is open alone.
- On Android, a hardware button that both computers use runs the script of the side you touched last.
- The app remembers the two decks. When **Connect on opening** opens one of them, the other comes back beside it,
  but is not woken if it sleeps. Tapping a computer in the list opens only its deck.
- It is made for two different computers, and it shows at most two decks.

## Connection settings

Each connection has its own settings. On Android, open the **⋮** menu of the connection and choose
**Settings**; on iPhone and iPad, swipe the connection to the left. There you also find **Remove**, on Android
**Disconnect**, and **Wake** for a computer that can be woken over the network. Removing a connection also
deletes its saved sign-in from this device.

![The settings of a connection on Android: Prefer HTTPS, Deck rotation, Wake this computer when connecting and the identity](../../../../assets/guide/companion/android-connection-settings.png)

| Setting | Does |
| --- | --- |
| Name | The name in the list. |
| Addresses | Every address the computer can be reached at. The app tries all of them each time and uses the one that answers best, for example the LAN address at home and a VPN address elsewhere. **Add address** adds one. |
| Prefer HTTPS | Connects over HTTPS with the certificate authority you trusted, and over HTTP only when HTTPS does not answer at all. |
| Deck rotation | Portrait, landscape or automatic for this computer's deck, or **Use app setting**. With two decks side by side, the setting of the first one applies. |
| Brightness | Appears once Macro Deck set this device's brightness. **Follow system** gives the brightness back to the device. |
| Wake this computer when connecting | Sends a Wake-on-LAN packet first when the computer does not answer, and opens the deck once it is awake. The computer and its network card must support Wake-on-LAN. |
| Turn screen on when connected | Android only. Turns the screen on and opens this computer's deck when the computer comes online. Needs **Background connection** and **Display over other apps** under **Device control** in the app settings. |
| Turn screen off when disconnected | Android only. Turns the screen off when the computer has been gone for 30 seconds. Needs **Background connection** and **Turn screen off** or, from Android 9, the **Accessibility service** under **Device control** in the app settings. |
| Identity | The computer's identity, to compare with **Identity** in Macro Deck. **Forget identity** makes the app ask again next time. |

### The screen follows the connection

The two screen settings are off by default, and each connection has its own. While what one needs is not turned on
yet, it cannot be turned on and says what to turn on first under **Device control** in the app settings. A switch that
is already on can always be turned off.

- A loss shorter than 30 seconds, such as a Wi-Fi roam or Macro Deck restarting, changes nothing: the screen is not
  turned off, and not turned on again when the computer is back.
- The first time the computer answers after the app started turns the screen on, and so does the computer coming back
  after it was gone for more than 30 seconds. That is how a tablet wakes when the computer starts. The screen is left
  alone while the app is in front.
- Signing out, being signed out from Macro Deck, or closing the connection in the app is not a loss, and the screen stays as it is.
- Scripts run from a shortcut, a tile or a widget do not count as an open connection, so they never turn the screen on or off.
- Turning the screen on does not unlock the device. With a screen lock, the deck asks you to unlock it first. After **Turn screen off** as device admin, Android can ask for the PIN instead of your fingerprint.

iPhone and iPad cannot turn the screen on or off, so these settings do not appear there.

## Wake the computer

The app can wake a sleeping computer with Wake-on-LAN. This works once the computer told the app its network card,
which Macro Deck does each time you connect to it over the network, and when the computer and its network card
support Wake-on-LAN. A computer connected over USB cannot be woken.

In the app, choose **Wake** for the connection, or turn on **Wake this computer when connecting** in its settings.
To wake it without opening the app:

| Where | How |
| --- | --- |
| Macro Deck host widget | Tap the power button on the widget. On iPhone and iPad this needs iOS 17. Tapping anywhere else still opens the deck. |
| Quick Settings (Android) | Add a wake tile: in the **⋮** menu of the connection choose **Add wake tile**, or add one under **Wake tiles** in the **Automation** settings. You can have up to three. In the list of available tiles it is called **Wake computer** with a number from 1 to 3. |
| Home screen (Android) | In the **⋮** menu of the connection choose **Add wake shortcut to Home screen**. This needs Android 8 or later. |
| Shortcuts and Siri (iPhone and iPad) | The **Wake Computer** action, or ask Siri "Wake *Streaming Computer* with Macro Deck". This needs iOS 16. |
| Control Center (iPhone and iPad) | Add the **Wake computer** control and choose the computer. This needs iOS 18. |

![The Macro Deck host widget on Android with its power button](../../../../assets/guide/companion/android-wake-widget.png)

![A wake tile in the Quick Settings panel on Android, saying the computer is awake](../../../../assets/guide/companion/android-wake-tile.png)

![The Macro Deck host widget on iPhone with its power button](../../../../assets/guide/companion/ios-wake-widget.png)

The app sends the wake signal for up to 25 seconds and waits for the computer to answer. It then says **Awake**, or
**No answer yet** when the computer did not answer in that time. A computer that takes longer to start still wakes.
**Not woken** means this device can only wake a computer that went to sleep recently: iPhone and iPad, and some
Android devices, are not allowed to send the signal to the whole network. **Not sent** means this device was not on a
network. The widget and the tile show the outcome for a few seconds, a home screen shortcut in a short message, and
Shortcuts says it in a sentence. A home screen shortcut is called **Wake** and the computer's name.

Waking works on a locked device, from a tile, the Lock Screen or Control Center, because it only sends the signal
and does nothing else on the computer.

## What the computer controls

Macro Deck decides a few things for each device, on the **Devices** page on the computer:

- **Startup profile** and **Open profile on device**: which profile the device shows.
- **Screensaver**: after the device sits idle for a while, it shows a clock or what is playing. The first
  touch brings the deck back. **Start now** shows it right away.
- **Log out**: signs the device out, and it shows **Sign in again**.

Automations and buttons can also act on the device itself: change its brightness, rotate it, vibrate it, open a
web page on it, set its clipboard, switch its flashlight, start its screensaver, take a screenshot and, on Android, turn the screen on and off. See [Tips and automations](/guide/companion-app/tips/).

## Live video

A widget that shows a live video, such as a camera or an OBS preview from a plugin, plays in the app as it
does in Macro Deck, always without sound. The video pauses while you look at another folder or while the
screensaver shows, and stops while the app is in the background; it starts again when you come back. Until the
first picture arrives, the widget says it is connecting, or why the video is not available.

The phone loads the video through your computer, from Macro Deck, so the plugin's video source does not
need to be reachable from the phone, and a video works the same over the network and over USB.

## Profiles from plugins

A plugin can bring profiles of its own, see [Virtual profiles](/features/virtual-profiles/). With Macro Deck
3.0.1 or later the app shows them like your own profiles: each tile shows what the plugin gives it and reacts to
presses. With an older Macro Deck their tiles stay empty.

When the plugin removes a tile, or the plugin is turned off, the tile loses its content but keeps its place on
the grid. Once the plugin is turned on again, its tiles come back when you open another folder or profile. Tiles
the plugin adds appear once you switch to another profile and back, or once the app connects again.

## When the computer is locked

While the computer running Macro Deck is locked, the deck shows a lock screen and the connection reads
**Locked on the computer**. The deck comes back by itself once you unlock the computer. To keep the deck
visible instead, turn off **Lock clients when this computer is locked** in **Settings > Security**; Macro
Deck still runs no actions from a device while the computer is locked. See
[Troubleshooting](/guide/troubleshooting/#buttons-do-nothing-and-devices-show-a-lock-screen). On Linux this
needs a desktop that reports its lock to Macro Deck. Otherwise the deck stays visible and keeps working, see
[Buttons still work while a Linux computer is locked](/guide/troubleshooting/#buttons-still-work-while-a-linux-computer-is-locked).

## When the connection drops

If Macro Deck quits or the network goes away, a full screen **Connecting to Macro Deck…** notice covers the
deck, and any dialog open on it, while the app keeps trying. Nothing under the notice reacts while it shows.
When the computer answers again the notice goes away and the deck comes back as you left it, with the same
dialog open.

To leave instead, tap **Close** on the notice, or use Back on Android. The connection keeps trying, and an open
dialog stays unanswered until you return. Swiping with three fingers to another computer is not available
while the notice shows.

With two decks side by side, the notice covers only the side of that computer, and **Close** closes that side.

On Android, the **Background connection** keeps trying even while the app is in the background; see [Android](/guide/companion-app/android/).
