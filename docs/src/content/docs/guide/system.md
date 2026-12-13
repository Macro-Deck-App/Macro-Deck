---
title: System
description: Start programs, open websites and files, control the volume, lock or shut down the computer and show CPU, RAM and GPU usage.
---

The **System** integration controls the computer Macro Deck runs on. It starts and stops programs, opens
websites, files and folders, changes the volume, locks the screen or shuts the computer down, and gives you
variables for CPU, RAM, GPU, disks, audio devices and the app in front. It is always there, with nothing to
set up.

## Examples

### Open your stream dashboard

1. Add **Open Website** to the Short Press of a button.
2. Enter the address in **Website URL**, for example `https://dashboard.twitch.tv`.

The website opens in your default browser. **Open File** and **Open Folder** work the same way for a file
or a folder.

### Mute the system with one button that shows the state

1. Add **Mute / Unmute** to a button.
2. Leave **Audio device** on **Default output device**, or pick a speaker or microphone.
3. Let the action drive the button's states when the editor offers it. The button is green while
   **Unmuted** and red while **Muted**. See [Button states](/guide/actions/#button-states).

**Increase Volume** and **Decrease Volume** change the volume by **Amount (%)**, 5 by default. **Set
Volume** sets it to a fixed **Volume (%)**.

### Start an app, or switch to it if it is already open

1. Add **Launch Application** to a button.
2. Pick the program in **Application**.
3. Set **Mode** to **Start or Focus**.

**Start / Stop Toggle** closes the app on the next press instead. On Windows, **Run as Administrator**
starts it with elevated rights.

### Show CPU and RAM usage on a button

1. Add a button.
2. Set its label to `CPU {{ vars.system_cpu_usage_percent }}% RAM {{ vars.system_ram_usage_percent }}%`.

The values update every 2 seconds. For a chart, add the **History Graph** widget and pick one of these
variables.

### Run a script and show its result

1. Add **Run Command** to a button.
2. Write the command in **Command**, for example `git branch --show-current`, and set **Working Directory**
   to your project folder.
3. In **Save output to variable**, enter a new name such as `branch`.
4. Show it in a label with `{{ vars.branch }}`.

### Lock the computer when you step away

1. Add **Lock Computer** to a button.
2. Press it. The screen locks and asks for your password or PIN.

## Actions

| Action | What it does |
| --- | --- |
| **Launch Application** | Starts a program, with **Arguments** and a **Working Directory**. **Mode**: **Start**, **Start / Stop Toggle** or **Start or Focus**. |
| **Kill Application** | Ends a running process by **Process Name**, for example `notepad`. With **Graceful Shutdown**, on by default, it asks the app to close first. |
| **Open Website** | Opens **Website URL** in the default browser. Accepts variables. |
| **Open File** | Opens a **File** with its default app. |
| **Open Folder** | Opens a **Folder** in the file manager. |
| **Increase Volume** / **Decrease Volume** | Changes the volume of the **Audio device** by **Amount (%)**. |
| **Set Volume** | Sets the volume of the **Audio device** to **Volume (%)**. |
| **Mute / Unmute** | Mutes or unmutes the **Audio device**. Provides the states **Unmuted**, **Muted** and **Unavailable**. |
| **Send Notification** | Shows a notification of your operating system with a **Title** and a **Message**. |
| **Show Macro Deck notification** | Shows a message inside Macro Deck. See [Notifications](/guide/notifications/). |
| **Ask a question** | Pauses the flow and asks on the deck. See [Notifications](/guide/notifications/). |
| **Run Command** | Runs **Command** in a **Shell**: **Default (cmd on Windows, sh on Linux/macOS)**, **PowerShell** or **Bash**. Accepts variables. |
| **Lock Computer** | Locks the screen. |
| **Sleep** | Puts the computer to sleep. |
| **Hibernate** | Saves the session to disk and powers off. Not available on macOS. |
| **Restart** / **Shut Down** | Restarts or shuts down. **Force** ignores apps that would block it, such as one with unsaved work. **Force** has no effect on macOS. |

**Run Command** has a few more settings:

- **Working Directory**: the folder the command starts in.
- **Show Window**: shows the command's window. Off by default.
- **Save output to variable**: the variable that gets what the command prints.
- **Timeout (seconds)**: how long Macro Deck waits, 30 by default and up to 300. `0` waits until the
  command ends. A command still running after the timeout keeps running, unless its output goes to a
  variable.

The action fails when the command ends with an exit code other than 0.

## Variables

| Variable | Shows |
| --- | --- |
| `system_cpu_usage_percent` | CPU usage in percent |
| `system_cpu_name` | The CPU's name |
| `system_ram_usage_percent` | RAM usage in percent |
| `system_ram_used_gb`, `system_ram_total_gb` | RAM in use and installed, in GB |
| `system_gpu_0_usage_percent`, `system_gpu_0_name` | Usage and name of each GPU, counting from 0 |
| `system_volume_percent`, `system_muted` | Volume and mute of the default output device |
| `system_input_volume_percent`, `system_input_muted` | Volume and mute of the default input device |
| `system_pc_name`, `system_os` | The computer's name and operating system |
| `system_date`, `system_time`, `system_datetime` | The current date and time |
| `system_timestamp_unix` | The current Unix timestamp |
| `system_day_of_week`, `system_hour`, `system_minute` | The day of the week, hour and minute |
| `system_locked` | Whether the computer is locked |
| `system_focused_app` | The process name of the app in front |
| `system_focused_app_path` | The program path of the app in front |
| `system_focused_app_bundle_id` | The bundle ID of the app in front |

When an **If / Else** condition or a **Switch** case compares one of these three variables, the value field
suggests apps while you type: apps that run right now, the last 20 apps you had in front and the apps your
folders switch on. You can still type any other value. Macro Deck keeps the list of recent apps on this
computer only, and it is part of your backups. The **bundle ID** suggestions for running apps exist on macOS
only.

The [Variables](/guide/variables/) page explains the rest in detail:

- a volume and mute variable for every speaker and microphone, and variables for every disk,
- [Application variables](/guide/variables/#application-variables): whether an app runs, how many windows it
  has and whether it is in fullscreen. To watch an app, open **Integrations**, choose **System** and add a
  configuration,
- [Battery variables](/guide/variables/#battery-variables) for laptops.

## Troubleshooting

The **System** integration shows on the **Integrations** page when something is missing:

- **Volume control unavailable** on Linux: install `pactl` (PulseAudio or PipeWire) or `amixer` (ALSA).
- **Notifications unavailable** on Linux: install `notify-send` (libnotify).
- **GPU metrics unavailable** on Linux: GPU usage needs the `amdgpu` driver or `nvidia-smi`.
- **Power control unavailable** on Linux: install systemd (`systemctl` and `loginctl`). A polkit policy can
  still refuse a restart or shutdown. On macOS, **Restart** and **Shut Down** need permission under System
  Settings > Privacy & Security > Automation > System Events. On Windows, **Hibernate** works only when
  hibernation is turned on.

On Wayland the focused app variables keep their last value while a native Wayland app is in front. See
[Keyboard actions or Automatic activation do not reach an app on Wayland](/guide/troubleshooting/#keyboard-actions-or-automatic-activation-do-not-reach-an-app-on-wayland).
