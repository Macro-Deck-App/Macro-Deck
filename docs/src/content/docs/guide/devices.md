---
title: Devices
description: Manage the phones, tablets, browsers and hardware decks connected to Macro Deck.
---

Every phone, tablet, browser and hardware deck that connects shows up on the **Devices** page in the
sidebar. There you choose which profile each one opens with, and remove the ones you no longer use.

## Examples

- **Your phone always opens with Streaming:** pick the profile next to the device.
- **Clean up old browser sessions:** choose **Clean up**, pick 30 days and **Remove selected**.
- **Keep your main deck at the top:** choose **Pin to top** in its menu.
- **Hide the settings button on a wall tablet:** choose **Hide settings button** in the deck's menu.

## The Devices page

![The Devices page listing two pinned devices on top, Companion App and Web Client devices and a phone provided by ADB](../../../assets/guide/devices.png)

Every phone, tablet or browser that connects shows up on the **Devices** page in the sidebar, which you can also
open from **Devices** in the settings. Choose there which profile each device opens with. If you delete the
profile a device is showing, the device switches to the profile it opens with, or to your first profile if that
one is gone too.

A device that a plugin or integration adds shows *Provided by* with that plugin's or integration's icon and
name. Choose the name to open its page under **Integrations**, for example to check its settings when the
device misbehaves, or to find the plugin to uninstall. If the plugin is no longer installed, the device
says so and shows the plugin's ID instead of a link.

A hardware deck that a plugin adds, such as a Stream Deck, works as soon as it is connected for the first
time: Macro Deck creates a profile named after the deck with exactly its keys, puts a clock, a stopwatch
and a button labelled **Edit me** on it, and sets it as the profile the deck opens with. Edit or replace it
like any other profile. A deck whose plugin describes no key grid opens your first profile instead. This
happens once per deck: if you later choose another profile, remove the assignment or delete the profile,
reconnecting or restarting does not bring it back. Only a deck that was removed from the **Devices** page
and connects again counts as new and gets a new profile.

A deck stays listed while its plugin is stopped or disconnected, and after you uninstall the plugin but keep
its data, so a reinstall finds it with its name and profile. Uninstalling the plugin with **Also delete the
plugin's stored data** ticked removes its decks from the **Devices** page, and with them the profile each
one was set to open with; the profiles themselves stay. Installed again, the plugin brings them back as new
decks.

For a deck in a browser, choose **Hide settings button** in its menu there to take the settings button
off its screen, and **Show settings button** to bring it back. The deck's own settings have the same
**Hide settings button** switch under **Display**, and both change the same setting. The device then
reaches its settings with a swipe in from the left edge of the screen, which slides in a panel with the
settings button. The swipe can start a little in from the edge, which helps where the system uses a
swipe from the left edge for Back, such as Android gesture navigation or a Safari tab. Hiding the button
is not a lock: anyone at the device can still swipe.

### Sort, filter and pin devices

The list on the **Devices** page puts connected devices first and then the ones seen most recently. Use the
sort menu at the top to order it by name, by connection or by when a device was last active instead, each
either way round, or group it by **Device class** (phones, tablets, computers) or **Device type** (Companion
app, browser, configuration window, plugin device). Macro Deck remembers your choice on this computer.

**Filter** narrows the list to the device types you tick, **Companion App**, **Web Client** or **Admin UI**, and to
the decks of each plugin or integration you tick under **Provided by**. A device shows when it matches any
ticked entry, and the count at the top says how many of your devices are shown. **Clear filters** shows them
all again. The filters are remembered on this computer too. **Select all** and **Clean up** only tick the
devices the filters show, so a filtered-out device is never removed by accident.

Choose **Pin to top** in a device's menu to keep it at the top of the list whatever the order; pinned
devices are sorted among themselves by the order you chose and show a pin next to their name. **Unpin** puts
the device back in its place. Pins are saved by Macro Deck, so they are the same in every window you manage
it from.

### Remove several devices at once

Old browser sessions and devices you no longer use stay listed until you remove them. To remove several at
once, choose **Select** on the **Devices** page, tick the devices, and choose **Remove selected**. **Select
all** ticks every device except the one you are using, which you can only remove from its own menu, and
pinned devices, which you can still tick one by one.
Macro Deck asks before it removes anything, and says how many of the selected devices are connected right
now; those are disconnected and signed out. A removed device can sign in again as a new device.

**Clean up** ticks the devices for you: choose how long a device must have been away, 7, 14, 30, 60 or 90
days or a number of your own under **Custom…**, and every device last seen before then is ticked. Connected
devices, pinned devices and the device you are using are never ticked. Check the selection, change it if you like, and
choose **Remove selected**. Nothing is removed until you confirm, and Macro Deck never cleans up on its own.

A plugin's hardware deck that has been away that long is ticked too, for example while its plugin is
stopped. Removing it also removes which profile it opens with; untick it to keep that.

A deck in a browser shows the [theme](/guide/themes/), light or dark mode and accent color set under
**Settings > Appearance** in Macro Deck. Pick a **Theme mode** in the deck's own settings to give that
browser a mode of its own: it keeps it, **System** included, and later mode changes in Macro Deck no longer
change it there. Picking a mode on a deck changes only that browser, never Macro Deck or other devices.
The theme itself is the same everywhere. While it has only one mode, such as Macro Deck 2, every deck
shows that mode and **Theme mode** can't be changed; a browser's own choice applies again with the next
theme that has both.

When you are signed in under **Settings > Account**, a Companion app license this computer got from a
purchase is saved to your Macro Deck account, and your other computers signed in to it that have no
license yet receive it within about a minute (see
[The Companion app stays unlicensed after a purchase](/guide/troubleshooting/#the-companion-app-stays-unlicensed-after-a-purchase)).
