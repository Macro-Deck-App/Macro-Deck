---
title: Meld Studio
description: Switch and stage scenes, show layers, toggle effects, go live, record and mix audio tracks in Meld Studio from Macro Deck.
---

The **Meld Studio** integration switches and stages scenes, shows and hides layers, turns effects on and
off, starts your stream and recording, and mutes and mixes your audio tracks. Buttons show what is live in
Meld Studio, and a Slider can control a track's volume.

## What you need

- Meld Studio running, on this computer or another one in your network.
- Its WebSocket server turned on.

## Set it up

1. In Meld Studio, open **Settings**, then **Advanced**.
2. Turn on the WebSocket (WebChannel) server.
3. In Macro Deck, open **Integrations**, choose **Meld Studio** and start its setup.
4. If Meld Studio runs on another computer, open **Advanced configuration** and enter its **Host**. Leave
   **Port** empty unless Meld Studio's WebSocket server uses another port than 13376.
5. Continue. Macro Deck tests the connection and finishes the setup.

Meld Studio's WebSocket server has no password and no encryption. Anyone who can reach it can switch your
scenes and start or stop your stream. For a Meld Studio on another computer, the setup therefore asks you
to confirm with **I understand the risk and want to continue**. Only do that on a network you trust.

Keep Meld Studio running while you use it. When you close it, Macro Deck reconnects on its own after you
start it again.

## Examples

### Make a scene button light up

1. Add an Action Button and give it the action **Show Scene**.
2. Pick the **Scene**.
3. Let the action drive the button's states, see [Button states](/guide/actions/#button-states). The
   button shows **Active** while that scene is live and **Inactive** otherwise.

### Prepare the next scene, then cut to it

1. Add a button for each scene with **Stage Scene**. Its state shows **Active** while that scene is staged.
2. Add one button with **Show Staged Scene** to put the staged scene live.

### Mute the mic and show it on the button

1. Add the action **Set Audio Track Mute** and pick your mic under **Track**.
2. Leave **Mode** on **Toggle**.
3. Let the action drive the button's states and style **Muted** and **Unmuted**. The button follows the mic,
   also when you mute it in Meld Studio.

### Control a track's volume with a Slider

1. Add a Slider. In its **Variable** field, open **Unbound variables** under Meld Studio, then the track.
2. Pick **Gain**. The slider now shows and sets the track's volume from 0 to 100 %.

The track also offers **Muted** and **Monitoring**, which you can show on a button with
[State mapping](/guide/actions/#button-states).

### Toggle a camera layer

1. Add the action **Set Layer Visibility**.
2. Pick the **Layer**. Layers are listed with the scene they are in.
3. Leave **Mode** on **Toggle** and let the action drive the button's states: **Visible** or **Hidden**.

## Actions

| Action | What it does |
| --- | --- |
| Show Scene | Switches the live scene |
| Stage Scene | Stages a scene without showing it |
| Show Staged Scene | Shows the currently staged scene |
| Set Layer Visibility | Shows, hides or toggles a layer |
| Set Effect State | Enables, disables or toggles an effect |
| Start Streaming, Stop Streaming, Toggle Streaming | Starts or stops the stream |
| Start Recording, Stop Recording, Toggle Recording | Starts or stops recording |
| Take Screenshot | Takes a screenshot of the program output, **Horizontal** or **Vertical** |
| Set Audio Track Mute | Mutes, unmutes or toggles an audio track |
| Set Audio Monitoring | Turns an audio track's monitoring on, off, or toggles it |
| Set Volume | Sets an audio track's volume in percent |
| Adjust Volume | Raises or lowers an audio track's volume by **Change by (%)**, for example `5` or `-5` |
| Get Layer Visibility | Saves whether a layer is visible into a variable |
| Get Effect State | Saves whether an effect is enabled into a variable |
| Get Audio Track Mute | Saves whether an audio track is muted into a variable |
| Get Volume | Saves an audio track's volume into a variable |

A button can follow the state of **Show Scene** and **Stage Scene** (**Active** or **Inactive**),
**Set Layer Visibility** (**Visible** or **Hidden**), **Set Effect State** (**Enabled** or **Disabled**),
**Set Audio Track Mute** (**Muted** or **Unmuted**), **Set Audio Monitoring** (**Monitoring on** or
**Monitoring off**), **Toggle Streaming** and **Toggle Recording**. While Meld Studio is not connected, or
when the scene, layer, effect or track no longer exists, these buttons show **Unavailable**.

Actions remember their scene, layer, effect or track and also find it again by name. If you renamed or
removed it in Meld Studio, the action fails and says so: pick it again.

## Variables

| Variable | Shows |
| --- | --- |
| `meld_is_connected` | Whether Macro Deck reaches Meld Studio right now |
| `meld_is_streaming` | Whether you are live |
| `meld_is_recording` | Whether Meld Studio is recording |
| `meld_current_scene`, `meld_current_scene_id` | The live scene's name and id |
| `meld_staged_scene`, `meld_staged_scene_id` | The staged scene's name and id |
| `meld_api_version` | The version of Meld Studio's API |

Each audio track also offers **Gain**, **Muted** and **Monitoring** under **Unbound variables**. Bind the
ones you need, as described in [Variables](/guide/variables/). The suggested name comes from the track name,
with Cyrillic and Greek letters spelled in Latin letters: a track named `Голос` gives `meld_golos_gain`.

## Events

| Event | Fires when |
| --- | --- |
| Scene Changed | The live scene changed. Set **Scene** to react to one scene only |
| Staged Scene Changed | The staged scene changed |
| Streaming Started, Streaming Stopped | The stream started or stopped |
| Recording Started, Recording Stopped | A recording started or stopped |
| Layer Visibility Changed | A layer was shown or hidden. Set **Layer** to react to one layer only |
| Effect State Changed | An effect was enabled or disabled |
| Track Mute Changed | An audio track was muted or unmuted |
| Track Monitoring Changed | An audio track's monitoring was turned on or off |
| Session Changed | A scene, layer, effect or track was added, removed or renamed |
| Connected, Disconnected | Macro Deck connected to Meld Studio or lost the connection |

## Troubleshooting

- **Could not reach Meld Studio**: make sure Meld Studio is running and its WebSocket server is turned on
  under **Settings**, **Advanced**.
- **Not a Meld Studio WebSocket server**: something else answered at that address. Check the host and port,
  then choose **Open setup** in **Integrations** to correct them.
- **Meld Studio has not reported this track's volume yet**: **Adjust Volume** needs the current volume
  first. Try again in a moment.
