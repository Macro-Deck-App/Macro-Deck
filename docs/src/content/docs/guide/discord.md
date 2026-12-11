---
title: Discord
description: Control the Discord desktop app from your deck to mute, deafen, change volumes, join voice channels and react to what happens in voice.
---

The **Discord** integration controls the Discord desktop app on this computer. Mute and deafen yourself, set
your microphone and output volume, join or leave a voice channel, set a custom activity on your profile, and
start actions when you get muted or join a channel. Your buttons show your real mute state, even when you
change it in Discord itself.

To post messages into a channel, use [Discord Webhooks](/guide/discord-webhooks/) instead. It needs neither
the Discord app nor a Discord account.

## What you need

- The official Discord desktop app, running and signed in on the same computer as Macro Deck. Third-party
  clients such as Vesktop, Equibop or Legcord cannot be controlled.
- A Discord application of your own, created with the same Discord account. Discord only grants the
  permissions Macro Deck needs to applications you are on the team of. Creating one is free and takes a
  minute.

## Set it up

1. Start the Discord desktop app.
2. In Macro Deck, open **Integrations**, choose **Discord** and start its setup.
3. Choose **Open the Discord Developer Portal** and create a new application. Any name works.
4. In the application, open **OAuth2** and add the **Redirect URI** the setup shows. Copy it with the button
   next to it.
5. Copy the **Client ID** from **General Information** and the **Client Secret** from **OAuth2**, and paste
   them into the setup. Continue.
6. On **Authorize in Discord**, continue and accept the prompt that Discord shows.

The Client Secret is stored encrypted and only ever sent to Discord.

## Examples

### A mute button that always shows the truth

1. Add an Action Button with the action **Microphone Mute**.
2. Leave **Action** on **Toggle**.
3. Let the action drive the button's [states](/guide/actions/#button-states) when the editor offers it, and
   style the two states, for example red while muted.

**Deafen**, **Standard Noise Suppression**, **Echo Cancellation** and **Automatic Gain Control** work the same
way. You can also use **State mapping** on the variable **Self Muted** instead.

### Switch between push to talk and voice activity

1. Add an Action Button with the action **Set Voice Mode**.
2. Set **Mode** to **Toggle**.
3. Optional: show the current mode in the label with `{{ vars.discord_voice_mode }}`. It reads
   `PUSH_TO_TALK` or `VOICE_ACTIVITY`.

### Control your Discord volume with a slider

1. Add a Slider.
2. Pick the variable **Output Volume** (`discord_output_volume`) for what you hear, or **Microphone Volume**
   (`discord_input_volume`) for your mic.

The slider follows changes you make in Discord. Output goes from 0 to 200 %, the microphone from 0 to 100 %.
For buttons that step the volume, use **Set Output Volume** or **Set Microphone Volume** with **Mode** set to
**Increase by** or **Decrease by**.

### Jump into your team's voice channel

1. Add an Action Button with the action **Join Voice Channel**.
2. Pick the **Server** and the **Voice channel**.
3. Turn on **Move me if I am already connected**. Without it, Discord refuses to switch while you are in
   another channel.

**Leave Voice Channel** on a second button disconnects you again.

### Switch profiles when you join voice

1. Create an [automation](/guide/automations/) with the event **Voice Channel Joined** from Discord.
2. Optional: pick a **Channel** so it only runs for that one.
3. Add the action **Change Profile to** and pick the profile with your voice controls.

A second automation on **Voice Channel Left** can switch back.

## Actions

