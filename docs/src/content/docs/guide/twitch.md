---
title: Twitch
description: Connect your Twitch channel to change your title, clip, run polls and ads, moderate chat and react to follows, subs, raids and channel point rewards.
---

The **Twitch** integration runs your channel from the deck. Change the title and category, create clips and
stream markers, start polls, predictions, raids and ad breaks, switch chat modes and moderate. Your live
status, viewers, followers and more are variables, and follows, subs, cheers, raids and channel point
redemptions can start actions on their own. The **Twitch Chat** and **Twitch Stream Stats** widgets show your
chat and your numbers right on the deck.

## Set it up

1. In Macro Deck, open **Integrations**, choose **Twitch** and start its setup.
2. Choose **Open Twitch and approve**. The code is already filled in.
3. Sign in to Twitch with your channel's account and approve the access.
4. Come back to Macro Deck and press **Continue**.

The connection is named after your account, for example **Twitch (mychannel)**. If Twitch asks for a code,
enter the **Device code** the setup shows. When the code runs out before you approve, the setup shows a new one.

To connect another account, such as a second channel, run the setup again. Every Twitch action has an
**Account** field. Left empty, it acts as the first account. An event trigger can be limited to one
**Account** too.

Macro Deck uses its own Twitch application. Only if you want to use one you registered yourself, enter its
Client ID under **Own Client ID (advanced)**. Its Client Type has to be Public.

## Examples

### Clip the last 30 seconds

1. Add an Action Button with the action **Create Clip**.
2. Optional: turn on **Account for stream delay** if your stream has a delay.
3. Optional: under **Write edit URL to variable**, enter a variable name to get the link where you title and
   trim the clip.

Clips only work while you are live.

### Thank every new follower in chat

1. Create an [automation](/guide/automations/) with the event **New Follower** from Twitch.
2. Add the action **Send Chat Message**.
3. Under **Message**, enter `Welcome, {{ event.userName }}`.

### Shout out whoever raids you

1. Create an automation with the event **Raid Received**.
2. Add the action **Send Shoutout**.
3. Under **Channel**, enter `{{ event.fromUserLogin }}`.

Twitch allows one shoutout every two minutes.

### Run something when a viewer redeems a reward

1. Create an automation with the event **Channel Point Reward Redeemed**.
2. Under **Reward**, pick the reward, for example *Hydrate*.
3. Add the actions to run, for example an OBS scene change or a sound. `{{ event.userName }}` and
   `{{ event.userInput }}` hold who redeemed it and what they typed.

### An emote-only button that shows the current mode

1. Add an Action Button with the action **Set Chat Mode**.
2. Set **Mode** to **Emote only** and turn on **Toggle**.
3. Let the action drive the button's [states](/guide/actions/#button-states) when the editor offers it.

The button shows whether emote-only is on, even when you switch it on the Twitch dashboard.

### Show your viewer count on a button

