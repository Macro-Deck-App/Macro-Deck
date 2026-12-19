---
title: Variables
description: Show live values on your deck and use them in conditions, sliders and automations.
---

A variable is a value Macro Deck keeps up to date, such as the CPU load, the current OBS scene or a counter
of your own. Show it in any label with `{{ vars.name }}`, for example `{{ vars.system_cpu_usage_percent }} %`.
All variables are listed on the **Variables** page.

## Examples

### A death counter

1. On the **Variables** page, create a **Numeric** variable named `deaths`.
2. Add an **Action Button** with the label `Deaths: {{ vars.deaths }}`.
3. Give it **Set Variable** with **Variable** `deaths`, **Operation** **Add** and **Value** `1`.

Every press counts one up and the label follows.

### Show the CPU load on a button

Use the label `CPU {{ vars.system_cpu_usage_percent | round: 0 }} %`. The `round` filter drops the decimals.

### Show the temperature next to the weather

Create a variable with the source **From template** and the template
`{{ vars.weather_temperature }} °C - {{ vars.weather_condition }}`. See [Template variables](#template-variables).

### Control a Home Assistant light with a slider

Bind the light's `brightness_pct` and pick it as the slider's variable, see
[Home Assistant values](#home-assistant-values) below.

## How variables work

Values you can show and use anywhere:

- **Integration variables:** the CPU load, the date, the weather, the current OBS scene.
- **User variables:** your own, for example a `deaths` counter.

Show one in a label with `{{ vars.deaths }}`, like the **Deaths: 3** button above.

A variable that is unavailable, for example while its integration is offline, shows `n/v`. So does a
label that cannot be shown, such as `{{ 100 | minus: vars.cpu }}` while `cpu` is unavailable or a
template with a typo; the other buttons on the page keep updating.

Math filters such as `round`, `floor` or `plus` treat a Text value that holds a plain number, such as
`12.6`, as that number. Any other text, `n/v` included, comes out unchanged, so
`{{ vars.obs_local_recording_timecode | round: 0 }}` shows the timecode as it is.

A user variable is **Text**, **Numeric**, **Boolean** or **Color**. A Color variable holds a color such as
`#3366ff` that widgets, folder backgrounds and the accent color can follow, see
[Colors from a variable](/guide/tips/#colors-from-a-variable).

An action field that stores its result in a user variable, such as the **Answer variable** of
**Ask a question** or **Save output to variable** of **Run Command**, lists your variables and also takes a
new name, which the action creates the first time it writes to it. To pick the new variable's type and
initial value instead, click **+** next to the field: **New variable** opens with what you typed as the
name, and after **Create** the field holds the new variable. In a widget, script or automation it starts
as that item's own variable; choose **Global** under **Scope** for one every flow can use.

Every speaker and microphone gets its own volume and mute variable, named after the device, for
example `system_audio_input_usb_mic_volume_percent`. An unplugged device keeps its variables; they
read as unavailable until it is back. Macro Deck remembers up to 64 devices; after that, the oldest
unplugged device makes room. The volume actions can control the default output, the default
input or one specific device.

The default devices have their own pair: `system_volume_percent` and `system_muted` for the output,
`system_input_volume_percent` and `system_input_muted` for the input. You can set any of these volume
and mute variables with **Set Variable**, or on the Variables page with **Edit value** for a volume and
**Toggle value** for a mute variable. A volume takes a percentage, and a mute variable mutes the device
when set to `true` and unmutes it when set to `false`. To switch between muted and unmuted with one button, use the **Mute / Unmute** action, because
**Set Variable** cannot toggle a variable that belongs to an integration.

Every disk gets numbered variables too: `system_disk_0_*` is the system disk (the drive Windows runs
from, or `/` on macOS and Linux), and the others follow, up to eight. Each disk has:

| Variable | Shows |
| --- | --- |
| `system_disk_0_name`, `_mount_point`, `_file_system` | The disk's name, where it is mounted (for example `C:\` or `/Volumes/Backup`) and its file system. |
| `system_disk_0_total_bytes`, `_used_bytes`, `_free_bytes`, `_usage_percent` | Its size, the space in use, the space still free for you, and how full it is. The numbers match Finder and Explorer: space the system keeps in reserve counts as used. |
| `system_disk_0_read_bytes_per_second`, `_write_bytes_per_second` | How fast it is reading and writing right now. |
| `system_disk_0_read_usage_percent`, `_write_usage_percent` | How busy it is with reading and with writing. A fast SSD handling many requests at once reaches 100 % quickly. |

A disk you plug in while Macro Deck runs gets the lowest free number within a few seconds. A disk you
remove keeps its variables; they read as unavailable until a disk takes its number again. After a
restart the numbering starts over, so a removable disk can end up with a different number. Network
drives and hidden system volumes are left out. On macOS, read and write figures come
from the physical disk, so all volumes on one disk show the same activity. Linux shows no activity
for ZFS pools.

### Home Assistant values

Some integrations, such as Home Assistant, offer far more values than they list up front. These wait
in a collapsed **Unbound variables** group at the top of the integration's variables, on the Variables
page, in every variable picker and on the integration's own page. Open the group, or search for an
entity by name or variable name, then open an entity to see its state and attributes and choose
**Bind** on the one you want: it becomes a normal variable. If you know the entity id, for example
`light.office_lamp` or `light.office_lamp/brightness`, pick the integration in the variable browser and
type it under **Enter a resource ID** instead.

When Home Assistant reports a device as unavailable, for example while a thermostat has dropped off
the network, its bound values keep the last value Home Assistant reported instead of showing `n/v`.
The `state` of a switch, light, thermostat or other device that reports a mode shows `unavailable`
meanwhile, so you can still tell that the device is unreachable; a sensor or number helper keeps its
last value there too. A value you bind during the outage shows `n/v` until the device reports again.

A Slider can control Home Assistant too. In the slider's **Variable** field, open **Unbound variables**
under Home Assistant, then the entity, and pick the value to adjust:

| Entity | Value to pick |
| --- | --- |
| Light | `brightness_pct`, the brightness in percent, or `color_temp_kelvin` |
| Fan | `percentage` |
| Cover, valve | `current_position`, and `current_tilt_position` for a cover |
| Media player | `volume_level` |
| Thermostat, water heater | `temperature` |
| Thermostat, humidifier | `humidity` |
| Number, number helper | `state` |

The slider shows the value Home Assistant reports and sends the new one when you let go. Dragging a
light to zero turns it off, and dragging a light that is off turns it on. An entity with nothing to
adjust right now, such as a media player in standby, ignores the slider. A value you bound before as
**Text** is not offered: remove that variable and bind the value again.

![The Variables page with the user variable deaths and Home Assistant's variables below a collapsed Unbound variables group](../../../assets/guide/variables.png)

A user variable can also **read from a file**, like OBS's *Read from file*: choose **Read from file** as
its source when you create it and pick the file. The variable shows the file's content and follows every
change another program or script makes to it. A trailing line break is ignored, and a number or true/false
variable needs content of that kind. While the file is missing, unreadable or does not fit, the variable
reads as unavailable.

Such a variable is read-only. Turn on **Allow write-back** to let changes made in Macro Deck, for example
with a slider or **Set Variable**, go into the file too. **File settings** in the variable's menu changes
the file or write-back later. When you export widgets, a variable that reads from a file travels as an
empty variable: neither its path nor the file's content goes into the archive. Macro Deck watches the file
for changes; a file on a network share may not report them.

To save any variable's value on demand, use the **Write Variable to File** action. It replaces the file's
content with the current value, creates the file if needed, and needs a full path whose folder exists.

Only your own variables can read from a file. To keep a file up to date with any other variable, for
example the current OBS scene or `system_cpu_usage_percent`, create an automation: the event
**Variable Changed** watching that variable runs **Write Variable to File** for the same variable.
Every change then lands in the file.

### Application variables

The System integration tells you whether an application runs and how its windows are shown, for
example to show other buttons while a game is in fullscreen or only while an app is minimized.

The application in front gets two variables of its own: `system_focused_app_window_state` and
`system_focused_app_instances`, next to `system_focused_app`.

In an **If / Else** condition or a **Switch** case, a window state variable offers its values as a list, so
you pick **Full screen** or **Minimized** instead of typing `fullscreen` or `minimized`.

To watch an application whether it is in front or not, open **Integrations**, choose **System** and
add a configuration: give it a **Configuration name**, for example `Game`, and pick the **Application**
from the running processes, or enter its process name or the path to the program. You can watch up to 16
applications. Each one gets four variables, named after the configuration:

| Variable | Shows |
| --- | --- |
| `system_app_game_running` | Whether the application runs. |
| `system_app_game_instances` | How many of its processes run. Browsers and many other apps start several processes for a single window, so use the window count to know how many are open. |
| `system_app_game_windows` | How many windows it has open, minimized ones included. |
| `system_app_game_window_state` | `fullscreen`, `maximized`, `normal` or `minimized`; `no_window` while it runs without a window, and `not_running`. |

With several windows, the most visible one counts: one fullscreen window makes the application
`fullscreen`, and it is `minimized` only when all of its windows are. A process name such as `chrome`
counts every process with that name; a program path counts only that program.

Some limits apply:

- **macOS** needs Accessibility access to read windows. Until you allow Macro Deck under System Settings,
  Privacy & Security, Accessibility, the window state and window count are unavailable, and the
  focused application's window state stays empty. A hidden app counts as `minimized`, and a window that
  fills the screen apart from the menu bar and the Dock counts as `maximized`. Windows on another Space,
  including a fullscreen app's own Space, may not be counted while you are on a different one.
- **Linux** reads windows on X11 only. On Wayland the window state and window count are unavailable.
  Windows of programs that do not report their process are not counted.
- **Windows** shows apps from the Microsoft Store as `no_window`, because their windows belong to a
  separate system process.

Watched applications are settings of this computer: a profile or deck you import on another computer
shows these variables only once you add the same configuration there.

### Variables of a widget, script or automation

The variables on the **Variables** page are global: every button, script and automation sees them. A
widget, a script and an automation can also have variables of their own, which nothing else sees. Open
one in its editor and choose **Variables** in the toolbar of its actions (**Variables of this widget**,
**Variables of this script** or **Variables of this automation**). The panel lists its own variables
under **Widget variables**, **Script variables** or **Automation variables**, and you add, edit and
remove them there. In a variable picker they appear under **This widget**, **This script** or **This
automation**. A new script or automation has no **Variables** button until you save it once.

An own variable with the same name as a global one hides the global one there, so a `count` of a script
is a different variable from the global `count`, and **Set Variable** inside the script changes the
script's. Which `count` a step sees:

- In a widget's actions: the widget's own, then the global one.
- In a script: the script's inputs, then the script's own variables, then, for a script that runs on a
  widget, that widget's variables, then the global one.
- In an automation: the automation's own, then the global one.

A script started with **Run Script** sees only its own variables, not those of the script, widget or
automation that started it; pass values to it as inputs instead.

**Variable Changed**, **Variable Created** and **Variable Deleted** do not run for the variables of a script
or an automation. For a widget's variables they follow the same order as a step:

- A widget's own trigger runs for that widget's variable, and for a global one only when the widget has
  no variable of that name.
- An automation, and any other widget without a variable of that name, run for a widget's variable
  only when no global variable has that name, as with the
  [countdown, stopwatch](/guide/widgets/#countdown-and-stopwatch) and [calendar](/guide/calendars/#calendar-widget) variables. With a
  global `count`, a widget's `count` runs none of them.

This also holds for a trigger that does not pick a variable. Their variable picker lists only names
these events can run for.

Deleting a widget, script or automation deletes its variables, and duplicating one copies them. When you
export or share widgets, the scripts they use bring their variables along. The **Variables** page still
lists only global variables.

### Battery variables

Every device a [Battery](/guide/widgets/#battery) widget can show gets seven variables, named after the device, for
example `battery_pixel_8_3f9a1c2e_level`. They belong to the integration or plugin that reports the device,
so on the **Variables** page an Android phone's variables are listed under **ADB / Android Debug Bridge**
and a headset's under the plugin that reports it:

- `_level`: the charge in percent, with the unit `%`.
- `_charging`: whether the device charges.
- `_connected`: whether the device is reachable.
- `_state`: `charging`, `discharging`, `full`, `not-charging` (plugged in but not charging) or `unknown`,
  and `disconnected` while the device is not connected or not available.
- `_time_remaining_minutes`: how many minutes the battery lasts, rounded up.
- `_time_to_full_minutes`: how many minutes until the battery is full, rounded up.
- `_health`: what the battery reports about its condition: `good`, `overheat`, `dead`, `over-voltage`,
  `cold`, `failure` or `unknown`.

The two time variables read 0 when the device does not report the time, and while it is not connected or
not available. While Macro Deck runs, the names stay the same when the device is renamed; after a restart
they follow the device's name at that time. When a device is not connected or not available, for example
while ADB is off, `_connected` and `_charging` are false, `_state` reads `disconnected`, and `_level` keeps
the last level that was reported, so check `_connected` before you rely on the level. While a device is not
available, `_health` also keeps the last value that was reported. Some devices never report a level; their `_level` reads 0 even while they are
connected, so a rule such as "below 20" would fire for them. The variables are deleted when the device is
removed for good, for example by the plugin that reported it, and when you uninstall that plugin. After
Macro Deck restarts, they come back as soon as the device is reported again.

### AI agent variables

Macro Deck counts what your [AI agents](/guide/ai-agents/) are doing in variables, so a key or an
automation can react when an agent waits for you. Five of them count all agents together and belong to
**AI Agents**:

- `ai_agents_open_requests`: requests that wait for an answer, of any kind.
- `ai_agents_open_approvals`: requests that ask for permission or a yes or no.
- `ai_agents_open_questions`: requests that ask you to pick an option or write an answer.
- `ai_agents_running_sessions`: sessions that are working.
- `ai_agents_waiting_sessions`: sessions that cannot continue without you.

Each integration or plugin that provides AI agents gets the same counts for its own agents, named after
it, for example `ai_agent_claude_code_3f9a1c2e_open_requests`, and listed under it on the **Variables** page.
It only gets the request counts when it reports requests and the session counts when it reports sessions.
While it is not connected they read 0.

Every usage limit gets up to four variables, named after the integration, the limit and its account, for
example `ai_limit_claude_code_weekly_limit_work_7b1e04d2_used_percent`. Their names on the **Variables**
page also say which model or session a limit applies to:

- `_used_percent` and `_remaining_percent`: how much of the limit is used and left, with the unit `%`. A
  limit without an upper bound, such as the cost so far this month, has neither.
- `_resets_in_minutes`: how many minutes until the limit resets, rounded up, and 0 when the agent does not
  say.
- `_current`: whether the values are up to date. It is false while the agent is not connected or its usage
  could not be read; the percentages then keep the last known values.

A limit's variables are deleted when the integration stops reporting the limit, and all of them when you
uninstall the plugin that provides them.

### Template variables

A **template variable** combines other variables, text and filters into a new variable. Choose
**From template** as the source when you create a variable, pick its type and write the template in the
same syntax labels use, for example `CPU: {{ vars.system_cpu_usage_percent }}%` or
`{{ vars.weather_temperature }} °C - {{ vars.weather_condition }}`. Below the field you see the value the
variable would get. The `{{ }}` button opens the template editor, which lists your variables, filters
and logic blocks to insert and previews the result. While you type there, it suggests variables after
`{{` or `vars.`, filters after `|` and logic blocks such as `if` or `for` after `{%`.

The value follows every change to the variables the template reads, including other template variables:
with `template_status` reading `template_temperature_text`, which reads `weather_temperature`, a new
temperature updates both. A template variable announces a change, for example to **Variable Changed**,
only when its value really changes. **Template settings** in the variable's menu changes the template or
the decimal places later; to change the type, create the variable again.

A template that reads no variable and not the time, such as `{{ math.random 1 7 }}`, has nothing to follow.
Its value stays the same until Macro Deck starts again, you change the template or its decimal places, or
**Refresh Template Variable** runs. The dialogs and the template editor say so when you write such a
template. They also tell you when the value they show is only a sample: a random template gives a new
result every time it is previewed, so the variable usually holds a different one.

To get a new value on demand, for example a new random number from `{{ math.random 1 7 }}` on every
press, add the **Refresh Template Variable** action of the **Variables** integration to a button or an
automation. Its picker lists only template variables. Like **Set Variable**, it picks the button's,
automation's or script's own variable before a global one of the same name. The variable has its new value
as soon as the action finishes, and variables that read it follow shortly after. **Variable Changed** fires
only when the value really changed. The action fails when the variable does not exist, is not a template
variable, or its template gives no value it can hold.

To get a new value at fixed times, put **Refresh Template Variable** in an automation with a **Schedule**
event. A normal variable that **Set Variable** writes on the same event works too.

The type is checked: a **Numeric** variable needs a number with a dot as the decimal separator, a
**Boolean** variable needs `true`, `false`, `1` or `0`, a **Color** variable a color such as `#FF8800`. While the template produces something else or
cannot be rendered, the variable reads as unavailable and its row says why. A template that reads its
own variable, directly or through other template variables, is refused, and if a later change closes
such a loop, the variables in it read as unavailable until the loop is gone.

Some things to know:

- A template variable is read-only: **Set Variable**, sliders and plugins cannot write to it.
- Templates are rendered again when a variable they read changes or **Refresh Template Variable** runs. A template that shows the current
  time, with `date.now`, `date.utc_now` or `'now' | date: '%H:%M'`, is also rendered again at the start
  of every minute, in your computer's time zone. That holds wherever you write a template: template
  variables, button labels and **State mapping**, gauge names and titles, graph titles and subtitles, slider,
  countdown and stopwatch labels and clock captions. A change is announced only when the value really
  changes, so a template that shows only the date stays quiet all day.
- After a start, a template that reads a plugin's variables shows empty values until the plugin is
  ready, and then updates.
- An automation that writes a variable whenever a template variable reading it changes is a loop
  Macro Deck cannot see. Avoid it.
- When you export widgets, a template variable travels as its template and renders again after import.

### Find where a variable is used

Before you delete a variable, check what still uses it. On the **Variables** page, the small line under
each variable says how many places use it, or **Not used**. Click that line to see the list. The variable
browser of the action editor shows the same line. The list shows every place that reads or writes the
variable:

- **Widgets**, with their profile, folder, column and row: labels and other text, **State mapping**,
  colors, the variable a slider, graph or gauge follows, and the widget's actions and triggers.
- **Folders** and **Profiles** whose background color follows the variable.
- **Automations** and **Scripts**, in their actions, conditions and **Variable Changed**,
  **Variable Created** and **Variable Deleted** triggers.
- **Template variables** whose template reads it, and the accent color under **Appearance**.

**Open** next to an entry takes you there: a widget opens in its editor, switching profile if needed, and
an automation or script opens with that item selected. If the page you are on has unsaved changes,
Macro Deck asks first.

The list follows the same rules as the flows themselves (see
[Variables of a widget, script or automation](#variables-of-a-widget-script-or-automation)):

- A widget, script or automation with its own variable of the same name is listed for the global one
  only where it still reaches it, such as an automation's **Variable Changed** trigger.
- A widget's own variable always lists that widget, and also any other widget or automation whose
  **Variable Changed**, **Variable Created** or **Variable Deleted** trigger watches it.

A plugin's own widget that stores a variable's name in its own settings, not as `{{ vars.name }}`, cannot
be found this way.

### Share variables with another Macro Deck

With **Macro Deck Delegate**, one Macro Deck can use the variables of another one, for example to show
on your streaming PC whether OBS on your gaming PC is live. Both sides have to agree:

1. On the Macro Deck that has the variable, open the variable's menu on the **Variables** page and
   choose **Share with other Macro Decks**. Any global variable can be shared, your own and integration
   variables alike. Shared variables are marked **Shared**; **Stop sharing** in the same menu takes it
   back.
2. On the other Macro Deck, add or edit the **Macro Deck Delegate** connection to it and turn on
   **Import shared variables**. It is off by default.

The shared variables then appear there under the other computer's name, so
`obs_streaming` shared by a computer called *Gaming-PC* becomes `{{ vars.gaming_pc_obs_streaming }}`.
Sharing and unsharing show up within a few seconds, without a restart. While the other Macro Deck is off
or cannot be reached, its variables read as unavailable; once it is back, they catch up within a few
minutes at most. If a name is already taken by another variable, or is longer than 64 characters with the
computer's name in front, that variable is left out, and the connection shows a warning listing it.

A shared variable that can be changed on its own Macro Deck can be changed from the other one too, for
example with a slider or **Set Variable**, so anyone who can change variables on the importing Macro
Deck can change it. A Macro Deck from before variable sharing simply shares nothing.
