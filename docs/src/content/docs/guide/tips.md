---
title: Tips and tricks
description: Smaller things worth knowing when using Macro Deck.
---

## Editing the deck

Unlock the deck to edit it, lock it to press buttons.

| Shortcut | Does |
| --- | --- |
| Ctrl/Cmd + A | Select all widgets |
| Ctrl/Cmd + C, X, V | Copy, cut, paste widgets |
| Ctrl/Cmd + Shift + C, V | Copy a widget's style, paste it onto the selection |
| Delete | Delete the selection |
| Esc | Clear the selection |
| Shift + click on Save | Save and close the widget editor |

- **Select several widgets** by dragging a box around them. The box can start in the empty space around the
  grid, which helps when the grid is full. Hold Ctrl/Cmd to add to the selection.
- **Clear the selection** by clicking the empty space around the grid or an empty cell.
- **Paste somewhere specific:** right-click a free cell.
- **Give several widgets the same look:** right-click the widget that looks right and choose
  **Copy Style**, then select the others, right-click one of them and choose **Paste Style**. Only the
  look is copied: colors, font and label styling, border, and an Action Button's icon color, zoom and
  position, and its second icon's color, display and layer. Labels, icons, actions and variables stay as
  they are.
  - A button with several states passes on the look it is showing right now, and the buttons you paste
    onto take it for all of their states.
  - Between different widget types only what both have is copied, such as the background color and
    the border. Widgets from plugins and integrations take the border and, where they support it, the
    background color.
- **Edit several widgets at once:** select widgets of the same type, right-click one of them and choose
  **Edit N widgets**. The editor opens with the values of the top-left widget of the selection. Change
  what you want and choose **Apply to N widgets**: only the fields you changed are written, to every
  selected widget. Everything else stays as each widget had it.
  - On Action Buttons a changed color, font, label style, border, icon color, icon display or a second
    icon's color, display or layer goes into every state of every button. Actions you add are appended to
    each button under the same trigger.
  - Some things are still edited per widget: states, existing actions, additional labels and lists such
    as the gauges of a Gauges widget or thresholds. An icon, a second icon or label text is applied to
    buttons with a single state only; buttons with several states keep theirs. Giving two states different values
    for the same setting works per button only. Macro Deck tells you when part of a change was left out.
  - A value the top-left widget already has counts as unchanged. To give it to the others, use
    **Copy Style** and **Paste Style**, or apply a different value first and the wanted one in a second
    round.
  - The widgets are written one after another and there is no undo, so check the selection first.
- **Try a button without opening it:** right-click it and choose **Run**. It runs the Short Press actions
  as if you pressed the button, so a button set to **Cycle states on tap** also moves to its next state.
- **Drop an image, an app or a shortcut** on a tile to use it as the background.

## Backgrounds

- **Color a widget's background:** open the widget and pick a **Background Color**.
  Action Button, Slider, Clock, Countdown, Stopwatch, Weather, History Graph, Gauges, Battery, Music
  Player, Twitch Chat and YouTube Chat all have one.
  **Reset** returns to the default look; on a Music Player that is the album art's color.
- **Let the folder background show through:** open the color field and choose the checkered
  **Transparent** swatch. The tile loses its own background and shadow, the border stays.
- **Set Background Color** changes it from an action, and **Reset** there clears it again.
- **Style an Action Button's label:** in the **Label** tab, turn off **Label Shadow**, give the text an
  outline with **Label Outline** and the width next to it, or frame it with **Label Box Border** and its
  width. A width appears once its color is set. Each state can have its own. The Companion app shows
  all of this; hardware devices keep the default label look for now.
- **Place an Action Button's label anywhere:** in the **Label** tab, **Horizontal position** and
  **Vertical position** slide the label across the button, from 0 (flush left or top) over 50 (centered)
  to 100 (flush right or bottom), so it always stays inside the button. **Align** and **Position** are
  shortcuts for the nine usual places and set the two sliders for you. **Reset** next to the **Position**
  heading puts the label back in the center; in a state it returns to the position the button itself has.
- **Drag a label in the preview:** in an Action Button's editor, grab a label in the button preview at
  the top and drag it where you want it. The position sliders follow, and dragging another label picks
  it in the list.
