---
title: Home Assistant
description: Connect Home Assistant to switch lights, run scenes and scripts, show sensor values and react to anything that happens in your home.
---

The **Home Assistant** integration puts your smart home on your deck. Switch lights and plugs, run scenes and
scripts, show a temperature on a button, dim a light with a slider, and start actions when a door opens or a
sensor reports a new reading.

## What you need

- Home Assistant running on your network, and its address, for example `http://homeassistant.local:8123`.
- A Home Assistant user that can create a long-lived access token. To use the **Home Assistant Event**
  trigger for automations, scripts and button presses, that user has to be an administrator (see
  [Troubleshooting](#troubleshooting)).

## Set it up

1. In Home Assistant, open your profile, go to the **Security** tab and scroll to **Long-lived access tokens**.
2. Create a token, name it *Macro Deck* and copy it. Home Assistant shows it only once.
3. In Macro Deck, open **Integrations**, choose **Home Assistant** and start its setup.
4. Under **Address**, enter the address you use to open Home Assistant, including the port.
5. Paste the token under **Long-lived access token** and continue. Macro Deck tests the connection right away.
6. If Home Assistant has battery sensors, the step **Choose battery sensors** lists them. Check the ones you
   want to see as [batteries](/guide/widgets/#battery), up to 64, or leave all unchecked. Continue.

The connection is named after your home, for example **Home Assistant (Home)**. The token is stored
encrypted and never leaves this computer. To change the address, the token or the battery sensors later, run
the setup again.

## Examples

### Toggle the office light from one button

1. Add an Action Button and give it the action **Toggle** from Home Assistant.
2. Under **Entities**, pick the light, for example `light.office`. You can pick several.
3. Let the action drive the button's [states](/guide/actions/#button-states) when the editor offers it.

The button now shows whether the light is on, even when someone switches it in Home Assistant. With several
entities, it shows on only while all of them are on.

### Dim a light with a slider

1. Add a Slider.
2. In its **Variable** field, open **Unbound variables** under Home Assistant, then the light.
3. Pick `brightness_pct`.

Dragging the slider sets the brightness when you let go. Dragging it to zero turns the light off. Other
entities work the same way:

| Entity | Value to pick |
| --- | --- |
| Light | `brightness_pct`, or `color_temp_kelvin` |
| Fan | `percentage` |
| Cover, valve | `current_position`, and `current_tilt_position` for a cover |
| Media player | `volume_level` |
| Thermostat, water heater | `temperature` |
| Thermostat, humidifier | `humidity` |
| Number, number helper | `state` |

### Show the living room temperature

1. Open the **Variables** page and expand **Unbound variables** under Home Assistant.
2. Search for the sensor, for example `sensor.living_room_temperature`, and open it.
3. Choose **Bind** on its `state`. It becomes a normal variable.
4. Put that variable in a button's label, for example `{{ vars.<variable name> }} °C`.

See [Variables](/guide/variables/) for more on unbound variables and templates.

### Start movie night with one press

1. Add an Action Button with the action **Activate Scene**.
2. Under **Scene**, pick your scene, for example `scene.movie_night`.
3. Optional: set **Transition (s)** so the lights fade instead of jumping.

**Run Script** works the same way for a Home Assistant script, and passes **Variables** to it as JSON.

### Get a notification when the front door opens

1. Create an [automation](/guide/automations/) and add the event **Entity State Changed** from Home Assistant.
2. Under **Entity**, pick the door sensor, for example `binary_sensor.front_door`.
3. Under **New state**, enter `on`.
4. Add the action **Show Macro Deck notification** with a message such as
   `{{ event.friendlyName }} opened`.

## Actions

| Action | What it does |
| --- | --- |
| Turn On, Turn Off, Toggle | Switches one or more entities. The button can follow their on/off state. |
| Set Light | Switches a light and sets **Brightness (%)**, **Color**, **Color temperature (K)** and **Transition (s)**. Empty fields keep their current value. |
| Control Cover | Opens, closes, stops or sets the position or tilt of a cover. 0 is fully closed, 100 fully open. |
| Control Media Player | Play, pause, stop, next and previous track, volume up, down or to a value, mute and unmute. |
| Set Thermostat | Sets the **Target temperature**, **Mode**, **Fan mode** or **Preset** of a thermostat. |
| Activate Scene | Activates a scene. |
| Run Script | Runs a script, optionally with **Variables** as a JSON object. |
| Control Automation | Triggers, enables, disables or toggles a Home Assistant automation. **Ignore conditions** runs its actions even when its own conditions do not hold. The button can follow whether it is enabled. |
| Create Calendar Event | Adds an event to a calendar that accepts new events, such as a local calendar. It starts when the action runs, or after **Starts in**, and lasts **Length** (1 hour unless set). **All-day** makes it an all-day event on the day it starts, as many days long as **Length** covers. |
| Get Entity State | Reads an entity's state, or one of its attributes, into a Macro Deck variable under **Save to variable**. |
| Call Service | Calls any Home Assistant service. Pick a **Domain** and a **Service**, the targets under **Entities**, **Devices** or **Areas**, and the service fields as JSON under **Data**. |

Your Home Assistant calendars also work with the Calendar widget, the calendar triggers and **Join Meeting**,
see [Calendars](/guide/calendars/#use-home-assistant-calendars).

## Variables

| Variable | Shows |
| --- | --- |
| `homeassistant_is_connected` | Whether Macro Deck is connected to Home Assistant. |
| `homeassistant_version` | The Home Assistant version. |
| `homeassistant_location_name` | The name of your home in Home Assistant. |
| `homeassistant_entity_count` | How many entities Home Assistant has. |

Every entity and each of its attributes is also available under **Unbound variables**. Bind the ones you need.
When a device becomes unavailable, its bound values keep the last value Home Assistant reported, and the
`state` of a switch, light, thermostat or other device that reports a mode shows `unavailable`.

## Events

| Event | When it fires |
| --- | --- |
| Entity State Changed | An entity changed state, for example a light was switched on or a sensor reported a new reading. Filter by **Entity**, **Domain**, **New state** and **Previous state**, or leave them empty to react to every change. |
| Home Assistant Event | Anything on the Home Assistant event bus: automations, scripts, ZHA and deCONZ button presses, custom events. Filter by **Event type**, for example `zha_event`. |
| Connected | Macro Deck connected to Home Assistant. |
| Disconnected | The connection to Home Assistant was lost. |

The actions an event runs can use its values, such as `{{ event.entityId }}`, `{{ event.toState }}`,
`{{ event.fromState }}`, `{{ event.friendlyName }}` or `{{ event.area }}`. A **Home Assistant Event** hands
over `{{ event.eventType }}`, `{{ event.entityId }}` and the raw `{{ event.data }}` as JSON.

## Troubleshooting

- **A Home Assistant Event trigger never fires:** the token belongs to a user who is not an administrator.
  See [this troubleshooting entry](/guide/troubleshooting/#a-home-assistant-event-trigger-never-fires).
- **Home Assistant rejected the access token:** the token is no longer valid. Create a new one in your Home
  Assistant profile and run the setup again.
- **The Home Assistant certificate is not trusted:** trust the certificate in your operating system's
  certificate store, or connect over `http://` on your local network.
- **Home Assistant is unreachable:** check the address and that Home Assistant is running. Macro Deck keeps
  trying in the background. The default port is 8123.
