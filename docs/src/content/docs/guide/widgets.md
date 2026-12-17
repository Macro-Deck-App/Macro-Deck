---
title: Widgets
description: "The tiles on your deck: buttons, sliders, clocks, graphs, weather, music and more."
---

Everything on your deck is a widget. The **Action Button** runs actions, the others show something and
many of them can run actions too. To add one, unlock the deck, click an empty cell and pick it under
**Select Widget Type**. Drag the corner of a widget to make it bigger.

## Examples

### A volume slider

1. Add a **Slider**.
2. Macro Deck asks which variable it should control. Pick `system_volume_percent` for the default speaker,
   or the volume variable of a single device.
3. Drag it on your phone and the volume follows.

To make it red while the sound is muted, turn on **Color by state** and add a state with a rule on
`system_muted`, see [Slider states](#slider-states).

### A CPU graph that turns red

1. Add a **History Graph** and pick `system_cpu_usage_percent`.
2. Turn on **Color thresholds**. It is green at low load and red at high load.

### A pizza timer

Add a **Countdown**, set the duration in its settings and tap it to start. It turns red when the time is up.
Set **When started** to **Ask for the duration** to pick the time on every start.

### Your stream at a glance

Connect Twitch or YouTube under **Integrations**, then add **Twitch Stream Stats** or **YouTube Stream Stats**
and pick a **Style**, for example **Single value (1x1)** for just the viewer count.

## All widgets

The tiles in a folder:

| Widget | Example |
| --- | --- |
| Action Button | **Scenes**, **Go live**, **BRB** |
| Slider | Mic volume. Turn on **Color thresholds** to color it by the range its value is in, or **Color by state** to turn it red while the mic is muted |
| Clock | The current time and date |
| History Graph | CPU load over the last minutes, green under 50 % and red above 90 % with **Color thresholds** |
| Gauges | CPU, RAM and GPU load side by side as rings with an icon, like a battery overview. **Color thresholds** color each ring by its value instead of a single warning |
| Battery | Your phone's battery, or your phone, headset and controller side by side, colored by how full they are |
| Weather | Today and the next days for your city, or under **Style** > **Compact** just the current temperature, the condition and today's high and low. Press it for the full details |
| Calendar | Today's date with your next meetings, the next few days on a larger widget, or your next meeting and how long until it starts. Press it for the details |
| Email Inbox | How many unread emails are waiting, or the newest emails with sender and subject, from the [email accounts](/guide/email/#connect-an-imap-account) you connected |
| AI Agent Overview | The sessions of your [AI agents](/guide/ai-agents/), those waiting for you first. Press one to answer it |
| AI Agent Session | One session with its status and what it is doing, or every session of a project |
| AI Agent Usage | How much of your AI usage limits is used and when they reset |
| AI Agent Usage Limit | One usage limit as a ring or a bar, with what is used or what remains |
| Music Player | What [Spotify](/guide/spotify/), [Jellyfin](/guide/jellyfin/) or [another player](/guide/music-players/) is playing, with the cover. Give it a **Short Press** action such as **Toggle Play/Pause** to control it. Some players offer extra settings for each widget below the player choice |
| Jellyfin Sessions | What plays on your [Jellyfin](/guide/jellyfin/) servers, on whose device, offered once a Jellyfin server is set up |
| Twitch Chat | Your channel's chat with emotes and badges, offered once a Twitch account is connected |
| Twitch Stream Stats | Whether you are live, your viewers, chatters, followers and subscribers, the stream title, category and uptime, and a small graph, in a style you choose, offered once a Twitch account is connected |
| YouTube Chat | Your live stream's chat, offered once a [YouTube channel](/guide/youtube/) is connected |
| YouTube Stream Stats | Whether you are live, your viewers, likes and subscribers, the stream title and uptime, and a small graph, in a style you choose, offered once a YouTube channel is connected |
| Countdown | A pizza timer that counts down and alerts you when it runs out |
| Stopwatch | How long the current segment of your stream has been running |

When you add a Slider, Macro Deck asks which variable it should show and change, such as a volume, and names
the slider after it; you can change the title in the same dialog. **Skip** adds the slider without a variable
and without a title, and it then uses its own widget variable `slider_value` until you pick one in the widget
editor. Picking a variable there also names a slider that has no title yet.

**Fill from** sets where the slider's fill starts. **Start** fills from the left, or from the bottom of a
vertical slider. **Center** fills from the middle toward the handle, which suits a pan or balance control
with a range such as -100 to 100. **Custom value** fills from a value you enter, in the slider's own units.
A small tick marks where the fill starts when it is not at an end.

### Slider states

**Color by state** gives a slider its own states, the way an Action Button has
[states](/guide/actions/#button-states). Select **Add state**, name it, for example **Muted**, and pick its **Color**; with an
icon, a state can also set the **Icon color**. Then open **State mapping**, the same dialog the Action Button
uses: each rule picks a state when its condition holds, for example **Muted** when `mic_muted` equals `true`.
The first rule that holds wins, and **Fallback** applies when none does. **Default**, the last entry in
both lists and the fallback of a new mapping, keeps the slider's own look. The **Color** of the picked state takes priority over the **Slider
color**, the color thresholds and **Set Accent Color**, and its **Icon color** over the icon's own color. A
state that leaves one of them empty keeps that part as it is. Deleting a state also removes the rules that
pick it.

On a hardware deck, each short press on a Slider moves it one step up, and holding the key moves it one step
down again. At the top and at the bottom the Slider stops. A fine step moves in bigger jumps there, such as
tens for a 0 to 100 slider with step 1. A double tap does not run the slider's Double Tap action, and the key
does not show the value.

Labels and text use the fonts installed on your computer, plus any you import under
[Library > Fonts](/guide/fonts/).

## Moderating from the chat widgets

Press the **Twitch Chat** or **YouTube Chat** widget to open the chat in a larger dialog. It stays at the newest message while
you are at the bottom. Scroll up to read, and the chat stops moving; **Jump to latest** takes you back.

Tap a message to delete it, time out its sender for 1 minute, 10 minutes or 1 hour, ban or unban them. A ban
asks you to confirm first. The dialog says whether the action worked, or why Twitch or YouTube refused it:

- **Twitch did not grant Macro Deck the permission for this action**: reconnect the Twitch account in
  **Integrations** to grant the moderation permissions.
- **Twitch did not allow this**: reconnect the Twitch account in **Integrations** and try again.

While the computer running Macro Deck is locked, the chat dialog keeps showing the chat, but tapping a message
shows that the computer is locked instead of selecting it. Unlock the computer, as for any other action. Some
locked Linux computers behave differently, see [Buttons still work while a Linux computer is locked](/guide/troubleshooting/#buttons-still-work-while-a-linux-computer-is-locked).

On YouTube, **Unban** only lifts bans you made through Macro Deck during the current broadcast; lift other bans
in YouTube Studio. See [YouTube](/guide/youtube/#moderating-youtube-chat).

Your channel's own messages, and messages that reach your chat from another channel's Shared Chat, offer no
actions; moderate those on Twitch. Anyone who can use your deck can moderate through the dialog. To only
show the chat, turn off **Allow moderation in the chat dialog** in the widget's settings. Widgets that a
plugin places in its own profiles open the chat without moderation. The dialog opens on the device you
pressed the widget on, so a press on a hardware deck does not open it.

On a small device or a large widget, change **Size (%)** in the widget's settings to make the chat text bigger or
smaller. 100 is the default and values from 25 to 300 are accepted. The size applies to the widget; the chat
dialog keeps its own.

To make the chat easier to read on your background, pick a **Message color** for the chat text. Pick a
**Name color** to show every chatter's name in that one color instead of each chatter's own color. Reset
either one to go back to the theme's text color or the chatters' own colors. The widget's title and its
status notices keep the theme's text color. Like the size, both colors apply to the widget; the chat dialog
is not affected.

## The Stream Stats widgets

The **Twitch Stream Stats** and **YouTube Stream Stats** widgets work the same way. Pick what the widget shows with **Style** in its settings. Each style names the size it is designed for, and
keeps the same content at any other size, only larger or smaller:

| Style | Shows |
| --- | --- |
| **Overview (3x2)** | Your channel name and live status, the stream thumbnail, title, category and uptime, and a row of stat tiles |
| **Stats row (3x1)** | A row of stat tiles |
| **Live status row (3x1)** | The live status and category, with one number beside them |
| **Single value with graph (2x2)** | One number, the live status and a graph of that number |
| **Single value (1x1)** | One number with a live dot |

For the Overview and the Stats row, **Stats** chooses which tiles appear and in which order: drag a row or use
its arrows. Twitch offers viewers, chatters, followers and subscribers, with the first three on by default.
YouTube offers viewers, likes and subscribers, all on by default. Four tiles fit best in a widget one column wider than the style's size. The Overview also has
**Stream details**, which chooses and orders the title, category (Twitch only) and uptime next to the thumbnail, and
**Show thumbnail**. For the other three styles, **Value** chooses the number they show.

The graph follows the chosen number. It starts when the widget is first shown and begins again after Macro
Deck restarts, so it fills over time; followers and subscribers change slowly, so their graph often stays
flat. Offline, viewers and chatters show a dash, while followers and subscribers stay. Subscribers also show a
dash while Twitch does not report them to Macro Deck. On YouTube, viewers and likes show a dash offline, and
viewers and subscribers also while you hide those counts on YouTube. The Live status row shows the stream title
instead of the category.

Everything the widget shows is also a regular variable of the Twitch integration, named
`twitch_<account>_viewer_count`, `twitch_<account>_chatter_count`, `twitch_<account>_follower_count`,
`twitch_<account>_subscriber_count`, `twitch_<account>_display_name`, `twitch_<account>_stream_title`,
`twitch_<account>_stream_category`, `twitch_<account>_uptime_seconds`, `twitch_<account>_is_live` and
`twitch_<account>_stream_thumbnail_url`. Use them in your own widgets, actions
and conditions. The chatter count is everyone in your chat, including you and bots, and needs one more
permission: if **Integrations** shows that the account lacks it, reconnect the Twitch account. The YouTube
variables are listed on the [YouTube](/guide/youtube/#what-you-can-use) page.

## Countdown and Stopwatch

A **Countdown** counts down from a duration you set in its settings. Tap it to start, tap again to pause
and again to continue; hold it to reset it. When the time runs out the widget turns red with a pulsing
ring until you tap it, which also resets it.

Set **When started** to **Ask for the duration** to choose the time each time instead. Tapping the idle
countdown then opens a dialog with quick choices from 1 minute to 1 hour, or hours, minutes and seconds
to set yourself. After a reset, or once a finished countdown was tapped, the next tap asks again. The
dialog opens on the device you tapped. A hardware deck cannot show it, so a press there starts the
duration entered last and does nothing until one was entered.

A **Stopwatch** starts on a tap, pauses on the next and continues on the one after. Hold it to set it back
to zero. Its ring goes round once a minute.

Both widgets offer their own triggers in the widget editor, so actions can run when something happens:

| Widget | Triggers |
| --- | --- |
| Countdown | **Started** (also when it continues), **Paused**, **Reset**, **Time's Up**, **Dismissed** |
| Stopwatch | **Started** (also when it continues), **Paused**, **Reset** |

They also keep variables of their own, which the widget's own actions can use, for example in **If / Else**
or a **Set Variable** that copies the time into one of your variables:

| Widget | Variables |
| --- | --- |
| Countdown | `countdown_remaining_seconds`, `countdown_running`, `countdown_finished` |
| Stopwatch | `stopwatch_elapsed_seconds`, `stopwatch_running` |

These change every second while a timer runs, so an automation on **Variable Changed** without a filter
runs every second too. A running countdown or stopwatch starts over when Macro Deck restarts. On a
hardware deck, the key shows the widget's label and colors but not the time.

## Gauges

A **Gauges** widget shows up to eight numbers as rings, each with an icon in the middle and its value and an
optional name below. A new one starts with CPU and RAM. The rings arrange themselves for the tile: four of
them sit in two rows on a square tile and in one row on a wide one.

In the widget's settings, pick the ring to edit from the list under **Gauges**. **Add gauge** adds an empty
one, **Delete** removes the one you picked, and **Presets** add a ready ring for CPU, RAM or GPU. A full
widget hides the presets. For the ring you picked:

- Choose a **Variable** with a number and a **Name**. The name can include variables, for example the
  processor's model under its CPU ring.
- **Icon** opens the icon picker. Macro Deck ships the read-only **Included** pack with icons for CPU,
  memory, graphics card, drives, network, battery, temperature, fans, audio and more; any other icon pack
  works too. **Icon Color** recolors the icon.
- **Minimum** and **Maximum** set the values of an empty and a full ring. With **Maximum** at 0 the ring
  uses the variable's own maximum, otherwise the minimum plus 100.
- **Ring color** colors the ring; without one it follows your accent color. **Warning** turns the ring red
  at or above, or at or below, a **Threshold**, for example a CPU that runs hot or a battery that runs low.

**Style** draws every ring of the widget as a full **Ring** or as an open **Arc**.

## Battery

A **Battery** widget shows the charge of your devices: one device, all of them (a new widget starts
with all), or the ones you pick, up to eight on one widget. Each device is a ring or a bar with its icon,
its level and, if you like, its name. On a wide tile a single device gets a large ring with its name and
state next to it; several devices arrange themselves for the tile, as rings side by side or as a list of
bars on a tall one.

The color follows the level, from red when the battery is nearly empty through orange and yellow to green,
and you can move those limits under **Color thresholds**. A charging device turns light blue and shows a
lightning bolt beside its level. Turn off **Charging color** to keep the level colors while charging, turn
off **Show charging indicator** to hide the bolt, or pick **Single color** to give the widget one color of
your own.

- A device that reports no level shows **--**.
- A device that is out of reach, for example an unplugged phone, keeps its name and is shown as not
  connected.
- A device whose app, plugin or integration is not running, or is turned off, shows its last name as not
  available until it is back.

Which devices are offered:

- **Android phones and tablets**, once **Enable ADB** is on under **Settings > ADB**, the **ADB / Android
  Debug Bridge** integration is turned on under **Integrations**, and the device has allowed USB debugging
  for this computer (see [Connect over USB](/guide/usb-connection/)). A phone you unplug stays in the list as
  not connected.
- **Phones and tablets running Macro Deck Companion**, once they reported a battery level and the **Macro
  Deck Companion** integration is turned on under **Integrations**. Each is listed under the name of its
  Companion configuration and stays in the list as not connected when the app disconnects, until Macro
  Deck restarts; deleting the configuration removes it. Deleting the last one turns the integration off,
  so that device is shown as not available instead. The app reports only whether the device is charging,
  so a device plugged in but not charging reads as discharging. An Android phone connected over ADB that also
  runs the Companion app is listed twice, once for each integration; pick either.
- **This computer's battery**, on a laptop, while the **System** integration is turned on. It is listed
  under the computer's name and checked every 15 seconds. A computer without a battery adds nothing.
- **Home Assistant battery sensors you pick.** When you set up or reconfigure Home Assistant under
  **Integrations**, the step **Choose battery sensors** lists every battery sensor of your Home Assistant;
  check the ones you want, up to 64. Each is listed under its Home Assistant device's name, and shows as
  charging when the device also has a battery charging sensor that is on. A sensor that is unavailable, or
  every sensor while Home Assistant is unreachable, shows as not connected. Unchecking a sensor removes it;
  a sensor renamed in Home Assistant has to be picked again. Deleting the Home Assistant configuration turns
  the integration off, so its sensors are shown as not available.
- **Devices from plugins**, such as headsets, controllers or mice, when a plugin you installed reports
  them.

Every device also gets [battery variables](/guide/variables/#battery-variables), seven per device.