- **Fold away label settings you do not need:** the **Label** tab is split into **Text**, **Typography**,
  **Position** and **Appearance**. Click a heading to collapse or expand it; Macro Deck remembers that for
  every button. A dot next to a heading shows that something in it differs from the default, and **Reset**
  beside the dot returns only that section to its defaults.
- **Give an Action Button several labels:** in the **Label** tab, choose **Add label**. A button can have
  up to four. The list at the top of the tab picks the label you are editing, and each one has its own
  text, font, size, color and position. The menu next to the list works on the label you picked:
  **Duplicate** adds a copy of it, **Copy** remembers it, **Paste as new label** and **Replace with copied
  label** bring a copied label into this or any other button or state, and **Remove** deletes it. The
  first label cannot be removed.
  - Every label can show variables, and a label whose text cannot be shown displays `n/v` on its own
    while the others stay as they are.
  - A button with several states keeps a separate set of extra labels for each state. Turning **Multi
    state** on therefore hides the extra labels you added before; they are kept and return when you turn
    it off again.
  - **Set Label**, **Set Label Color** and **Set Font** have a **Label to change** setting. It starts at
    **Label 1**; picking a label the button does not have yet adds it.
  - The Companion app shows every label where you placed it. Hardware devices show only the first
    label until they support more.
- **Hide empty cells:** set **Empty cells** to **Transparent** in the profile's settings, and the running
  deck shows only its widgets on the folder background. A folder's grid settings can override it with
  **Visible** or **Transparent**; **Inherited** takes the value from the parent folder, then the profile.
  While you edit the deck, hidden empty cells show a dashed outline, so you can still place widgets. The setting
  does not apply to hardware devices.

## Your color palette

Every color field opens a popover with a color picker and your color palette, which starts with Macro
Deck's default colors. Pick a color and select **+** to add it, and it shows up in every color field from
then on, including those of plugins. To remove one, hover over it and select its **×**, or focus it and
press Delete; this works for the default colors too. **Settings > Appearance > Color palette** lists every
color, lets you add and remove them, and **Restore default colors** brings the defaults back. The palette
holds up to 24 colors. A field that cannot be translucent only shows the palette's opaque colors.

## Colors from a variable

Keep your colors in **Color** variables and change a whole deck at once. Create a user variable of type
**Color** on the **Variables** page, for example `primary` with `#3366ff`. Its value is `#rrggbb`, or
`#rrggbbaa` for a translucent color; the **Opacity** slider sets the last two digits.

Every color picker of a widget, a color threshold band, a folder's or profile's grid **Background**, the
**Accent** color in **Settings > Appearance** and the color of an action such as **Set Background Color**
opens a popover when you select it; switch its tab from **Color** to **Variable**. Choose a
**Color variable**, then **Add modifier** to derive a shade from it:

| Modifier | Does |
| --- | --- |
| **Brighten**, **Darken** | Makes the color lighter or darker by **Amount** percent |
| **Set opacity** | Sets how opaque the color is, from 0 to 100 percent |
| **Increase opacity**, **Reduce opacity** | Makes the color more opaque or more transparent by **Amount** percent |
| **Increase saturation**, **Reduce saturation** | Makes the color more vivid or greyer by **Amount** percent |
| **Shift hue** | Turns the color around the color wheel by **Amount** degrees |
| **Mix** | Blends in another color or color variable, chosen under **Mix with**, by **Amount** percent |

Modifiers apply from top to bottom, so a button can use `primary` darkened by 20 % at 70 % opacity while a
slider uses `primary` as it is. Change the variable, by hand or with **Set Variable**, and every widget,
folder and the accent color that use it update right away.

- The accent color stays opaque, so the opacity modifiers have no effect there.
- An action's color is worked out when the action runs. **Set Background Color** with a variable writes the
  color the variable has at that moment; the widget does not keep following the variable.
- If the variable is deleted, unavailable or no longer a **Color**, the field falls back to the theme's color.
  A color threshold band whose variable is missing has no color of its own: that range shows the widget's
  own color, and the other bands keep theirs.
- Only **Color** variables work. A **Text** variable that holds `#3366ff` is not offered and does not work in
  a template either; create a Color variable instead.
- The same works in text, as a template: `{{ vars.primary | color | color_darken: 20 | color_opacity: 70 }}`
  gives the color as `#rrggbbaa`. The other modifiers are `color_lighten`, `color_saturate`,
  `color_desaturate`, `color_increase_opacity`, `color_reduce_opacity`, `color_hue` and
  `color_mix: "#ffffff", 50` or `color_mix: vars.other, 50`. A fixed color works too:
  `{{ "#ff0000" | color_darken: 10 }}`.
