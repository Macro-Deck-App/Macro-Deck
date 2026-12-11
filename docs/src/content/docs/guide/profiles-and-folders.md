---
title: Profiles and folders
description: Organise your deck into profiles for each use and folders for each page.
---

A **profile** is a whole deck for one use, for example **Streaming**, **Work** or **Gaming**. A **folder** is
one page of widgets inside a profile. Buttons move between folders, so a small phone screen can still hold
hundreds of buttons.

## Examples

### A Scenes folder with a way back

1. Choose **+ New Folder** below the **Folders** list and name it `Scenes`.
2. In your start folder, add an **Action Button** with **Change Folder to** and pick `Scenes`.
3. In `Scenes`, add a button with **Go Back**.

### Flip through pages with two buttons

Instead of one button per folder, add a button with **Next Folder** and one with **Previous Folder**.
Leave **Order** on **Folder order** and **Wrap around** on. New folders are picked up without touching the
buttons.

### One profile for each device

Your phone shows **Streaming** while the tablet next to it shows **Audio**:

1. Create both profiles from the profile menu at the top.
2. Open **Devices** in the sidebar and pick the profile each device opens with.

### Open the Photoshop folder when Photoshop is in front

Turn on **Automatic activation** in the folder's settings and pick the app. The folder opens by itself when
the app gets focus and can go back when you switch away. See [Tips and tricks](/guide/tips/#a-folder-that-opens-by-itself).

### Switch to the Streaming profile every evening

An automation with the event **Schedule** and the action **Change Profile to** does that, see
[Scripts and automations](/guide/automations/).
## Profiles

One profile per use: **Streaming**, **Work**, **Gaming**. A profile holds all its folders and
widgets. Switch between them at the top. Each device can open with its own profile.

To build a variant, for example a second streaming layout, duplicate a profile from the profile
menu. The copy gets every folder, widget and setting, and is named like **Streaming (copy)**.
Automatic activation stays with the original, so set it up again for the copy if you want it.

Edit a profile from the profile menu to set its default grid size, widget spacing and corner radius.
Turn **Widget shadows** off there for a flat deck, which also looks cleaner with very small spacing.

To change the order of your profiles, open the profile menu and drag a profile by its handle, or choose
**Move Up** or **Move Down** from its **More actions** menu. A device without a profile of its own opens
the first one, and the Companion app's two-finger swipe follows this order once the app reconnects.

## Folders

Inside **Streaming**: a start folder **Home** with **Scenes**, **Audio** and **Chat** subfolders,
listed on the right. A button with **Change Folder to** opens a subfolder, **Go Back** returns.

The arrow beside **Folders** collapses that list to a narrow strip and gives the deck the space; the arrow
on the strip brings it back. Macro Deck remembers which way you left it and opens the same way next time.

**Change Folder to**, **Change Profile to**, **Go to Parent Folder** and **Go Back** have an optional
**Device** setting. A button pressed on a device only moves that device. An automation has no device
behind it, so with **Device** empty it moves every connected device. Pick a device there to move only
that one. If it is not connected at that moment, the action reports an error instead of moving the others.

**Next Folder** and **Previous Folder** step through folders without one action per folder, so adding,
removing or moving a folder needs no changes to them. **Order** decides the sequence:

- **Folder order**: every folder of the profile that is open, as the folder list shows them, each folder
  followed by its subfolders.
- **Alphabetical**: every folder of the profile that is open, sorted by name.
- **Custom**: only the folders ticked under **Folders**, in the order you ticked them. They can belong to
  different profiles. From a folder that is not in the list, Next goes to the first and Previous to the last.

**Wrap around**, on by default, continues from the last folder to the first and the other way round. With it
off, nothing happens at either end. They have the same **Device** setting. With **Device** empty, an
automation moves every connected device one step on from the folder that device has open.
