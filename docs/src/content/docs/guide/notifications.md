---
title: Notifications and questions
description: Show messages on your screens and ask a question before an action goes on.
---

Macro Deck shows short messages and dialogs on every screen that shows your deck, and keeps a list of what
happened in the desktop app. Your own flows can do that too.

## Examples

### Confirm before shutting down

1. Add **Ask a question** with **Question type** **Yes or no** and an **Answer variable**, for example `confirm`.
2. Add **If / Else** on `confirm` is `true` and put the shutdown action inside.

### Pick an OBS scene from a list

**Ask a question** with **Choose from a list**, one scene per line under **Choices**, and use the answer in
the scene field of the OBS action.

### Tell everyone the stream starts in five minutes

**Show Macro Deck notification** with a **Title**, a **Message** and **Show as** short message.

## How notifications work

Macro Deck tells you about things that need your attention in three ways.

- **Short messages** appear for a few seconds on top of the screen and go away on their own. Up to three show at
  once, the rest wait their turn.
- **Dialogs** wait until somebody answers. They can carry buttons and, when an integration needs more from you,
  a small form. Whatever you press on one screen closes the dialog on every other screen too, and the
  integration gets your answer once.
- **The notifications list** in the desktop app keeps what happened: login problems, available updates,
  results of imports and whatever integrations report. Entries that wait for you, such as an update ready to
  install or a plugin asking for access, are listed first under **Requires attention**. Entries you have not
  looked at carry a dot: click it to mark that entry as read. **Mark all as read** and **Clear all** are in the
  **⋮** menu at the top of the list. Closing a short message or a dialog never removes its entry from the list,
  and removing an entry never closes a message that is still showing.

Short messages and dialogs appear in the desktop app, in the web client and in the Companion app. A screen that
connects while a dialog is open shows it right away. Each message says where it comes from: Macro Deck itself,
a built-in integration or a plugin, with its name.

### Show a notification from a button

The action **Show Macro Deck notification** (System integration) puts a message on your screens whenever a
button, automation or flow runs it.

| Setting | What it does |
| --- | --- |
| **Title** and **Message** | The text. Both accept [template variables](/guide/variables/#template-variables). |
| **Severity** | Info, Success, Warning or Error. It sets the color and icon. |
| **Show as** | Short message, dialog, or neither, each optionally also in the notifications list. |
| **Timeout** | How long a short message stays. Leave it empty for the default of six seconds. A dialog without a timeout has an **OK** button. |

This is different from **Send Notification**, which shows a notification of your operating system instead
of one inside Macro Deck.

### Ask a question in a flow

The action **Ask a question** (System integration) pauses the flow, shows a dialog and goes on with the
answer, for example to confirm before shutting down, to pick an OBS scene or to type a stream title.

| Setting | What it does |
| --- | --- |
| **Question type** | **Yes or no**, **Choose from a list** or **Enter text**. |
| **Question** and **Message** | The dialog's text. Both accept [template variables](/guide/variables/#template-variables). |
| **Choices** | For a list: one choice per line, or a JSON array. Insert a variable, for example `{{ vars.scenes }}`, to take the list from it. At most 50 choices of up to 100 characters each. |
| **Placeholder** and **Default text** | For text: what the empty field shows, and the text it starts with. An answer can be up to 1000 characters long. |
| **Ask on** | **The device that pressed the widget**, **A chosen device** or **Every connected client**. |
| **Timeout** | How long the question waits, at most 9 minutes. The dialog says when it closes. |
| **Answer variable** | Gets `true` or `false`, the chosen item or the text. |
| **Index variable** | For a list: the position of the chosen item, starting at `0`. |
| **Outcome variable** | How the question ended, see below. |

Each of the three variable fields has a **+** button that creates the variable right there, see [Variables](/guide/variables/).

The first screen that answers wins, and the dialog closes everywhere else. The outcome variable gets one of
these values, so an **If / Else** after the question can react to it:

| Value | When |
| --- | --- |
| `answered` | Somebody answered. |
| `cancelled` | Somebody pressed **Cancel** or closed the dialog. |
| `timedOut` | Nobody answered in time. |
| `noClient` | No screen could show the question, so it was not asked. |

Without an answer the answer variable gets `false` for a yes or no question and an empty text otherwise, and
the index variable gets `-1`, so an earlier answer is never used by mistake.

- **No screen to ask:** a hardware deck cannot show dialogs, and an automation or a flow started by an AI
  client has no pressing device. With **The device that pressed the widget**, both end as `noClient` right
  away. Choose **A chosen device** or **Every connected client** for those.
- **The desktop app:** a question asked from a widget pressed in the desktop app appears in the desktop app
  and in every web client signed in as administrator.
- **Stopping the flow:** every flow stops after 10 minutes in total, counting the steps before the question
  too, and a flow you stop yourself stops right away. Either way the dialog closes and the steps after the
  question do not run.
- **Trying it out:** running the flow from the flow editor stops it after 2 minutes, and running the action
  on its own, also from an AI client, after 30 seconds. Keep the timeout below that while you test, or press
  the widget, which gets the full 10 minutes.
- **The answer is typed by a person:** Macro Deck stores it exactly as entered and never runs it as a
  template. Check it before you pass it on, for example to **Run Command**.
