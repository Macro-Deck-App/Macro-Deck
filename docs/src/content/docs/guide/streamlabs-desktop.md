---
title: Streamlabs Desktop
description: Switch scenes, go live, record, save replays and control sources and audio in Streamlabs Desktop from Macro Deck.
---

The **Streamlabs Desktop** integration switches scenes, starts and stops your stream, recording and replay
buffer, and shows, hides and mutes your sources. Buttons can show whether you are live, and your flows can
react when something changes in Streamlabs Desktop.

## What you need

- Streamlabs Desktop (formerly Streamlabs OBS) running, on this computer or another one in your network.
- Its remote control switched on, and the API token it shows.

## Set it up

1. In Streamlabs Desktop, open **Settings**.
2. Open **Remote Control**. In newer versions it is under **Mobile**, **Third Party Connections**, and you
   have to switch it on there.
3. Click the QR code and choose **show details** to reveal the API token.
4. Copy the token.
5. In Macro Deck, open **Integrations**, choose **Streamlabs Desktop** and start its setup.
6. Paste the token under **API token**.
7. If Streamlabs Desktop runs on another computer, open **Advanced configuration** and enter its
   **Address**. Leave **Port** empty unless you know Streamlabs Desktop uses another port than 59650.
8. Continue. Macro Deck tests the connection and finishes the setup.

When you generate a new token in Streamlabs Desktop, run the setup again with the new one.

## Examples

### Go live with one button that shows it

1. Add an Action Button and give it the action **Toggle Streaming**.
2. Let the action drive the button's states, see [Button states](/guide/actions/#button-states).
3. Style the states **Not streaming** and **Streaming**, for example gray and red. The button now shows
   whether you are live, also when you start the stream in Streamlabs Desktop.

### Make a scene button light up

1. Add the action **Set Scene** and pick the **Scene**.
2. Let the action drive the button's states. It shows **Active** while that scene is on air and
   **Inactive** otherwise.
3. Repeat for each scene to build a scene switcher.

### Save a replay of the last moments

1. Start the replay buffer with **Start Replay Buffer**, or put **Toggle Replay Buffer** on its own button.
2. Add a button with **Save Replay**. Each press writes the current replay buffer to disk.

### Turn the music down a notch

1. Add the action **Set Audio Volume** and pick the **Audio source**.
2. Set **Mode** to **Decrease by** and **Volume (%)** to `10`.
3. Add a second button with **Increase by** to turn it back up. The percentage is the fader position
   Streamlabs Desktop shows, not a decibel value.

### Show how long you have been live

Put `{{ vars.streamlabs_streaming_seconds }}` in a button's label. It counts the seconds since the stream
went live and has no value while you are offline.

## Actions

| Action | What it does |
| --- | --- |
| Set Scene | Switches the active scene |
| Start Streaming, Stop Streaming, Toggle Streaming | Starts or stops the stream |
| Start Recording, Stop Recording, Toggle Recording | Starts or stops recording |
| Start Replay Buffer, Stop Replay Buffer, Toggle Replay Buffer | Starts or stops the replay buffer |
| Save Replay | Writes the current replay buffer to disk |
| Set Source Visibility | Shows, hides or toggles a source in a scene |
| Get Source Visibility | Saves whether a source is visible into a variable |
| Mute Audio Source | Mutes, unmutes or toggles an audio source |
| Set Audio Volume | Sets, raises or lowers an audio source's volume |
| Get Audio Source State | Saves an audio source's **Volume (%)** or whether it is **Muted** into a variable |
| Scene Item Action | Runs a transform on a source: **Fit to screen**, **Center on screen**, **Stretch to screen**, **Reset transform**, **Flip horizontally**, **Flip vertically** or **Rotate** by a number of **Degrees** |
| Toggle Studio Mode | Turns studio mode on or off |
| Studio Mode Transition | Transitions the studio mode preview to the live output |

A button can follow the state of **Set Scene** (**Active** or **Inactive**), **Toggle Streaming**
(**Streaming** or **Not streaming**), **Toggle Recording** (**Recording** or **Not recording**), and
**Toggle Replay Buffer** and **Toggle Studio Mode** (**On** or **Off**). While Streamlabs Desktop is not
connected, these buttons show **Unavailable**.

## Variables

| Variable | Shows |
| --- | --- |
| `streamlabs_is_connected` | Whether Macro Deck reaches Streamlabs Desktop right now |
| `streamlabs_current_scene` | The active scene |
| `streamlabs_scene_count` | How many scenes you have |
| `streamlabs_is_streaming` | Whether you are live |
| `streamlabs_streaming_status` | `offline`, `starting`, `live`, `ending` or `reconnecting` |
| `streamlabs_streaming_seconds` | How long the stream has been live, in seconds |
| `streamlabs_is_recording` | Whether Streamlabs Desktop is recording |
| `streamlabs_recording_status` | `offline`, `starting`, `recording` or `stopping` |
| `streamlabs_recording_seconds` | How long the recording has been running, in seconds |
| `streamlabs_replay_buffer_active` | Whether the replay buffer is running |
| `streamlabs_replay_buffer_status` | `offline`, `running`, `stopping` or `saving` |
| `streamlabs_studio_mode_active` | Whether studio mode is on |

## Events

| Event | Fires when |
| --- | --- |
| Scene Changed | The active scene changed. Set **Scene** to react to one scene only |
| Streaming Started, Streaming Stopped | The stream started or stopped |
| Streaming Status Changed | The stream moved between offline, starting, live, ending and reconnecting |
| Recording Started, Recording Stopped | A recording started or stopped |
| Recording Status Changed | The recording moved between offline, starting, recording and stopping |
| Replay Buffer Started, Replay Buffer Stopped | The replay buffer started or stopped |
| Studio Mode Changed | Studio mode was turned on or off |
| Source Mute Changed | An audio source was muted or unmuted. Set **Audio source** to react to one source only |
| Source Visibility Changed | A source was shown or hidden in a scene. Set **Scene** and **Source** to narrow it |
| Connected, Disconnected | Macro Deck connected to Streamlabs Desktop or lost the connection |

## Troubleshooting

- **Could not reach Streamlabs Desktop**: check that it is running and that remote control is switched on.
- **Streamlabs Desktop rejected the API token**: the token was regenerated or remote control was switched
  off. **Integrations** shows this as an issue. Choose **Open setup** and paste the current token.
