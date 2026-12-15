---
title: Music players
description: Show what is playing and control your music from Macro Deck with the Music Player widget, YouTube Music Desktop App, SinusBot or music in your browser.
---

The **Music Player** widget shows the song that is playing, with the album art and how far it has played.
Buttons control the music with play, pause, skip and volume actions. Every music player you connect works
the same way, so you learn it once.

Macro Deck works with these players:

- [Spotify](/guide/spotify/)
- [Jellyfin](/guide/jellyfin/)
- [SoundPad](/guide/soundpad/)
- [YouTube Music Desktop App](#youtube-music-desktop-app)
- [SinusBot](#sinusbot)
- Music in your browser, through [WebNowPlaying](#webnowplaying)

## Set it up

1. Connect at least one player. See the section for your player below.
2. Add a **Music Player** widget to your deck.
3. Under **Music player**, choose the player. **Active player** follows whichever player started playing
   last, and moves to another one that is still playing when that player is paused.
4. Add a **Short Press** action to the widget, for example **Toggle Play/Pause**, so a press on the widget
   pauses the music.

Until a player is connected, the widget says **Set up a music provider**.

## Examples

### Control whichever player is playing

1. Add a **Music Player** widget and choose **Active player** under **Music player**.
2. Start music in Spotify, then in YouTube Music Desktop App. The widget switches to the player that started
   last.
3. Pause YouTube Music Desktop App while Spotify keeps playing. The widget goes back to Spotify.

### Show a big cover

1. Add a **Music Player** widget and make it two or more tiles wide and high.
2. Under **Style**, choose **Full cover**. The album art fills the tile and the text sits on top of it.
3. Under **Display**, turn off what you do not need, for example **Timeline**.

### Like a song in YouTube Music

1. Add an **Action Button** and give it the **Rate Track** action from YouTube Music Desktop App.
2. Set **Mode** to **Toggle Like**.
3. Show `{{ vars.ytmdesktop_like_status }}` in the label, or follow `ytmdesktop_is_liked` with the button's
   states.

### Pick a song when you press the button

1. Add an **Action Button** with the **Play Track** action of your player.
2. Leave the track empty.
3. Press the button. Macro Deck asks you to pick a track and plays it.

**Play Playlist** works the same way for playlists.

### Do something when the song changes

1. Open **Automations** and add an automation.
2. Choose the **Track Changed** event under **Music Player**. Set **Player** to limit it to one player.
3. Add the actions to run. They can use the new song with `{{ event.trackName }}` and
   `{{ event.artistName }}`.

## The Music Player widget

| Setting | What it does |
| --- | --- |
| **Music player** | The player the widget shows. **Active player** follows the player that started playing last. When it is paused, the widget moves to another player that is still playing, or stays if there is none |
| **Style** | **Small cover** shows the cover with the details below it. **Full cover** fills the tile with the cover and puts the text on top |
| **Header (provider)** | Shows the player's icon and name |
| **Source**, **Title**, **Artist**, **Album**, **Timeline** | Shows or hides each line. **Album** is only there with **Small cover** |
| **Background Color** | Without a color of your own, the widget takes its color from the album art |

The widget does nothing on a press until you add an action to it. When a player cannot be reached for a
while, the widget says it is temporarily unavailable and Macro Deck keeps retrying.

## Actions

The players on this page share these actions. Each action has a field for the player. You find them under
the player's name, for example under **YouTube Music Desktop App**.

| Action | What it does |
| --- | --- |
| **Play**, **Pause**, **Toggle Play/Pause** | Starts, pauses or switches playback |
| **Next Track**, **Previous Track** | Skips to the next or previous track |
| **Set Volume** | Sets the volume to a value from 0 to 100 |
| **Volume Up**, **Volume Down** | Changes the volume by 10 percent |
| **Seek** | Jumps to a position in the track, in seconds |
| **Toggle Shuffle** | Turns shuffle on or off, or switches it with **Toggle** |
| **Set Repeat Mode** | **Off**, **Repeat Track** or **Repeat Album/Playlist** |
| **Refresh State** | Asks the player for what is playing right away |

**Toggle Play/Pause**, **Toggle Shuffle** and **Set Repeat Mode** can drive a button's states, so the button
shows **Playing** or **Paused**, shuffle **On** or **Off**, or the repeat mode.

Some players add more actions. They are listed in the sections below.

## Variables

Each player has its own variables, listed in its section. On top of that, every player you set up gets an
**Album color** variable named `music_player_<player>_album_color`. It holds the average color of the
current cover, for widget backgrounds and other colors. See
[Colors from the playing album](/guide/tips/#colors-from-the-playing-album).

## Events

These events are listed under **Music Player** and work for every player. Set **Player** to run only for one
player. Left empty, an event runs for all of them.

| Event | When it runs | Values |
| --- | --- | --- |
| **Track Changed** | A different track started playing | `trackName`, `artistName`, `albumName`, `previousTrackName` |
| **Playback Started** | Playback starts or resumes | |
| **Playback Paused** | Playback pauses | |
| **Playback Stopped** | Playback stops | |
| **Playback Device Changed** | Playback moves to another device | `deviceName`, `previousDeviceName` |
| **Volume Changed** | The volume changes | `volume`, `previousVolume` |
| **Player Connected** | Macro Deck reaches the player again | |
| **Player Disconnected** | Macro Deck loses the player | |

Every event also carries `instance`, the player it is about. Use a value in an action with
`{{ event.trackName }}`.

## YouTube Music Desktop App

Macro Deck controls the YouTube Music Desktop App through its Companion Server. You need version 2.0.6 or
newer of the app.

1. Open YouTube Music Desktop App and go to **Settings**, **Integrations**.
2. Switch on **Companion Server**.
3. Switch on **Companion Authorization**. The app switches it off again by itself once Macro Deck is allowed.
4. In Macro Deck, open **Integrations**, choose **YouTube Music Desktop App** and choose **Set up**.
5. Choose **Continue**. Macro Deck shows an authorization code.
6. Choose **Continue** again. A window opens in YouTube Music Desktop App with Macro Deck and a code.
7. Check that the codes match and click **Allow** within 30 seconds.

If the app runs on another computer, enter its **Address** under **Advanced configuration**. The **Port** is
always 9863.

More actions:

| Action | What it does |
| --- | --- |
| **Play Track** | Plays a track from the current queue. Leave it empty to pick one when you press the button |
| **Play Playlist** | Plays one of your playlists. Leave it empty to pick one when you press the button |
| **Rate Track** | **Like**, **Dislike**, **Clear**, **Toggle Like** or **Toggle Dislike** for the track that is playing |
| **Mute** | Mutes or unmutes the app. **Mode** is **Toggle**, **On** or **Off** |
| **Play Video or URL** | Plays a YouTube Music link, a youtu.be link, a video id or a playlist id |

Variables:

| Variable | Shows |
| --- | --- |
| `ytmdesktop_current_track_name`, `ytmdesktop_current_artist`, `ytmdesktop_current_album` | What plays |
| `ytmdesktop_album_art_url` | A link to the cover |
| `ytmdesktop_playback_state`, `ytmdesktop_is_playing` | `playing`, `paused` or `stopped`, and whether it plays |
| `ytmdesktop_current_position`, `ytmdesktop_track_duration` | How far the track has played and how long it is, in seconds |
| `ytmdesktop_progress_percentage` | How far the track has played, in percent |
| `ytmdesktop_volume`, `ytmdesktop_is_muted` | The volume in percent and whether the app is muted |
| `ytmdesktop_like_status`, `ytmdesktop_is_liked` | The rating, `like`, `dislike` or `indifferent`, and whether the track is liked |
| `ytmdesktop_shuffle_enabled`, `ytmdesktop_repeat_mode` | Shuffle and the repeat mode, `off`, `track` or `context` |
| `ytmdesktop_is_live`, `ytmdesktop_ad_playing` | Whether a live stream or an ad plays |
| `ytmdesktop_media_type` | `audio`, `video`, `uploaded` or `podcast` |
| `ytmdesktop_video_id`, `ytmdesktop_device_name` | The video id and the device name |
| `ytmdesktop_is_connected` | Whether Macro Deck reaches the app |

You can change `ytmdesktop_volume` and `ytmdesktop_current_position`, for example with a slider.

The **Rating Changed** event runs when the track that is playing gets liked, disliked or its rating is
cleared. Limit it with **Rating** to **Liked**, **Disliked** or **Rating cleared**. It hands over
`likeStatus`, `previousLikeStatus`, `trackName` and `videoId`.

If **Integrations** says **YouTube Music Desktop App rejected the authorization**, the access was removed in
the app. Choose **Open setup** and allow Macro Deck again.

## SinusBot

Macro Deck controls instances of a [SinusBot](https://sinusbot.com) server. Add one configuration for each
instance.

1. Open **Integrations**, choose **SinusBot** and choose **Add configuration**.
2. Enter the **Server URL** of your SinusBot, for example `http://your-bot:8087`.
3. Enter your SinusBot **Username** and **Password**, then choose **Continue**.
4. Under **Instance**, choose the instance this configuration controls.

If no instances are found, create an instance in the SinusBot web interface first. Macro Deck stores the
password encrypted.

More actions: **Play Track** plays a file from your SinusBot. Leave it empty to pick one when you press the
button. SinusBot repeats the current track or not at all, so **Repeat Album/Playlist** turns repeat on as
well.

Each instance has variables named after its configuration, `sinusbot_<configuration>_<ending>`, for example
`sinusbot_<configuration>_current_track_name`:

| Ending | Shows |
| --- | --- |
| `current_track_name`, `current_artist`, `current_album` | What plays |
| `album_art_url` | A link to the cover |
| `playback_state`, `is_playing` | `playing`, `paused` or `stopped`, and whether it plays |
| `current_position`, `track_duration`, `progress_percentage` | Progress in seconds and in percent |
| `volume` | The volume in percent |
| `shuffle_enabled`, `repeat_mode` | Shuffle and repeat |
| `device_name`, `device_type` | The device SinusBot reports |
| `is_connected` | Whether Macro Deck reaches the instance |

## WebNowPlaying

WebNowPlaying lets Macro Deck see and control music that plays in your browser, on the sites the
WebNowPlaying extension supports. The browser has to run on the same computer as Macro Deck.

1. Install the WebNowPlaying extension in your browser.
2. In the extension's settings, open the adapters and turn on the Macro Deck adapter (port 8698).
3. In Macro Deck, open **Integrations**, choose **WebNowPlaying** and turn it on. It is off until you do.

When several tabs play, Macro Deck follows the one that was active most recently, and prefers a tab whose
volume is not at zero. A command only works when the site supports it, for example not every site lets you change shuffle.

Variables:

| Variable | Shows |
| --- | --- |
| `webnowplaying_player_name` | The site that plays |
| `webnowplaying_current_track_name`, `webnowplaying_current_artist`, `webnowplaying_current_album` | What plays |
| `webnowplaying_album_art_url` | A link to the cover |
| `webnowplaying_playback_state`, `webnowplaying_is_playing` | `playing`, `paused` or `stopped`, and whether it plays |
| `webnowplaying_current_position`, `webnowplaying_track_duration` | How far the track has played and how long it is, in seconds |
| `webnowplaying_progress_percentage` | How far the track has played, in percent |
| `webnowplaying_volume` | The volume in percent |
| `webnowplaying_shuffle_enabled`, `webnowplaying_repeat_mode` | Shuffle and the repeat mode |
| `webnowplaying_rating` | The rating the site reports, as a number |
| `webnowplaying_is_connected` | Whether the browser extension is connected |

You can change `webnowplaying_volume` and `webnowplaying_current_position`, for example with a slider.

If **Integrations** says **WebNowPlaying port is already in use**, another app already uses port 8698, for
example Macro Deck 2 with the WebNowPlaying plugin. Close it, then turn the WebNowPlaying integration off and
on again.

## Troubleshooting

- The widget says **Set up a music provider**: no player is connected yet. Set one up under
  **Integrations**.
- The widget says **Not connected** or **Nothing playing**: start the player, or start some music in it.
- Spotify problems: see [Spotify](/guide/spotify/#troubleshooting).
- The YouTube Music Desktop App setup says it could not reach the app: check that the app runs and that
  **Companion Server** is switched on under **Settings**, **Integrations**.
