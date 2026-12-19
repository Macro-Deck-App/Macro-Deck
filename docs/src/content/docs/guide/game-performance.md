---
title: Game Performance
description: How Macro Deck shows the FPS, frame times and resource usage of the game you are playing on Windows, as variables and as a widget with graphs.
---

The Game Performance integration shows how the game you are playing runs: FPS, the average and the 1 % and
0.1 % lows, frame times, and how much CPU, GPU, RAM and video memory the game itself uses. Everything is
available as variables and in the **Game Performance** widget, which draws FPS and frame time graphs.

It is available on Windows and is turned off by default. Turn it on under **Integrations**.

Macro Deck never injects anything into the game. It reads frame data from Windows event tracing, the
same source tools like PresentMon use, so it works with anti-cheat protected games too, and it reads only
while the integration is turned on.

## Allowing frame data

Windows only gives frame data to administrators and to members of the **Performance Log Users** group.
Macro Deck itself never runs as administrator, so the first time you turn the integration on, the
**Integrations** page shows **FPS needs permission**:

1. Choose **Grant access**. Windows asks for administrator permission once, to add your account to the
   **Performance Log Users** group.
2. Sign out of Windows and sign in again. Windows applies a group change only to new sign-ins, so until
   then the page shows **Sign out to finish**.

Until then, everything except FPS and frame times already works: CPU, GPU, RAM and video memory usage, the
game name and the session duration do not need the permission.

To undo it, remove your account from the group again, for example with
`net localgroup "Performance Log Users" <your user name> /delete` in a terminal run as administrator. On
Windows in another language the group has a translated name, which **Computer Management** shows under
**Local Users and Groups**.

## Choosing the game

Open **Integrations**, choose **Game Performance** and pick under **Game**:

- **Detect automatically**: Macro Deck follows the game you play in fullscreen, including borderless
  fullscreen. It picks the foreground window once it covers the whole screen and draws frames, and keeps
  following that game when you switch to another window, until the game exits.

  Turn on **Also detect games in a window** for games you play in a window, like Minecraft. Macro Deck
  then also picks a foreground window that keeps drawing at least 20 frames per second. Under **Ignored
  programs**, add one entry per program that should never count as a game. The list starts
  with common browsers, Discord, Spotify, OBS and the Steam overlay; remove a name to have it detected.
- **Specific process**: Macro Deck always watches one game, whether or not it is in the foreground. Enter
  its executable under **Process name**, for example `eldenring.exe`. The Task Manager's **Details** tab
  shows the name.

The game name comes from the program's file description. For games that run in Java or Python, such as
Minecraft, it comes from the window title instead.

A game counts as running from the moment Macro Deck finds it. The session duration and the average FPS
start again when you start the game again.

## The Game Performance widget

Add the **Game Performance** widget to a folder and choose in its settings:

- **Metrics**: which values it shows and in which order. The first one is the large value when the widget
  is small.
- **Graph history**: how far back the FPS and frame time graphs reach, from 30 seconds to 5 minutes.
- **Show game name and icon**: whether the title shows the game and its icon or only **Game Performance**.

A widget of one cell, or one that is only one cell wide or high, shows the first metric with a small FPS
graph. From two by two cells on, it shows every chosen metric and two graphs: FPS and the longest frame of
each second. Spikes in the frame time graph are the stutters you feel in the game. Both graphs scale to
their highest value in the shown history and move on once per second.

While no game runs, the widget shows **No game detected**.

## Variables

| Variable | Contains |
| --- | --- |
| `game_performance_is_running` | Whether a game is being watched |
| `game_performance_game_name` | The game's name, taken from its executable |
| `game_performance_fps` | Frames per second over the last second |
| `game_performance_fps_average` | The average FPS since the game was found |
| `game_performance_fps_low_1_percent` | The 1 % low FPS over the last 1000 frames |
| `game_performance_fps_low_0_1_percent` | The 0.1 % low FPS over the last 10000 frames |
| `game_performance_frame_time_ms` | The average frame time over the last second, in milliseconds |
| `game_performance_frame_time_max_ms` | The longest frame of the last second, in milliseconds |
| `game_performance_cpu_usage_percent` | The game's share of the whole CPU, in percent |
| `game_performance_gpu_usage_percent` | The game's use of its busiest GPU engine, in percent |
| `game_performance_ram_used` | The game's working set, in bytes |
| `game_performance_vram_used` | The dedicated video memory the game uses, in bytes |
| `game_performance_session_duration` | How long the game has been running, in seconds |

The values other than `game_performance_is_running` are unavailable while no game runs, and the frame
values are unavailable without the permission. When the game stops drawing, for example while it is
minimized, FPS reads 0 and the frame values are unavailable.

The 1 % low is the FPS that matches the slowest 1 % of frames: Macro Deck takes the frame time that 99 %
of the last 1000 frames are faster than and turns it into FPS. The 0.1 % low does the same for the slowest
0.1 % of the last 10000 frames. They are unavailable until enough frames have been drawn, that is about one
second for the 1 % low at 100 FPS.

## Examples

### Show FPS on a button

Put `{{ game_performance_fps }} FPS` in the label of an **Action Button**.

### Color a button when the game stutters

Give an **Action Button** two states and use **State mapping** with a rule that picks the warning state
while `game_performance_fps_low_1_percent` is below `60`. See [Button states](/guide/actions/#button-states).

## Limits

- The FPS are the frames the game hands to Windows, measured the way PresentMon does. Frame generation,
  for example DLSS Frame Generation, can add frames that are not counted.
- Games that draw through OpenGL or Vulkan without a DXGI swap chain are counted by the frames Windows
  shows, which is the same number in most cases.
- Windows limits how many event tracing sessions run at once. When Macro Deck cannot start its own, the
  **Integrations** page shows **FPS unavailable**; close other monitoring tools and choose **Check again**.
