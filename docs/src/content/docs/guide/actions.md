---
title: Actions and button states
description: What a button does when you press it, and how it shows what is going on.
---

An action is one thing a widget does, such as switching an OBS scene, pressing a hotkey or opening a
website. A trigger decides when it runs: on a short press, a long press, a double tap or when something
happens, for example OBS starts streaming.

## Examples

### A mute button that shows the real state

1. Add an **Action Button** and give it the action **Mute / Unmute** from **System** and pick your microphone as the **Audio device**.
2. The editor offers to let the action drive the button's states. Accept it.
3. Give the **Muted** state a red color and a crossed-out mic icon.

The button now shows whether the mic is muted. For a button whose state follows a variable instead, for
example Discord's mute, use **State mapping**, see [Button states](#button-states).

### Start the stream with a long press

Put the action that starts the stream under **Long Press** instead of **Short Press**. A quick tap can no
longer start it by accident.

### Several things on one press

Actions run from top to bottom. For example: mute the mic, **Wait** 3 seconds, switch the scene. Choose **Run**
in the editor to try it without pressing the button.

### Different actions for different values

Use **Switch** with a variable under **Switch on** and add a **Case** for each value, for example one per
repeat mode of a music player.

## Actions and triggers

What a widget does, and when. The **Scenes** button runs **Change Folder to** on a short press:

![The widget editor of the Scenes button: a Short Press trigger with a Change Folder to action](../../../assets/guide/widget-editor-scenes.png)

| Trigger | Example action |
| --- | --- |
| Short Press | Switch OBS scene |
| Long Press | Start the stream |
| Double Tap | Mute all audio |
| Event | Turn the mic slider's accent red when OBS reports **Streaming Started** |

Some widgets already do something on a short press before you add anything: pressing a **Weather** widget
opens its details (for a location from a plugin, only when that plugin offers details), and a **Calendar**
widget its list of events or the details of its next event. Give such
a widget a Short Press action of your own and yours runs instead. A hardware deck has no screen for these
details, so these widgets do nothing there until you add an action.

Every widget with actions, sliders included, can add event triggers next to its press triggers. Give an
event trigger a **Name** to tell several of them apart in the **Events** list.

Once a widget has a Double Tap action, its Short Press waits a moment to see whether a second tap follows,
so a single tap runs slightly later. A double tap runs only the Double Tap action. On a slider, a double tap
still moves the level with each tap, and the tile flashes like a pressed button once the double tap is
recognised.

Actions run top to bottom. **If / Else**, **Switch**, **Repeat** and **Wait** build longer flows, for example:
*mute the mic, wait 3 seconds, switch the scene*. **Run** tries them out right away.

An **If / Else** can check more than one condition: **+ else if** adds another, and the first one that applies
runs. The **X** next to a condition removes it together with its actions. If you remove the first one, the next
**Else if** becomes the **If** and keeps its condition and actions. The **If** has no **X** while there is no
**Else if** to take its place.

Each action starts with the icon of the integration it comes from, so two actions with the same name, such
as **Start Recording** from OBS Studio and from Meld Studio, are easy to tell apart. Point at the icon to see the
integration's name.

**Switch** picks one path by a value, so a single block replaces a chain of **If / Else** blocks. Put the value
to look at in **Switch on**, usually a variable, then add a **Case** for each value you care about and the
actions to run for it. The cases are checked from top to bottom and only the first match runs. **Otherwise**
runs when no case matches or the variable you picked has no value. Matching works like **If / Else** with *is*: text must match exactly, so
`all` does not match `All`, while numbers compare by value.

Some variables suggest values when you compare them, in a condition and in a **Case** alike. The window
state variables offer their states as a list to pick from. The app in front (`system_focused_app` and its
path and bundle ID) suggests apps while you type, and you can still type any other app. Plugins can suggest
values for their own variables too.

Conditions read a number the same way on every computer, with a dot as the decimal separator, whatever
language Windows, macOS or Linux runs in. A **Numeric** variable with the value `12.5` therefore equals `12.5`
but not `12,5`, and *contains* `.5`. Conditions that compare such a variable with a comma number stopped matching
in Macro Deck 3.0.1, so write the dot instead. *contains* and *starts with* look at the text saved for the
variable, so `1.50` contains `1.50`. Macro Deck tidies a number when it saves it, so `007` is saved as
`7`; keep codes with leading zeros in a **Text** variable. The value an event hands over, such as the
new value of **Variable Changed**, is a number rather than the saved text, so there `1.50` reads as `1.5`.

## Button states

The **Mic** button has two states, **Live** and **Muted**, each with its own label and color. Every
tap switches to the next one.

![The widget editor of the Mic button: Multi state with the states Live and Muted](../../../assets/guide/widget-editor-mic.png)

The **⋮** menu next to the list of states renames or deletes the selected state, and **Move up** and
**Move down** change its place in the list. Taps and the **Cycle Button State** action go through the states
in this order. Moving a state keeps its look and everything that refers to it.

With **State mapping**, the state follows a variable instead, for example Discord's **Self Muted**.
The button then shows the truth even when you mute in Discord itself.

Some actions know their own state, for example **Mute / Unmute** or OBS's scene actions. The action list
marks them, and each one gets a button to let it drive this button's states. When you add such an action,
the editor offers this right away. The action then decides which states exist, and you still style each of
them. If the button already has states of its own or a look you set, the editor asks whether to carry it over: pick, for each
new state the action provides, which of your previous states it should look like, or keep the look the action
provides. Only the look is copied. The **×** next to *Provided by* brings your own states back. Plugin actions that supply an icon work the same
way for the button's icon.