- Hardware devices show these colors without transparency. Older versions of the Companion app show the
  theme's color instead of a translucent one.
- Colors with transparency now look translucent on the deck. A color stored as `rgba(...)` or `#rrggbbaa`,
  for example by a plugin, used to be drawn fully opaque.

:::caution
If you go back to an older Macro Deck version after creating a Color variable, that version cannot read your
variables and starts without any of your user variables. Delete your Color variables before you go back.
:::

## Colors from the playing album

Macro Deck offers an **Album color** Color variable for every music player you have set
up, for example Spotify or each SinusBot you added. Its value is the average color of the cover of that
player's current song. Choose it as the **Color variable** of a widget's background, then use **Add
modifier** to derive text and icon colors that stay readable, for example **Darken** or **Brighten** the album
color, or **Mix** it with white.

- Each player has its own variable, so a widget follows exactly the player you pick. A player you add later
  gets its variable as soon as it appears.
- The variable keeps the last cover color when the player is paused, stops or disconnects, and changes when
  the next cover shows up. It only has no value until the player has shown a cover once since Macro Deck
  started; then fields that use it show the theme's color. A field that follows a variable does not remember
  the color you picked before, so set it again if you stop using the variable.
- The colors of icons and text do not adjust on their own to the album color; pick modifiers that suit your
  covers.
- The variables are always available: they come with Macro Deck and are not listed under **Integrations**.

## Finding a widget type

When you add a widget, type in the search field to filter by name, description or integration. Widgets
from a plugin show the plugin's name as a badge; widgets that come with Macro Deck, such as Twitch or
Calendar, show none. Click the **star** on a widget type to keep it at the top of the list for everyone who
edits this Macro Deck, and switch between tiles and a compact list next to the search field.

Next to the search field you also choose the order of the list. **Default** shows the most used widgets
first, in the same order whatever language Macro Deck is in. **Alphabetical** sorts by name, and **By type**
lists the widgets that come with Macro Deck and those from plugins under their own headings. Starred widgets
stay at the top in every order. The order and the view are remembered on this device only, while stars are
shared.

## Pinned widgets

Pin a widget to show it in **every folder of the profile**, or in **a folder and its subfolders**.
Good for a clock or a **Go Back** button.

## Battery levels

