---
title: Themes
description: Change the look of Macro Deck with a built-in theme, get one from the Store or make your own in the theme editor.
---

A theme sets the colors, corners, shadows, font and layout of Macro Deck. Choose one under
**Settings > Appearance > Theme**. It changes right away in Macro Deck, in every deck in a browser and on
hardware decks whose keys Macro Deck draws as pictures. The Companion app does not use themes yet and keeps
following light or dark mode and the accent color.

| Theme | Look |
| --- | --- |
| **Macro Deck 3** | The default, in light and dark. |
| **Macro Deck 2** | Inspired by Macro Deck 2: gray surfaces, blue accent, a narrow sidebar that stays collapsed, folders next to it and filled empty tiles. Dark only. |
| **Macro Deck Classic** | A throwback to the first Macro Deck: dark gray, light gray tiles, square corners and thin white lines. Dark only. |

While a theme has only one mode, **Theme mode** can't be changed. Your choice is kept and applies again
with a theme that has both.

Your own accent color and app font win over the theme. To use the theme's font, set the font to **Theme
default**. A font that is not installed on this computer is skipped, for example Tahoma on most Linux
systems.

## Get a theme from the Store

Choose **Themes** in the [Store](/guide/store/#the-store), open a theme and install it. Its page shows what it looks
like and whether it is made for dark mode, light mode or both. Once it is installed, **Use** on the same page switches
to it. Updates work [like those of icon packs](/guide/updates/#extension-updates).

## Make your own theme

1. Open **Library > Themes** and choose **Create theme**. The **Theme editor** opens next to the page.
2. Give the theme a name and change what you like. Macro Deck itself is the preview: every change shows
   right away, and you can switch pages while you edit.
3. Choose **Save**. The theme is stored and used from now on, also in every connected browser. Until then
   only this window shows your changes.

The editor starts with the theme in use, and your theme stores only what you change. A value marked
**Inherited** comes from the theme under **Based on**. A value marked **Follows** takes a color you changed:
change **Cards and lists**, and the sidebar, the bars, the side panels and the deck tiles follow until you
give them a color of their own. The arrow next to a value of your own returns it to the inherited one.

| Part | What it changes |
| --- | --- |
| **Fonts** | The fonts to try, in order. The first one installed on the computer Macro Deck runs on is used. Pick an installed font or type the name of another one. **Use system font** drops the fonts of the base theme. |
| **Layout** | Navigation, how the current page and the selected list entry are marked, the side of the folders, empty tiles, and the style of switches, input fields, buttons and option bars. |
| **Colors** | Accent, backgrounds, borders, text, status and value colors. Dark and light have their own, except for the accent. Pick the one you edit under **Mode in the preview**. |
| **Sizes** | Corners, spacing, text and the height of controls and bars. |
| **Shadows** | Up to eight layers for each kind of shadow. |
| **Background images** | A picture behind the navigation and one behind the deck, for dark and light separately. |
| **Icons** | Your own picture for each icon of the interface. Only its shape is used, the color comes from the theme. Icons on your widgets don't change. |

Pictures can be PNG, JPEG, WebP or SVG files of up to 8 MB, 30 MB per theme. A picture is stored without its
metadata, and an animated one as a still picture. A folder with a background of its own keeps it.

**Filter settings** finds a value by its name. **Undo** and **Redo** are at the top. If you close the editor
with changes you have not saved, Macro Deck asks first. Your changes also survive a restart of Macro Deck
while its window stays open.

While you edit, the preview shows the accent color and font of the theme. After saving, your own ones win
again as described above.

An [AI client](/guide/ai-clients/) connected to Macro Deck can also make a theme for you. You can edit it here like
any other of your themes.

## Manage your themes

**Library > Themes** shows every theme with a small preview, or with the picture its author chose. Pick one for
your own theme under **Image in the library** in the editor, for example a screenshot of your deck. A copy of a
theme starts without that picture. **Use** applies one. You can edit, duplicate,
export and delete your own themes. A theme that comes with Macro Deck can only be duplicated, and you edit
the copy.

A theme from the Store is marked **Store** and can't be edited or exported, because its next update would replace your
changes. Duplicate it to make a version of your own. **View in Store** opens its Store page, and the trash icon
uninstalls it.

Deleting a theme removes its file. If it is in use, Macro Deck switches to its default theme. Pictures that no theme
uses any more are removed when Macro Deck starts, once they are a week old.

## Import and export

**Export** saves a theme with its icons and pictures as a `.macroDeckTheme` file you can share. To import
one, choose **Import** under **Library > Themes**, drop the file on that page or open it with Macro Deck.
A plain `.json` file with a theme but no pictures works too.

Importing a theme with the same id again replaces the earlier version. Values Macro Deck can't use are named
after the import and come from the base theme instead; the rest of the theme still works. A file that is
not a theme, that is damaged, or that was made for a newer version of Macro Deck is refused.

If you pack a `.macroDeckTheme` file yourself, put a picture named `preview.png` or `preview.jpg` next to
`theme.json` and list it in `manifest.json` like every other file. It can be up to 8 MB and 4096 pixels wide or high.

## The theme file

You can also write a theme by hand as a `.json` file of up to 256 KB. To add icons and pictures, import it and
use the editor, which exports the finished package. The file names only what it changes. Everything else comes from the
theme it extends or, for the roles listed below, from a color you did change:

```json
{
  "schemaVersion": 1,
  "id": "sunset",
  "name": "Sunset",
  "author": "Your name",
  "version": "1.0.0",
  "description": "Warm colors for the evening",
  "extends": "macro-deck-3",
  "accent": { "default": "#ff7a18" },
  "metrics": { "radius.medium": 12 },
  "layout": { "navigation": "rail" },
  "variants": {
    "dark": {
      "colors": {
        "background.primary": "#1b1014",
        "background.secondary": "#241519"
      }
    }
  }
}
```

- `id` uses lowercase letters, digits and hyphens. `extends` is `macro-deck-3`,
  `macro-deck-2` or `macro-deck-classic`.
- Colors are `#rrggbb` or `#rrggbbaa`. Sizes are plain numbers in pixels.
- The color names are `background.` with `primary`, `secondary`, `tertiary`, `elevated`, `hover`,
  `navigation`, `control`, `header`, `footer`, `panel` or `tile`, `border.` with `default`, `light`,
  `overlay` or `panel`, `text.` with `primary`, `secondary`, `muted`, `navigation` or `footer`, and
  `danger.`, `success.` and `warning.` with `default` or `muted`. To see every name, change a value in the
  editor and export the theme.
- `background.navigation`, `header`, `footer`, `panel` and `tile` follow `background.secondary`,
  `background.control` follows `background.primary`, `border.panel` follows `border.default`,
  `text.navigation` follows `text.secondary` and `text.footer` follows `text.muted`, as long as the file
  sets only the color they follow.
- `variants` holds changes for `dark`, `light` or both. Add `"modes": ["dark"]` for a theme that is dark
  only.
- `preview` names the picture for the library when the file of the package is not called `preview.png` or
  `preview.jpg`.
- `version` has the form `1.0.0`. `description` has at most 500 characters.
- `typography.fontFamilies` lists up to eight font names. An empty list stands for the system font.
- `layout` holds these options. The first value is the look of Macro Deck 3:

  | Option | Values |
  | --- | --- |
  | `navigation` | `collapsible`, `rail` |
  | `navigationSelection` | `tinted`, `bar`, `solid`, `marked` |
  | `listSelection` | `tinted`, `solid`, `marked` |
  | `folders` | `end`, `start` |
  | `emptyTiles` | `subtle`, `solid` |
  | `switches` | `classic`, `filled`, `outlined` |
  | `fields` | `outlined`, `underlined`, `glow` |
  | `buttons` | `flat`, `raised` |
  | `segments` | `accent`, `raised` |

- Style sheets and scripts are not supported.

Macro Deck does not check whether text stays readable on your colors, so look at a few pages after a
change.