Put `{{ vars.twitch_mychannel_viewer_count }}` in a button's label, with your own login in place of
`mychannel`. The [Twitch Stream Stats widget](/guide/widgets/#the-stream-stats-widgets) shows this and more in
one tile.

## Actions

| Action | What it does |
| --- | --- |
| Set Title and Category | Changes the **Title**, **Category** or **Tags**. Fields left empty are not touched. |
| Send Chat Message | Sends a message as your account, optionally as a reply. |
| Send Announcement | Posts a highlighted announcement in your chat, in a **Color** you pick. |
| Send Shoutout | Gives another channel a shoutout. |
| Clear Chat | Removes every message from your chat. |
| Delete Chat Message | Removes one message. |
| Set Chat Mode | Turns emote only, followers only, slow mode, subscribers only or unique chat on, off or toggles it. **Duration** is minutes for followers only and seconds for slow mode. |
| Ban or Time Out User | Bans a viewer, or times them out for **Timeout (seconds)**. Leave it at 0 for a permanent ban. |
| Unban User | Lifts a ban or a timeout. |
| Run Commercial | Starts an ad break of 30 seconds to 3 minutes. Needs an affiliate or partner channel that is live. |
| Snooze Next Ad | Pushes the next scheduled ad break back by five minutes. |
| Start Raid, Cancel Raid | Sends your viewers to another channel, or stops a raid that has not gone through yet. |
| Create Clip | Clips the last 30 seconds of your broadcast. |
| Create Stream Marker | Marks the current spot in your broadcast for later editing. Only works while live. |
| Create Poll, End Poll | Starts a poll with two to five **Choices**, one per line, or ends the running one. |
| Create Prediction, End Prediction | Starts a prediction with two to ten **Outcomes**, or resolves, locks or cancels the running one. |
| Resolve Reward Redemption | Marks a redemption as completed or refunds it. Twitch only allows this for rewards created by Macro Deck, not for rewards made in the Twitch dashboard. |

To moderate chat by hand, press the Twitch Chat widget. See
[Moderating from the chat widgets](/guide/widgets/#moderating-from-the-chat-widgets).

## Variables

Every connected account gets its own set, named `twitch_<account>_...` after its login, for example
`twitch_mychannel_is_live`.

| Variable | Shows |
| --- | --- |
| `..._is_connected` | Whether the account is connected. |
| `..._is_live` | Whether you are live. |
| `..._stream_title`, `..._stream_category` | Your stream's title and category. |
| `..._viewer_count`, `..._chatter_count` | Viewers and chatters right now. |
| `..._uptime_seconds` | How long you have been live, in seconds. |
| `..._stream_thumbnail_url` | The address of your stream's thumbnail. |
| `..._follower_count`, `..._subscriber_count`, `..._subscriber_points` | Your followers, subscribers and subscriber points. |
| `..._display_name`, `..._login` | Your display name and login. |
| `..._emote_only`, `..._followers_only`, `..._slow_mode`, `..._subscriber_only`, `..._unique_chat` | Whether each chat mode is on. |
| `..._followers_only_duration`, `..._slow_mode_wait_time` | The followers-only duration in minutes and the slow mode wait time in seconds. |
| `..._last_follower`, `..._last_subscriber`, `..._last_cheerer`, `..._last_raider` | Who followed, subscribed, cheered or raided last. |

## Events

| Category | Events |
| --- | --- |
| Stream | Stream Online, Stream Offline, Channel Info Updated, Ad Break Started |
| Community | New Follower, Raid Received, Raid Sent, Shoutout Sent, Shoutout Received, VIP Added, VIP Removed |
| Subscriptions | New Subscription, Resubscription, Gifted Subscriptions, Subscription Ended |
| Bits | Cheer |
| Channel Points | Channel Point Reward Redeemed, Redemption Resolved, Automatic Reward Redeemed |
| Polls and Predictions | Poll Started, Poll Ended, Prediction Started, Prediction Locked, Prediction Ended |
| Hype Train | Hype Train Started, Hype Train Progress, Hype Train Ended |
| Goals | Goal Started, Goal Progress, Goal Ended |
| Chat | Chat Notification, Chat Cleared, Chat Message Deleted, Chat Mode Changed |
| Moderation | User Banned or Timed Out, User Unbanned |
| Connection | Connected, Disconnected |
| Advanced | Twitch Event (Advanced): every Twitch event, filtered by **Event type**, with the raw data |

The actions an event runs can use its values, such as `{{ event.userName }}` for the viewer, `{{ event.bits }}`
for a cheer or `{{ event.viewers }}` for a raid.

## Troubleshooting

- **Twitch sign-in expired:** Macro Deck can no longer use the account, after 30 days without use or when the
  access was revoked on Twitch. Choose **Reconnect** under **Integrations** and connect the account again.
- **Some Twitch events are unavailable** or **Chatter count unavailable:** the account did not grant every
  permission Macro Deck asked for. Connect the account again to grant them.
- **Twitch account connected twice:** an older connection for the same account is not used. Remove it from
  the list of configurations.
- **An action fails while you are offline:** clips, stream markers and ad breaks only work while you are live.
