---
title: Icons
description: Icon packs, icon appearances for light and dark themes, and icons from plugins.
---

Pick an icon in the widget editor with **Icon**. Icons come from icon packs: the **Included** pack, packs
you import under **Library > Icon Packs**, packs from the [Store](/guide/store/) and packs that plugins bring.

## Examples

### Use your own images

Open **Library > Icon Packs**, create a pack and drop your PNG, GIF or SVG files on it. Animated GIFs keep
playing on the deck.

### A dark and a light version of one icon

Name the files `play.png` and `play.dark.png` and import them together. They become one icon `play`, and
Macro Deck shows the dark version on dark themes. See [Icon appearances](#icon-appearances).

### A still image for devices that reduce motion

Add `play.static.png` next to an animated `play.gif`. Devices that ask for reduced motion show the still
image.

### A badge on a button

On an Action Button's background tab, switch the icon list from **Primary Icon** to **Secondary Icon**
and pick an icon, for example a small red dot. Set **Layer** to **In Front of the Icon** and use **Second
Icon Display** to shrink it and move it into a corner. A flow can show and hide it with the **Set Icon**
action set to **Secondary Icon**, for example while your microphone is muted.
See [A second icon](#a-second-icon).

## A second icon

An Action Button can show a second icon on top of its icon or behind it:

- The list at the top of the background tab switches between the **Primary Icon** and the
  **Secondary Icon** settings. Both stay on the button whichever one the list shows.
- **Second Icon** picks it. Clear it to remove it again.
- **Layer** puts it **In Front of the Icon** or **Behind the Icon**.
- **Second Icon Color** and **Second Icon Display** color and frame it on their own, so the second icon can
  be smaller, moved to a corner or half transparent while the icon stays as it is.
- A button with states has a second icon per state, like its icon. A state without one shows none.
- The actions **Set Icon**, **Set Icon Display**, **Set Icon Color** and **Set Icon Appearance** change
  it from a flow when their **Which icon** is set to **Secondary Icon**. **Set Icon Display** then also
  offers its **Layer**.
- An action that controls the button's icon, such as album artwork, leaves the second icon alone.
- An older Companion app or stream controller plugin shows only the icon until it is updated.

## Icon appearances

An icon can have more than one appearance: a light and a dark version, or an animated icon and a still
version of it. It stays one icon in **Library > Icon Packs** and in the icon picker, and Macro Deck shows the
appearance that fits:

- **Light** or **Dark** follows the theme of the screen showing the deck: the Macro Deck app, the deck you
  open in a browser and the Companion app. With the theme set to **System**, each of them follows its own
  device's setting.
- **Static** is shown where the system asks for reduced motion, and **Animated** everywhere else. In the
  Companion app that is **Remove animations** on Android and **Reduce Motion** on iPhone and iPad. An animated
  icon without a static appearance keeps playing.
- A device that can't play animations, such as some stream controllers, shows the **Static** appearance when
  there is one.
- When no appearance fits, the icon's own image, the **Default**, is shown.

Icons with appearances have a layered mark in the corner. Double-click an icon, or right-click it and choose
**Appearances…**, to see them. There you add an appearance from an image file, replace or remove one, or use an
existing icon from the same pack as an appearance. That icon then disappears from the pack, and buttons and
actions that used it switch to the icon it became part of. Appearances of icons in Store and plugin packs come
with the pack and can't be changed.

Besides these, you can name appearances yourself, for example **Filled**, **Outlined**, **Monochrome** or
**Red**. In the **Appearances…** dialog choose **Add appearance > Custom appearance…**, type a name and pick
the image. Macro Deck never switches to a custom appearance by itself: you pick it on a button or slider, or
with the **Set Icon Appearance** action. Use Latin letters and digits for the name; letters with accents are
shown without them (Gefüllt becomes Gefullt), and names in other scripts are not supported yet. An icon holds at
most eight appearances in total.

To always show one appearance on a button or slider, pick it under **Icon appearance** next to the icon.
**Automatic** goes back to choosing by theme and motion. A flow can switch it with the **Set Icon Appearance**
action.

When you import images, files named like `play.png`, `play.dark.png` and `play.static.gif` in the same folder
become one icon `play` with a dark and a static appearance. The words `light`, `dark`, `static` and `animated`
work this way, also combined, as in `play.dark.static.png`. Other names import as separate icons as before.

Appearances travel with the icon when you export a pack or a profile. A Macro Deck version without
appearances shows only the default images, and if you go back to such a version, its icon packs lose their
appearances.

## The Included icon pack

Macro Deck ships its own icon pack, **Included**, with simple line icons for hardware, network, battery,
weather and audio, for example for the rings of a **Gauges** widget. It appears under **Library > Icon
Packs** and in the icon picker like any other pack and works on every widget. Like a Store pack it is
read-only and can't be deleted. The icons are grey so they read on dark and light tiles; use **Icon Color**
on a widget to recolor them.

## Icon packs from plugins

A plugin can bring its own icon packs, for example the logos of the services it controls. They appear under
**Library > Icon Packs** and in the icon picker as soon as the plugin is installed, marked **Plugin**; hover
the mark to see which plugin provides the pack. Use their icons on any button, not only on the plugin's own.

These packs are read-only, like icon packs from the Store, and you can't delete them yourself. They update
together with the plugin: an update replaces the icons that changed, and buttons keep showing the icon they
use.

When you uninstall the plugin, or an update no longer includes one of its packs, the pack is deleted. If a
button or an automation still uses one of its icons, the pack stays instead, becomes an ordinary icon pack you
can edit or delete, and Macro Deck shows a notification that says why it was kept. An icon that is only
chosen in a plugin's own settings does not count as used. When the plugin later brings
the same pack back, for example after a reinstall, it takes the pack over again: the pack becomes read-only
once more and any changes you made to it in the meantime are replaced by the plugin's icons.

While a plugin developer runs a plugin from its project, its packs appear the same way. If that plugin is never
installed, the packs stay as ordinary icon packs after the developer stops it.
