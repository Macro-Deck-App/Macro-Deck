---
title: Voicemeeter
description: Mute strips and buses, set and fade levels, change routing and press macro buttons in Voicemeeter from Macro Deck on Windows.
---

The **Voicemeeter** integration mutes and mixes your Voicemeeter strips and buses, changes which buses a
strip is sent to and presses Voicemeeter's macro buttons. Buttons show the mute and routing state, and a
Slider can work as a fader. It works with Voicemeeter, Voicemeeter Banana and Voicemeeter Potato.

## What you need

- Windows. Voicemeeter is a Windows application, so the integration is only available there.
- Voicemeeter installed on the computer that runs Macro Deck, from [vb-audio.com](https://vb-audio.com).

## Set it up

1. Install Voicemeeter, if you have not yet. If you install it while Macro Deck runs, restart Macro Deck.
2. In Macro Deck, open **Integrations**, choose **Voicemeeter** and turn it on.
3. Start Voicemeeter. Macro Deck connects within a few seconds.

There is nothing else to set up. Macro Deck talks to Voicemeeter on the same computer. When you close
Voicemeeter, Macro Deck notices and connects again as soon as you start it.

## Examples

### Mute the mic strip and show it on the button

1. Add an Action Button and give it the action **Mute Strip**.
2. Pick your mic under **Strip**. Strips show the label you gave them in Voicemeeter, or **Strip 0**,
   **Strip 1** and so on.
3. Leave **Mode** on **Toggle**.
4. Let the action drive the button's states, see [Button states](/guide/actions/#button-states), and style
   **Muted** and **Unmuted**. The button follows the strip, also when you mute it in Voicemeeter.

### Use a Slider as a fader

1. Add a Slider and pick the variable of the strip or bus, for example `voicemeeter_strip0_gain` or
   `voicemeeter_bus0_gain`.
2. The slider takes Voicemeeter's fader range, -60 to +12 dB, and moves the fader in Voicemeeter as you
   drag it.

### Fade the music out

1. Add the action **Set Bus Gain** or **Set Strip Gain** and pick the bus or strip.
2. Set **Mode** to **Set to** and **Gain (dB)** to `-60`.
3. Set **Fade over** to a few seconds. Voicemeeter ramps the level down instead of jumping.
4. Add a second button with **Gain (dB)** at `0` to fade it back in.

### Send a strip to one bus only

1. Add the action **Route Strip to Bus** and pick the **Strip**.
2. Pick the **Output bus**, for example `A1`.
3. Set **Mode** to **Only this bus**. The strip goes to that bus and is taken off all others.

The button can follow the routing too: it shows **On** while the strip is sent to that bus and **Off**
otherwise.

### Change several things at once

1. Add the action **Run Script**.
2. Write one assignment per line, for example:

   ```text
   Strip[0].Mute = 1
   Bus[0].Gain = -10
   ```

Variables work in the script too. Parameter names follow Voicemeeter's own remote API, see its
documentation.

## Actions

| Action | What it does |
| --- | --- |
| Set Strip Gain, Set Bus Gain | Sets, raises or lowers the level, optionally fading over up to a minute |
| Mute Strip, Mute Bus | Mutes, unmutes or toggles a strip or bus |
| Route Strip to Bus | Turns a strip's send to an output bus on or off, or sends it to **Only this bus** |
| Set Strip Switch | Turns a strip's **Mono** or **Solo** switch on, off, or toggles it |
| Set Bus Switch | Turns a bus's **Mono**, **EQ (Banana and Potato)** or **Sel (Potato)** switch on, off, or toggles it |
| Set Macro Button | Presses or switches one of Voicemeeter's macro buttons, counted from 0. **Change the light only** changes how the button looks in Voicemeeter without running what it does |
| Run Command | Shows or hides the window, locks or unlocks the interface, restarts the audio engine, ejects the recorder cassette, resets all settings or shuts Voicemeeter down |
| Control Recorder | Drives the tape recorder of Banana and Potato: play, stop, pause, record, restart from the beginning, fast forward and rewind |
| Load Settings | Loads a settings file you saved from Voicemeeter's **Menu** > **Save settings** |
| Run Voicemeeter | Starts Voicemeeter if it is not running. Choose the **Edition** or leave it on **Installed edition** |
| Set Parameter | Writes a single Voicemeeter parameter, for example `Strip[0].Comp` |
| Run Script | Applies several Voicemeeter parameters at once |
| Get Parameter | Saves a Voicemeeter parameter into a variable, **Read as** a number, on/off or text |

A button can follow the state of **Mute Strip** and **Mute Bus** (**Muted** or **Unmuted**), and of
**Route Strip to Bus**, **Set Strip Switch**, **Set Bus Switch** and **Set Macro Button** (**On** or
**Off**). While Voicemeeter is not running, these buttons show **Unavailable**.

## Variables

| Variable | Shows |
| --- | --- |
| `voicemeeter_connected` | Whether Voicemeeter is running and reachable |
| `voicemeeter_edition` | `Voicemeeter`, `Voicemeeter Banana` or `Voicemeeter Potato` |
| `voicemeeter_version` | Voicemeeter's version |
| `voicemeeter_strip0_name`, `voicemeeter_bus0_name` | The strip's or bus's name |
| `voicemeeter_strip0_gain`, `voicemeeter_bus0_gain` | Its level in dB. You can change it, for example with a slider |
| `voicemeeter_strip0_muted`, `voicemeeter_bus0_muted` | Whether it is muted |
| `voicemeeter_strip0_a1`, `voicemeeter_strip0_b1` | Whether the strip is sent to that bus |

Strips and buses are counted from 0, so `strip0` is the first strip and `bus0` is bus A1. Macro Deck
offers variables for the largest edition, Potato. The ones your edition does not have stay unavailable.
While Voicemeeter is closed, every variable except `voicemeeter_connected` reads as unavailable.

## Events

| Event | Fires when |
| --- | --- |
| Connected | Voicemeeter started and is now reachable |
| Disconnected | Voicemeeter was closed |
| Strip Mute Changed, Bus Mute Changed | A strip or bus was muted or unmuted |
| Strip Gain Changed, Bus Gain Changed | A strip's or bus's level changed. A fader drag or a fade fires a handful of these, not one per step |
| Strip Routing Changed | A strip's send to an output bus was switched on or off |
| Macro Button Changed | A macro button was switched on or off, from Voicemeeter, a MIDI controller or another app |

Set **Strip**, **Bus**, **Output bus** or **Button** on the trigger to react to one of them only. The gain
events hand over the new level as `event.gain` and the old one as `event.previousGain`.

## Troubleshooting

- **Voicemeeter is not available** in **Integrations**: Voicemeeter is not installed, or Macro Deck could
  not load its remote library. Install or update Voicemeeter from vb-audio.com and restart Macro Deck.
- An action does nothing or fails and `voicemeeter_connected` is `false`: Voicemeeter is closed. Start it, or put
  **Run Voicemeeter** on a button.