| Action | What it does |
| --- | --- |
| Microphone Mute | Mutes, unmutes or toggles your microphone. The button can follow the state. |
| Deafen | Deafens, undeafens or toggles. The button can follow the state. |
| Standard Noise Suppression | Turns Discord's standard noise suppression on or off. It cannot control Krisp. |
| Echo Cancellation | Turns echo cancellation on or off. |
| Automatic Gain Control | Turns automatic gain control on or off. |
| Set Voice Mode | Switches to **Push to talk**, **Voice activity**, or toggles between them. |
| Set Microphone Volume, Set Output Volume | Sets a volume, or raises or lowers it by a step. |
| Join Voice Channel | Connects you to a voice channel. |
| Leave Voice Channel | Disconnects you from the current voice channel. |
| Open Text Channel | Opens a text channel in the Discord app. |
| Set Rich Presence | Shows a custom activity on your profile, with **Activity type**, **Details**, **State**, images and **Show elapsed time**. |
| Clear Rich Presence | Removes the activity Macro Deck set. |
| Execute Webhook | Sends a message through a webhook. For saved webhooks and a preview, use [Discord Webhooks](/guide/discord-webhooks/). |

Discord may ignore its advanced voice settings while Krisp noise cancellation is on.

## Variables

| Variable | Shows |
| --- | --- |
| `discord_is_connected` | Whether Macro Deck is connected to Discord. |
| `discord_user_name` | Your Discord username. |
| `discord_is_self_muted`, `discord_is_self_deafened` | Whether you muted or deafened yourself. |
| `discord_is_server_muted`, `discord_is_server_deafened` | Whether a moderator muted or deafened you. |
| `discord_is_muted` | Whether your microphone is silenced for any reason: muted or deafened, by you or a moderator. |
| `discord_is_deafened` | Whether you are deafened, by you or a moderator. |
| `discord_is_speaking` | Whether you are speaking right now. |
| `discord_is_in_voice_channel`, `discord_voice_channel`, `discord_voice_server` | Whether you are in a voice channel, and its name and server. |
| `discord_voice_connection_state`, `discord_voice_ping` | The state of the voice connection, for example `VOICE_CONNECTED`, and its ping. |
| `discord_input_volume`, `discord_output_volume` | Your microphone and output volume in percent. A slider can change them. |
| `discord_voice_mode` | `PUSH_TO_TALK` or `VOICE_ACTIVITY`. |
| `discord_noise_suppression`, `discord_echo_cancellation`, `discord_automatic_gain_control` | Whether each voice setting is on. |

While Discord is not connected, every variable except `discord_is_connected` reads as unavailable.

## Events

| Event | When it fires |
| --- | --- |
| Connected, Disconnected | Macro Deck connected to Discord, or Discord was closed or the connection dropped. |
| Microphone Muted, Microphone Unmuted | You muted or unmuted your own microphone. |
| Deafened, Undeafened | You deafened or undeafened yourself. |
| Server Muted, Server Unmuted, Server Deafened, Server Undeafened | A moderator muted, unmuted, deafened or undeafened you. |
| Microphone Silenced | Your microphone stopped transmitting, for any reason. Use this one to catch deafening and moderator mutes too. |
| Microphone Live | Your microphone can transmit again: no mute and no deafen is in effect. |
| Voice Channel Joined, Voice Channel Left | You joined or left a voice channel. **Voice Channel Joined** can be limited to one **Channel**. |
| Voice Connection State Changed | Discord's voice connection changed state, for example to `NO_ROUTE` or `VOICE_CONNECTED`. |
| Someone Started Speaking, Someone Stopped Speaking | Someone in your voice channel started or stopped speaking. `{{ event.isSelf }}` tells whether it was you. |
| Notification Received | Discord raised a desktop notification. Hands over `{{ event.title }}` and `{{ event.body }}`. |

## Troubleshooting

- **Discord cannot be connected, or only a Rich Presence service was found:** see
  [Discord cannot be connected](/guide/troubleshooting/#discord-cannot-be-connected).
- **Discord authorization expired:** Discord no longer accepts the stored authorization, for example because
  you changed the application's secret. Run the setup again.
- **Discord ignored a voice setting:** another app connected to Discord may hold the voice settings. Close
  other apps that control Discord, change the setting once in Discord's **Voice & Video** settings, and run
  the action again.
