---
title: Spotify
description: Connect your Spotify account to show what is playing, control playback, like songs and manage playlists from Macro Deck.
---

The Spotify integration shows what you are playing on Spotify and controls it from your deck. You can play,
pause, skip, change the volume, move playback to another device, like the song that is playing and add it to
a playlist.

## What you need

- A Spotify account. To control playback you need **Spotify Premium**. Spotify only lets Premium accounts
  control playback through its Web API.
- A free Spotify developer app of your own. You create it once in the Spotify Developer Dashboard, the setup
  walks you through it.

## Set it up

1. Open **Integrations** and choose **Spotify**.
2. Choose **Set up**. The **Connect Spotify** window opens.
3. Choose **Open Spotify Developer Dashboard** and create a new app there. Any name and description work.
4. In the app's settings, add the **Redirect URI** that the setup shows. Copy it exactly as it is.
5. Copy the app's **Client ID** and **Client Secret** and paste them into the fields of the same name.
6. Choose **Continue**. Your browser opens the Spotify login.
7. Log in to Spotify and allow access. The setup shows **Waiting for Spotify** meanwhile.
8. Come back to Macro Deck and choose **Continue**.

Macro Deck stores the Client Secret encrypted. It connects one Spotify account at a time. To switch to a
different account, choose **Reconfigure** and go through the setup again.

Playback updates normally show up within 3 seconds while music plays, 5 seconds while it is paused and 10
seconds while Spotify is idle.

## Examples

### Play and pause with one button

1. Add an **Action Button** to your deck.
2. Add a **Short Press** action and pick **Toggle Play/Pause** from Spotify.
3. Let the action drive the button's states when the editor offers it. The button then shows **Playing**,
   **Paused** or **Stopped**, and you can give each state its own icon and color.

Add buttons with **Next Track** and **Previous Track** next to it for a full set of controls.

### Show the current song on a wide tile

1. Add a **Music Player** widget and make it two or more tiles wide.
2. Under **Music player**, choose your Spotify account.
3. Under **Style**, choose **Full cover** to fill the tile with the album art, or **Small cover** to show the
   cover with the details below it.
4. Add a **Short Press** action such as **Toggle Play/Pause**, so a press on the widget pauses the music.

See [Music players](/guide/music-players/#the-music-player-widget) for all widget settings.

### Like the song that is playing

1. Add an **Action Button** and give it the **Toggle Liked Song** action.
2. Leave **Mode** on **Toggle**.
3. Let the action drive the button's states. The button turns green while the song is in your Liked Songs
   and shows **Not liked** otherwise.

**Add or Remove in Playlist** works the same way for one playlist: search for it under **Playlist**, or paste
a playlist link, and pick **Add** or **Remove**.

### Control the volume with a slider

1. Add a **Slider** widget.
2. When Macro Deck asks for a variable, choose `spotify_volume`.

Moving the slider changes Spotify's volume, and the slider follows when you change the volume in Spotify. A
slider on `spotify_current_position` jumps to a point in the song instead.

### Color the deck from the album cover

1. Open a widget and select its background color.
2. Switch the color popover to **Variable** and pick the **Album color** of your Spotify player.
3. Use **Add modifier**, for example **Darken**, to keep text readable.

See [Colors from the playing album](/guide/tips/#colors-from-the-playing-album) for details.

## Actions

Each action has a player field. Leave it empty to use your Spotify account.

| Action | What it does |
| --- | --- |
| **Play**, **Pause**, **Toggle Play/Pause** | Starts, pauses or switches playback |
| **Next Track**, **Previous Track** | Skips to the next or previous song |
| **Set Volume** | Sets the volume to a value from 0 to 100 |
| **Volume Up**, **Volume Down** | Changes the volume by 10 percent |
| **Seek** | Jumps to a position in the song, in seconds |
| **Toggle Shuffle** | Turns shuffle on or off, or switches it with **Toggle** |
| **Set Repeat Mode** | **Off**, **Repeat Track** or **Repeat Album/Playlist** |
| **Refresh State** | Asks Spotify for what is playing right away |
| **Play Track** | Plays a song. Search Spotify or pick one of your Liked Songs. Leave it empty to pick a song when you press the button |
| **Play Playlist** | Plays a playlist. Search Spotify or pick one of your playlists. Leave it empty to pick one when you press the button |
| **Play on Device** | Starts playback on a Spotify device you pick, such as your phone or a speaker |
| **Transfer Playback** | Moves playback to another device and keeps it playing or paused |
| **Toggle Liked Song** | Adds the song that is playing to your Liked Songs or removes it. **Mode** is **Toggle**, **Add** or **Remove** |
| **Add or Remove in Playlist** | Adds the song that is playing to a playlist or removes it from there |

**Toggle Play/Pause**, **Toggle Shuffle**, **Set Repeat Mode**, **Toggle Liked Song** and **Add or Remove in
Playlist** can drive a button's states, so the button shows what is going on in Spotify.

**Play on Device** and **Transfer Playback** only list devices where Spotify is open. If the list is empty,
open Spotify on the device and try again.

## Variables

| Variable | Shows |
| --- | --- |
| `spotify_current_track_name` | The song that is playing |
| `spotify_current_artist` | Its artists, separated by commas |
| `spotify_current_album` | Its album |
| `spotify_album_art_url` | A link to the album art |
| `spotify_current_track_url` | A link to the song on Spotify |
| `spotify_current_track_is_liked` | Whether the song is in your Liked Songs |
| `spotify_playback_state` | `playing`, `paused` or `stopped` |
| `spotify_is_playing` | Whether music is playing |
| `spotify_volume` | The volume in percent. You can change it, for example with a slider |
| `spotify_current_position` | How far the song has played, in seconds. You can change it to jump |
| `spotify_track_duration` | How long the song is, in seconds |
| `spotify_progress_percentage` | How far the song has played, in percent |
| `spotify_device_name`, `spotify_device_type` | The device Spotify plays on |
| `spotify_shuffle_enabled` | Whether shuffle is on |
| `spotify_repeat_mode` | `off`, `track` or `context` (album or playlist) |
| `spotify_is_connected` | Whether Macro Deck is connected to Spotify |
| `spotify_top_track`, `spotify_top_artist` | Your top song and top artist on Spotify |
| `spotify_top_tracks`, `spotify_top_artists` | Your top songs and top artists, separated by commas |

Show one in a button label with `{{ vars.spotify_current_track_name }}`.

## Events

Spotify uses the Music Player events, such as **Track Changed**, **Playback Started** and **Volume Changed**.
Set their **Player** to your Spotify account to react only to Spotify. See
[Music player events](/guide/music-players/#events).

## Troubleshooting

- **Spotify Premium required**: Spotify refused a playback command because the account is not Premium.
  Choose **Reconnect** and sign in with a Premium account.
- **Spotify needs new permissions**: a newer Macro Deck uses Spotify features you have not allowed yet.
  Choose **Reconnect** and allow access again.
- **Spotify quota reached** or **Spotify is rate limiting Macro Deck**: too many requests went to Spotify
  with your app's Client ID. Macro Deck pauses and resumes on its own at the time the message shows. Closing
  other apps that use the same Spotify app usually helps.
- The sign-in says **Spotify could not be reached**: see
  [Spotify sign-in says Spotify could not be reached](/guide/troubleshooting/#spotify-sign-in-says-spotify-could-not-be-reached).
