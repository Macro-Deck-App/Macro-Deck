---
title: Scripts and automations
description: Reuse actions with scripts and run actions on a schedule or when something happens.
---

A **script** is a list of actions you use on several buttons. An **automation** runs actions by itself when
an event happens, without a button. Both are in the sidebar.

## Examples

### Switch to the Streaming profile every evening

1. Open **Automations** and create one named `Evening stream`.
2. Add the event **Schedule**, **Daily At**, `18:00`.
3. Add the action **Change Profile to** and pick **Streaming**.

![The automation Evening stream: the event Schedule - Daily At 18:00 runs Change Profile to Streaming](../../../assets/guide/automation.png)

### One "Go live" script for three buttons

Put the steps in a script, for example start the stream, switch to the **Live** scene and unmute the mic.
Then give each button the action **Run Script** with that script. Change the script once and every button
follows.

### Do something when OBS starts streaming

Create an automation with the OBS event **Streaming Started** and, for example, send a message to your
Discord with a [webhook](/guide/discord-webhooks/).

### React when a value changes

Use the event **Variable Changed** with a filter such as **Changed to** `true`, for example to switch the
folder when a game starts. See [Application variables](/guide/variables/#application-variables).

## How they work

- **Script:** actions you reuse, for example *Go live* used by three buttons.
  Any device signed in to Macro Deck can also list and run every script that does not run on a widget,
  with its own input values. Macro Deck Companion does this from Shortcuts or Siri on iOS.
- **Automation:** actions that run on an event without belonging to a widget, like **Evening stream** above.

Other events: a device connects, a variable changes, OBS reports **Streaming Started**, a song
starts playing.

## Move actions into a script

Right-click an action, for example a whole **If / Else** with everything inside it, and choose **Move to
script…**. Select several actions first to move them together. Type a name for a new script, or pick one of
your scripts to add the actions at its end; while you type, scripts with a similar name are listed so you
do not create the same script twice. The actions go into the script right away and a **Run Script** action
takes their place. Save the button, script or automation to keep that change there.

A new script made from a widget's actions, or from the actions of a script that runs on a widget, runs on a
widget too, so **This widget** still means the widget that ran it. One made from an automation's actions, or
from a script that does not run on a widget, does not, so other devices can list and run it. Moving into an
existing script leaves that setting as it is: when widget actions go into a script that does not run on a
widget, Macro Deck warns you first.

A **Break** only moves together with its loop, and the action that provides a widget's state or icon stays on
the widget. Values of the event that started the actions, and the inputs and variables of the script or
automation they come from, are not available in the script: Macro Deck warns you before you move such actions.

Scripts and automations can keep variables of their own, for example a counter only one script uses:
choose **Variables** in the editor's toolbar. A script that runs on a widget also sees that widget's
variables. See [Variables of a widget, script or automation](/guide/variables/#variables-of-a-widget-script-or-automation).

A field you fill by picking from a list, such as **Variable** in **Set Variable** or the scene and source of
an OBS action, can take its value from a variable or a script input instead: choose **Variable** next to the
field and pick one. A script with a text input then serves any number of buttons, each passing its own
name. Event triggers accept this too. The script that **Run Script** runs always stays a fixed choice.

A trigger runs one at a time. An event that arrives while its actions are still running waits, and they run
once more for it when they finish. If several arrive, only the newest one waits, so a flow on **OBS Scene
Changed** ends on the scene you switched to last, even when you skipped through others. A filter is checked
against that newest event only. This also means
that actions which change the variable their own **Variable Changed** trigger watches run once more for
that change; add a filter such as **Changed to** to skip it. A schedule whose actions outlast its interval
runs again right after them.

The word next to a filter's name says how it compares, *is* by default. Click it to pick another, such as
*is not*, *is empty* or, for text and names, *contains* and *starts with*: **Changed to** *starts with*
`Visual Studio` then runs for every window title that begins that way. Like conditions, *contains* and
*starts with* look at the saved text and match upper and lower case exactly. A filter you fill from a list,
such as a folder or a device, keeps to exact comparisons, because the list saves an internal id rather than
the name you see. The OBS scene is an exception: with *contains* or *starts with* you type the part of the
scene name to look for. A few filters that decide what Macro Deck watches, such as the clipboard pattern or a
folder's file filter, only offer exact comparisons too.

Several **Variable Changed** triggers of one widget or automation that react to the same variable run in
the order of its changes, one change after the other. A widget that turns a border on when a variable
becomes true and off when it becomes false therefore always ends on the latest value. A trigger whose
actions take long delays the others for that variable until it is done.

Automations and widgets can react to each other: one changes `x`, the other reacts and changes `y`, and the first
reacts again. Macro Deck stops such a chain after 32 steps and shows a notification. Chains that pass through a
template variable, a file variable, a widget's **On State Change** actions, a plugin or another program are not
counted. The count never decays, so a slow chain that keeps going, such as one with a long **Wait**, stops too.
