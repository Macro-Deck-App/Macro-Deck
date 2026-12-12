---
title: OBS Studio
description: How Macro Deck changes what OBS Studio sources show, turns audio monitoring on and off, switches profiles and scene collections, follows changes in OBS and reacts to events your OBS scripts send.
---

Macro Deck connects to OBS Studio through its built-in WebSocket server (obs-websocket 5.x). Add the
connection under **Integrations**, then use OBS actions, variables and triggers in your deck.

## What you need

- OBS Studio 28 or newer, on this computer or another one in your network. These versions come with
  obs-websocket 5, the WebSocket server Macro Deck talks to.
- The WebSocket server enabled in OBS.
- The server's port and password. In OBS, open **Tools** > **WebSocket Server Settings** to find them.

## Set it up

1. In OBS, open **Tools** > **WebSocket Server Settings** and note the port and the password.
2. In Macro Deck, open **Integrations**, choose **OBS Studio** and start its setup. The step is called
   **Connect OBS Studio**.
3. Enter a **Configuration name**, for example `Local`. Macro Deck names the OBS variables after it, see
   [Variables](#variables).
4. Leave **Host** at `127.0.0.1` when OBS runs on this computer. When OBS runs on another computer, enter
   that computer's address.
5. Leave **Port** at `4455`, the OBS default, unless OBS shows another port.
6. Enter the **Password** from OBS. Leave it empty if authentication is turned off in OBS. Macro Deck stores
   it encrypted.
7. Continue. Macro Deck tests the connection and finishes the setup.

Keep OBS running while you use it. When you close OBS, Macro Deck keeps trying to reconnect and picks it up
again on its own after you start it.

To control more than one OBS, for example on your gaming PC and on your streaming PC, set up one
configuration for each. Every OBS action has a **Configuration** field where you pick which OBS it controls.

## Examples

### Switch a scene and see when it is live

1. Add an **Action Button** and give it the OBS action **Set Scene**.
2. Pick your OBS under **Configuration** and the scene under **Scene**.
3. Accept the editor's offer to let the action drive the button's states, see
   [Button states](/guide/actions/#button-states).
4. Give the **Active** state a bright color.

The button lights up while its scene is live, also when you switch scenes in OBS. Make one button per scene.

### Start and stop the stream with a long press

1. Add an **Action Button** and put the action **Toggle Streaming** under **Long Press**.
2. Let the action drive the button's states.
3. Style **Not streaming** and **Streaming**, for example **Streaming** in red.

A quick tap does nothing, so you cannot end the stream by accident.

### Mute your mic and see it

1. Add an **Action Button** with the action **Mute Input**.
2. Pick your mic source under **Input** and leave **Mode** on **Toggle**.
3. Let the action drive the button's states and give **Muted** a red color and a crossed-out mic icon.

The button can lag behind a change you make in OBS itself by a couple of seconds. For an instant update,
see [Changes show up quickly](#changes-show-up-quickly).

### Save a replay

1. Add a button with the action **Toggle Replay Buffer** to start the replay buffer. Its states are **Off**
   and **On**.
2. Add a second button with the action **Save Replay Buffer**.
3. To get a message for each saved clip, create an [automation](/guide/automations/) with the OBS event
   **Replay Buffer Saved**. It carries the clip's file path.

### Show the stream time on a button

1. Add an **Action Button**.
2. Set its label to `{{ vars.obs_local_streaming_timecode }}`. For recording, use
   `{{ vars.obs_local_recording_timecode }}`.
3. To color the button while OBS records, use **State mapping** with the variable **Recording**, see
   [Button states](/guide/actions/#button-states).

`local` stands for the configuration name `Local`. With another name, the part in the middle changes, see
[Variables](#variables).

### One "Go live" script

1. Create a [script](/guide/automations/) named `Go live`.
2. Add **Set Scene** with your live scene.
3. Add **Mute Input** with your mic under **Input** and **Mode** set to **Unmute**.
4. Add **Start Streaming**.
5. Give a button the action **Run Script** with `Go live`.

### Record every stream

1. Create an [automation](/guide/automations/) with the OBS event **Streaming Started**.
2. Add the action **Start Recording**.
3. Create a second automation with **Streaming Stopped** and the action **Stop Recording**.

## Actions

| What | Actions |
| --- | --- |
| Scenes | **Set Scene**, **Set Preview Scene**, **Toggle Studio Mode** |
| Profiles and scene collections | **Set Profile**, **Set Scene Collection** |
| Streaming | **Start Streaming**, **Stop Streaming**, **Toggle Streaming** |
| Recording | **Start Recording**, **Stop Recording**, **Toggle Recording**, **Pause/Resume Recording**, **Split Recording File**, **Create Recording Chapter**, **Set Recording Directory** |
| Replay buffer | **Start Replay Buffer**, **Stop Replay Buffer**, **Toggle Replay Buffer**, **Save Replay Buffer** |
| Virtual camera | **Start Virtual Camera**, **Stop Virtual Camera**, **Toggle Virtual Camera** |
| Sources and audio | **Set Source Visibility**, **Set Source Filter**, **Mute Input**, **Set Input Volume**, **Set Input Audio Monitoring**, **Set Input Setting** |
| Other outputs | **Start Output**, **Stop Output**, **Toggle Output**, for outputs by name, including those added by OBS plugins |
| Read a value | **Get Input Mute State**, **Get Input Volume**, **Get Source Visibility**, **Get Filter State**, **Get Output State** write the value into a variable you pick under **Save to variable** |

**Set Scene**, **Set Preview Scene**, **Set Profile**, **Set Scene Collection**, the **Toggle** actions,
**Pause/Resume Recording**, **Mute Input**, **Set Source Visibility**, **Set Source Filter** and
**Set Input Audio Monitoring** can drive a button's states. **Start Output**, **Stop Output** and
**Toggle Output** need obs-websocket 5.7 or newer.

## Variables

Each OBS configuration gets these variables. Their names start with `obs_`, then the configuration name in
lowercase with `_` for spaces and other characters, then the part below. A configuration named
`Streaming PC` gives `obs_streaming_pc_is_streaming`. If that name is taken, Macro Deck adds a number, so
pick the variable from the list in the editor when in doubt.

| Variable | Name ends in | Holds |
| --- | --- | --- |
| Connected | `is_connected` | Whether Macro Deck is connected to OBS |
| Current Scene | `current_scene` | The live scene |
| Preview Scene | `preview_scene` | The Studio Mode preview scene |
| Streaming | `is_streaming` | Whether OBS is streaming |
| Streaming Timecode | `streaming_timecode` | How long the stream runs |
| Recording | `is_recording` | Whether OBS is recording |
| Recording Paused | `recording_paused` | Whether the recording is paused |
| Recording Timecode | `recording_timecode` | How long the recording runs |
| Replay Buffer Active | `replay_buffer_active` | Whether the replay buffer runs |
| Virtual Camera Active | `virtual_camera_active` | Whether the virtual camera runs |
| Studio Mode Active | `studio_mode_active` | Whether Studio Mode is on |
| Current Profile | `current_profile` | The active profile |
| Current Scene Collection | `current_scene_collection` | The active scene collection |
| FPS, Max FPS | `fps`, `max_fps` | Current and target frame rate |
| CPU Usage | `cpu_usage` | OBS's CPU usage |
| Streaming Bitrate (kbps), Recording Bitrate (kbps) | `streaming_bitrate`, `recording_bitrate` | Current bitrate |
| Dropped Frames, Dropped Frames % | `dropped_frames`, `dropped_frames_percent` | Frames the stream dropped |
| Skipped Frames (Encoding), Skipped Frames % (Encoding) | `skipped_frames`, `skipped_frames_percent` | Frames the encoder skipped |
| Last Recording File, Last Screenshot | `last_recording_file`, `last_screenshot` | The latest file paths, see [Managing OBS recordings](#managing-obs-recordings) |

The OBS variables also offer values for single inputs, scenes and filters, such as whether an input is muted,
its volume, whether a source is visible in a scene and whether a filter is enabled. See
[Changes show up quickly](#changes-show-up-quickly).

When you bind one of them, Macro Deck suggests a name built from the scene, source or filter name. Cyrillic
and Greek letters are spelled in Latin letters, so `Хекс` in the scene `Сцена` gives
`obs_stsena_kheks_visible`. A name in another script, or made of emoji, gets a short code instead, so every
source still gets its own name. You can change the suggestion before you bind.

## Changing what a source shows

The action **Set Input Setting** changes one setting of an OBS source. Choose the source under **Input**,
the setting under **Setting** and enter the new value. Other settings of the source stay as they are.

| Source type | Setting | Value |
| --- | --- | --- |
| Text (GDI+), Text (FreeType 2) | `text` | The text to show |
| Image | `file` | Path of the image file |
| Media Source | `local_file` | Path of the video or audio file |
| Browser | `url` | The address to load |

Enter paths as OBS sees them: when OBS runs on another computer, that is a file on that computer. The value
can contain variables, for example `Now playing: {{ vars.song }}` for a text source.

**Setting** suggests the names the chosen source reports. You can also type a name that is not listed, for
example `text` on a text source you have not typed anything into yet. To find the names of other settings,
add the source's setting variables from the OBS variables: they use the same names.

The value takes the type the setting already has in OBS:

- An on/off setting needs `true` or `false`.
- A numeric setting needs a number, such as `75` or `0.5`. OBS stores colors as numbers too, so a value
  like `#FF0000` does not work.
- A setting that holds a group, such as `font`, needs the whole group as JSON, for example
  `{"face": "Arial", "size": 72}`. OBS replaces the group, so leave nothing out.
- Every other setting gets the text as you entered it. An empty value clears a text.

The action fails with a message when the value does not fit the setting, when the source does not exist or
when OBS refuses the change.

## Audio monitoring

The action **Set Input Audio Monitoring** changes whether you hear an audio input through your monitoring
device, the same setting as **Audio Monitoring** in OBS's Advanced Audio Properties. Choose the input under
**Input** and what to do under **Mode**:

- **Turn on** sets the input to the **Monitoring type** you choose: **Monitor and output** (the default) or
  **Monitor only (mute output)**.
- **Turn off** sets it to Monitor Off.
- **Toggle** turns monitoring off when it is on in either type, and otherwise turns it on with the chosen
  type.

A button with this action shows whether the input is monitored. The action fails with a message when the input
has no audio or does not exist.

## Changes show up quickly

Macro Deck listens to what OBS reports instead of only asking again every second. Variables that follow
an input's mute state, volume, audio tracks, monitoring, sync offset and settings, whether an input is
active or showing, whether a scene item is visible and whether a filter is enabled refresh within a fraction
of a second after you change them in OBS. A button state mapped to one of these variables follows just as
quickly.

Buttons that follow the state of an OBS action instead (for example the state of a **Mute Input** or
filter toggle button) read the current value the next time the button refreshes, so they can lag by up to
a couple of seconds. Variables are the fastest way to see a change.

Macro Deck never listens to the per-frame OBS events (audio level meters and scene item transforms),
so a busy OBS does not slow Macro Deck down.

## Profiles and scene collections

**Set Profile** and **Set Scene Collection** switch OBS to the profile or scene collection you pick. The
list shows what OBS has right now, so create or rename them in OBS first.

A button with one of these actions lights up while its profile or scene collection is active, also when
you switch in OBS itself. The variables **Current Profile** and **Current Scene Collection** show the
active names.

Loading a scene collection can take OBS a few seconds. Until it is done, Macro Deck keeps showing the
state from before the switch, so a running stream or recording does not briefly read as stopped and
fires no **Streaming Stopped** or **Recording Stopped** trigger. The same applies while OBS starts up:
Macro Deck reports OBS as connected, and fires **Connected**, once OBS has finished loading.

The action fails with a message when:

- the scene collection was renamed or deleted in OBS. Pick it again from the list.
- OBS is still loading another scene collection. Press again when it is done.
- OBS takes longer than about 10 seconds to load the scene collection. OBS usually still finishes the
  switch, and the button lights up once it has.

## When an action fails

**Set Preview Scene** needs Studio Mode, because OBS only has a separate preview scene while Studio Mode
is on. With Studio Mode off, the action fails and says so. Turn Studio Mode on in OBS or with the
**Toggle Studio Mode** action.

When OBS refuses a request, for example because a scene, source or filter no longer exists under that
name, the action fails with the reason OBS gave. If OBS does not answer in time, the action says so.
**OBS is not connected** means only that the connection to OBS is down: check that OBS is running and
that its WebSocket server is enabled.

## Triggers

Add one of these as an event trigger on a button or flow. Leave **Input** empty to react to any input.

| Trigger | Fires when |
| --- | --- |
| Input Became Active | An input starts rendering in the program output, for example a webcam going live |
| Input Became Inactive | An input stops rendering in the program output |
| Input Started Showing | An input starts rendering in the program or the preview output |
| Input Stopped Showing | An input is no longer rendered in the program or the preview output |
| Custom Event | An OBS script or plugin sends a custom event, see below |

## Custom events

Any program that is connected to OBS can broadcast a custom event with the obs-websocket request
`BroadcastCustomEvent`. Macro Deck turns each one into a **Custom Event** trigger.

Send a JSON object. Put a name in `eventName` to filter on it. Leave **Event Name** on the trigger empty
to react to every custom event.

This Node.js script (version 22 or newer) sends one event:

```js
import { createHash } from 'node:crypto';

const sha = (text) => createHash('sha256').update(text).digest('base64');
const ws = new WebSocket('ws://127.0.0.1:4455');

ws.onmessage = ({ data }) => {
  const { op, d } = JSON.parse(data);
  if (op === 0) {
    const identify = { rpcVersion: 1, eventSubscriptions: 0 };
    if (d.authentication) {
      const secret = sha(process.env.OBS_PASSWORD + d.authentication.salt);
      identify.authentication = sha(secret + d.authentication.challenge);
    }
    ws.send(JSON.stringify({ op: 1, d: identify }));
  } else if (op === 2) {
    ws.send(JSON.stringify({
      op: 6,
      d: {
        requestType: 'BroadcastCustomEvent',
        requestId: '1',
        requestData: { eventData: { eventName: 'goal', team: 'red', score: 3 } },
      },
    }));
  } else if (op === 7) {
    ws.close();
  }
};
```

### What the flow receives

| Value | Contains |
| --- | --- |
| `event.eventName` | The `eventName` text, or empty when there is none |
| `event.data` | The whole object as compact JSON text |
| `event.field_<name>` | A top level text, number or true/false property, for example `event.field_team` |

Use the values in templates such as `{{ event.field_score }}`. To react only when a field has a certain
value, add a condition on that value to the trigger. The `field_` values do not appear in the editor's
value picker, so type them in.

### Limits

Custom events come from outside Macro Deck, so they are checked:

- An event larger than 16 KiB, nested deeper than 32 levels or not valid JSON is ignored.
- Names are cut at 256 characters and text values at 1024 characters.
- At most 16 fields are exposed, and only properties named with letters, digits and underscores.
  Nested objects and arrays are only available inside `event.data`.
- More than about 20 events per second are dropped. A short burst is allowed.
- Values are only ever used as plain text. They are never run as code or opened as a path.

## Managing OBS recordings

Besides starting and stopping a recording, the OBS Studio integration can manage one while it runs:

- **Split Recording File** starts a new file and keeps recording.
- **Create Recording Chapter** adds a chapter marker, optionally with a name. OBS supports chapters only for
  the **Hybrid MP4** format.
- **Set Recording Directory** changes the folder OBS saves new recordings to. Enter the path as OBS sees it:
  when OBS runs on another computer, that is a folder on that computer.

Split and chapter only work while OBS is recording. Otherwise the action fails and says that OBS is not
recording. If OBS refuses a request, for example a chapter in a format without chapter support or a folder it
cannot use, the action fails and shows OBS's reason.

Use the events **Recording File Changed** (when a recording starts, moves to a new file or stops) and
**Screenshot Saved** as triggers, for example to move a finished file or to send yourself a notification. Both
carry the file's path. The variables **Last Recording File** and **Last Screenshot** hold the latest of these
paths. They keep their value across splits and when OBS disconnects, and start empty again when Macro Deck
restarts or you edit the OBS configuration.

## Troubleshooting

- **Timed out while connecting**: OBS is not running, its WebSocket server is not enabled, or the host or
  port is wrong. Check them under **Tools** > **WebSocket Server Settings** in OBS.
- **Could not connect to OBS at** your host and port, followed by a reason: Macro Deck reached no OBS there
  or OBS refused the connection. A wrong password is one cause. Copy the password from OBS again, or leave
  **Password** empty if authentication is turned off in OBS.
- OBS runs on another computer and the setup times out: that computer has to accept connections on the
  OBS port, `4455` by default. Allow it in that computer's firewall.
- **OBS is not connected** on an action: the setup worked before, but OBS is closed now. Start OBS and
  Macro Deck reconnects on its own.
