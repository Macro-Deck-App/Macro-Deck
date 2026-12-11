---
title: Streamer.bot
description: Run Streamer.bot actions from a button, send chat messages, read global variables and react to anything Streamer.bot reports.
---

The **Streamer.bot** integration runs your Streamer.bot actions and code triggers from Macro Deck, sends
chat messages and reads Streamer.bot's global variables. It also turns everything Streamer.bot reports,
such as follows, raids or channel point redeems, into triggers for your buttons.

## What you need

- Streamer.bot running, on this computer or another one in your network.
- Its WebSocket server started.
- The WebSocket password, if you turned on authentication in Streamer.bot. Sending chat messages needs it.

## Set it up

1. In Streamer.bot, open **Servers/Clients**, then **WebSocket Server**.
2. Start the server and note its address, port and endpoint.
3. In Macro Deck, open **Integrations**, choose **Streamer.bot** and start its setup.
4. Enter the **Address**, **Port** and **Endpoint** from Streamer.bot. The fields start with
   `127.0.0.1`, `8080` and `/`, which fit a Streamer.bot on the same computer with its default settings.
5. If authentication is on in Streamer.bot, enter its **Password**. Otherwise leave it empty.
6. Continue. Macro Deck tests the connection and finishes the setup.

Keep Streamer.bot running while you use it. When you close it, Macro Deck keeps trying to reconnect and
picks it up again on its own after you start it.

## Examples

### Run a Streamer.bot action from a button

1. Add an Action Button and give it the action **Run Action**.
2. Pick your Streamer.bot action under **Action**. The list shows each action with its group, and
   disabled actions are marked **(disabled)**.
3. Optional: under **Arguments**, add values the action needs, for example `scene` with `BRB`. In
   Streamer.bot you read it as `%scene%`.

### Post a message in chat

1. Make sure authentication is on in Streamer.bot and its password is saved in Macro Deck.
2. Add the action **Send Chat Message**.
3. Choose the **Platform**: Twitch, YouTube, Trovo or Kick.
4. Write the **Message**, for example `Be right back, grab a drink`. Variables work here.
5. Turn on **Send as bot account** to post through your bot account instead of your broadcaster account.

### Show a Streamer.bot counter on a button

1. Add the action **Get Global Variable**.
2. Under **Streamer.bot variable**, type the name of the global variable, for example `deaths`.
3. Leave **Persisted** on for a variable Streamer.bot saves. Turn it off for one that only lives for the
   session.
4. Under **Save to variable**, pick or type a Macro Deck variable, for example `sb_deaths`.
5. Show it on the button with `{{ vars.sb_deaths }}`. The action reads the value each time it runs.

### React to a raid

1. Add an **Event** trigger to a button or flow and choose **Streamer.bot Event**.
2. Pick the **Source**, for example `Twitch`, then the **Event**, for example `Raid`. Leave either empty
   to react to any.
3. Add the actions to run, for example a **Run Action** that plays your raid alert.
4. Use `{{ event.user }}` in a label or message for the user who caused the event.

## Actions

| Action | What it does |
| --- | --- |
| Run Action | Runs a Streamer.bot action, with optional **Arguments** |
| Execute Code Trigger | Fires one of your Streamer.bot custom code triggers, with optional **Arguments** |
| Send Chat Message | Sends a message on Twitch, YouTube, Trovo or Kick, up to 500 characters |
| Get Global Variable | Reads a Streamer.bot global variable into a Macro Deck variable |

## Variables

| Variable | Shows |
| --- | --- |
| `streamerbot_is_connected` | Whether Macro Deck reaches Streamer.bot right now |
| `streamerbot_version` | Streamer.bot's version |
| `streamerbot_instance_name` | The name of the Streamer.bot instance |
| `streamerbot_broadcaster_name` | The broadcaster account Streamer.bot is connected to |
| `streamerbot_broadcaster_platform` | The platform of that account |

## Events

| Event | Fires when |
| --- | --- |
| Streamer.bot Event | Streamer.bot reports something, such as a chat message, follow, sub, raid, channel point redeem or timer. Narrow it with **Source** and **Event** |
| Connected | Macro Deck connected to Streamer.bot |
| Disconnected | The connection to Streamer.bot was lost |

**Streamer.bot Event** hands these values to the flow:

| Value | Contains |
| --- | --- |
| `event.source` | Where the event came from, for example `Twitch` |
| `event.type` | The event, for example `Raid` |
| `event.user` | The user who caused it, when the event has one |
| `event.message` | The message text, when the event has one |
| `event.data` | Everything Streamer.bot sent, as JSON text |

## Troubleshooting

- **Could not connect to Streamer.bot**: check that the WebSocket server is started in Streamer.bot and
  that address, port and endpoint match.
- **Streamer.bot rejected the password**: **Integrations** shows this as an issue. Choose **Open setup**
  and enter the current password from Streamer.bot's WebSocket server settings.
- **Send Chat Message does nothing**: sending messages needs authentication. Turn it on in Streamer.bot,
  then run the setup again with the password.
- The lists of actions, code triggers and events come from Streamer.bot, so they are empty while it is not
  connected. You can still type a name.