- **Your phone's battery on the deck:** under **Settings > ADB** turn on **Enable ADB**, turn on the
  **ADB / Android Debug Bridge** integration under **Integrations**, connect the phone once and allow USB
  debugging, then add a **Battery** widget. See [Battery](/guide/widgets/#battery).
- **Phones and tablets with the Companion app** appear in the Battery widget by themselves once they connect.
- **Your laptop's battery** appears while the **System** integration is on.
- **Sensors from Home Assistant:** reconfigure Home Assistant under **Integrations** and check the battery
  sensors you want in **Choose battery sensors**, for example the remote or the smoke detector.
- **Headsets, controllers and more** appear in the same widget when a plugin reports them.
- **React to a low battery:** every device has a `battery_..._level` variable, so an automation on
  **Variable Changed** with an **If / Else** can warn you or change a button's color when it drops. See
  [Battery variables](/guide/variables/#battery-variables).

## Variables in text

Labels and many action parameters accept variables:

```
Deaths: {{ vars.deaths }}
```

Random values work the same way. Use `{{ math.random 1 7 }}` for a whole number from 1 to 6 (the maximum is
not included) and `{{ math.uuid }}` for a random unique id. Put one in the value of a **Set Variable** action
to store a new random number in a variable each time the action runs. A template variable that already holds
`math.random` gets a new number from the **Refresh Template Variable** action. For a Boolean or Color variable, the
`{{ }}` button next to the value switches the field to a template; empty the field and click elsewhere to go back.

## A folder that opens by itself

**Automatic activation** opens a folder on a device when an app gets focus, for example your
**Photoshop** folder, and can return to the previous folder when you switch away. On Linux, see
[Keyboard actions or Automatic activation do not reach an app on Wayland](/guide/troubleshooting/#keyboard-actions-or-automatic-activation-do-not-reach-an-app-on-wayland).

## Actions

- Copy and paste actions between flows with Ctrl/Cmd + C and V.
- Select several actions to copy, cut, duplicate or delete them together: Ctrl-click (Cmd-click on macOS) adds or
  removes one action, Shift-click selects everything from the last action you clicked, and Ctrl/Cmd + A selects every
  action in the same list. A selection stays inside one list, for example one branch of an **If / Else**. Cut
  actions and paste them into another button, script or automation to move them all there; they leave their old
  place once you save where you pasted them. Esc or a click on empty space clears the selection.
- Right-click actions and choose **Move to script…** to turn them into a script that a **Run Script** action then
  runs. See [Move actions into a script](/guide/automations/#move-actions-into-a-script).
- Drag actions to reorder them.
- **Run** in the editor runs the actions right away, without pressing the button.
- Use **Switch** instead of several **If / Else** blocks when one value has many outcomes, for example a
  button that does something different for each repeat mode of a music player.
- **Color thresholds** color a slider, history graph or gauge by its value: green, yellow, orange and red by default.
  Drag a handle on the bar to move a limit, click the bar to add a limit there, and select a range to recolor
  or remove it. **Reset to defaults** brings back the standard ranges.
- **Set Accent Color** recolors a widget that has an accent color, such as a slider or history graph. On those
  two it only shows while their color thresholds are off, and on a slider also not while
  [**Color by state**](/guide/widgets/#slider-states) picks a state with a **Color**. Put it inside an
  **If / Else** on a value for a rule thresholds cannot express. **Reset** returns to your theme color.
- **Control any OBS output:** **Start Output**, **Stop Output** and **Toggle Output** work on every output OBS
  lists by name, including the ones OBS plugins add, such as a multi-RTMP stream or a second recording.
  **Get Output State** writes whether an output is active into a variable, and **Toggle Output** can drive the
  button's states. An output you chose that OBS does not list right now stays selected and is marked
  unavailable, and running the action then reports that the output does not exist. These actions need an OBS
  whose obs-websocket is version 5.7 or newer; with an older one they report that.

## Approvals

A step that uses a stored secret, such as a webhook URL or a token, only runs in the form you saved it in
the app. If something else changed it, the step pauses, Macro Deck tells you in the notifications, and
**Approvals** appears in the sidebar and lists it with what changed. Check the values, then choose
**Approve**. Until then the step is skipped and the rest of the flow still runs. If you did not make that
change, choose **Decline**: the step leaves the list and keeps being skipped. To use the step again, edit
it in the app. If it is changed outside the app once more, it shows up in **Approvals** again. Once nothing
is waiting, **Approvals** leaves the sidebar again.

## Share and back up

- Export a widget, folder or profile and import it anywhere, or share the file.
- **Settings > Backups** makes backups on demand and automatically before every update. See
  [Backups](/guide/backups/).

## Test automations

**Developer Tools > Trigger event** fires an event for real. Every automation listening to it runs.

## Start in the tray

**Settings > Startup > Start minimized to tray** keeps the window closed whenever Macro Deck starts, at
sign-in and when you open it yourself. It does not need **Start with system**. Macro Deck then runs from
the system tray, or the menu bar on macOS. Open Macro Deck again, or use its tray icon, to show the
window. Opening a profile file or a Macro Deck link still opens the window, and so does a restart after
an update. On a Linux desktop without a system tray, opening Macro Deck again is the way back to the
window.

## Language

**Settings > Language** switches every connected client at once, without a restart. Macro Deck is
available in English, German, French, Spanish, Italian, Dutch, Brazilian Portuguese, Czech, Polish,
Russian, Ukrainian, Turkish, Arabic, Hindi, Indonesian, Japanese, Korean, Simplified Chinese and
Traditional Chinese. **System** follows the operating system's language and uses English when Macro Deck
does not have it.

In Arabic the app reads right to left. Your deck keeps its layout: buttons stay where you placed them in
every language.

## Open source licenses

Macro Deck is built on open source software. **Settings > About > Open source licenses** lists every
third-party component it includes, with its license and the full license text; search by name or license.
On a phone or tablet, the web client's settings offer the same list under **Open source licenses**. The
files `LICENSE`, `NOTICE` and `THIRD-PARTY-NOTICES` also sit next to the Macro Deck host in the installation
folder, and the Linux AppImage adds a notices file for the system libraries it bundles.
