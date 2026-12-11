---
title: Keyboard and mouse
description: Press hotkeys, type text, run key sequences and click or move the mouse from a button.
---

The **Keyboard** and **Mouse** integrations act as if you typed or clicked yourself. Use them for app
shortcuts, text you type often, media keys and clicks at a fixed spot on the screen.

## What you need

- **Windows:** nothing extra. If the app you send keys to runs as administrator, Macro Deck has to run as
  administrator too. See
  [Keyboard actions do nothing in an app started as administrator](/guide/troubleshooting/#keyboard-actions-do-nothing-in-an-app-started-as-administrator).
- **macOS:** Accessibility permission. Macro Deck asks for it when it starts. Until you allow it, the
  **Keyboard** and **Mouse** integrations show **Accessibility permission required** on the
  **Integrations** page. Click **Grant permission**, or allow Macro Deck under System Settings > Privacy &
  Security > Accessibility, and restart Macro Deck if needed. Keyboard and mouse share this one permission.
- **Linux:** an X11 session, or XWayland on Wayland. See [Linux and Wayland](#linux-and-wayland).

## Examples

### Copy and paste with two buttons

1. Add **Press Key / Combination** (Keyboard) to the Short Press of a button.
2. In **Key Combination**, click **Record** and press Ctrl + C (Cmd + C on macOS).
3. Do the same on a second button with Ctrl + V (Cmd + V).

### Type your email signature

1. Add **Type Text** to a button.
2. Write the text in **Text**. Line breaks are typed as Enter.
3. To add a value that changes, insert a variable, for example `{{ vars.system_date }}`.

### Control music with media keys

1. Add **Press Key / Combination** to a button.
2. In **Key Combination**, switch to **Select** and pick **Play / Pause** from the **Media** group.
   **Next Track**, **Previous Track**, **Volume Up**, **Volume Down** and **Mute** are there too.

Media keys work on Windows and Linux. To change the volume on any system, use the volume actions of the
[System integration](/guide/system/) instead.

### Send a hotkey to one app, even when it is in the background

1. Add **Press Key / Combination** and record the hotkey.
2. In **Target Application (optional)**, pick the app from the running processes.
3. Under **Delivery**, choose how the key gets there:
   - **Only when the app is focused** skips the key while another app is in front.
   - **Focus the app, then send (works for games)** brings the app to the front first.
   - **Send in background (best-effort, not games)** sends it without switching. Some platforms cannot send
     modifier keys this way.

### Log in to a game with a key sequence

1. Add **Run Key Sequence** to a button.
2. In **Sequence**, click **Add Step** and build the steps in order: a **Text** step with your user name,
   a **Key Combination** step with Tab, a **Delay** step, and a **Key Combination** step with Enter.
3. Use **Repeat sequence** to run the whole sequence more than once.

### Click a spot on the screen

1. Add **Click** (Mouse) to a button.
2. Set **Position** to **At screen coordinates**.
3. Enter **X** and **Y** in desktop pixels. The widget editor toolbar shows where your pointer is right now,
   so move the pointer to the spot and note the numbers.
4. Under **Click Type**, choose **Single click**, **Double click** or **Triple click**.

## Actions

### Keyboard

| Action | What it does |
| --- | --- |
| **Press Key / Combination** | Presses a key or a combination such as Ctrl + C. **Repeat** presses it up to 10,000 times, with a **Delay Between Repeats**. |
| **Type Text** | Types the text in **Text**. Accepts variables. |
| **Run Key Sequence** | Runs steps in order: **Key Combination**, **Text**, **Delay**, **Hold Key (Down)** and **Release Key (Up)**. |
| **Hold Key (Down)** | Presses a key and keeps it down until **Release Key (Up)** runs. |
| **Release Key (Up)** | Releases a held key. Safe to run when nothing is held. |

**Press Key / Combination**, **Type Text**, **Run Key Sequence** and **Hold Key (Down)** can send to a
**Target Application (optional)**. Leave it empty to send to the window in front.

### Mouse

| Action | What it does |
| --- | --- |
| **Click** | Clicks a **Button**: **Left**, **Right**, **Middle (wheel)**, **Back (X1)** or **Forward (X2)**. Single, double or triple, at the pointer, at screen coordinates or at an offset. |
| **Move Cursor** | Moves the pointer **To screen coordinates** or **By an offset from the current position**. |
| **Drag** | Presses a button, moves to the **End** and releases it. **Drag Duration** is 250 ms by default, because many apps ignore an instant jump. |
| **Scroll** | Scrolls **Up**, **Down**, **Left** or **Right** by a number of **Notches**, 3 by default. Left and right need a mouse or trackpad with wheel tilt. |
| **Hold Mouse Button** | Presses a button and keeps it down. |
| **Release Mouse Button** | Releases a held button. |
| **Release All Mouse Buttons** | Releases every button Macro Deck holds. Put it on a button in case a hold or drag gets stuck. |

The system's left-handed setting still applies to the mouse buttons.

## Linux and Wayland

On Linux, Macro Deck sends keys and clicks through X11. On a Wayland desktop it uses XWayland:

- Apps that run through XWayland get keys and text. Native Wayland apps may not, and keyboard actions with a
  **Target Application (optional)** cannot find them. The **Keyboard** integration shows **Keyboard input
  is limited on Wayland**.
- Clicking, dragging and scrolling work, but the compositor may ignore moves to fixed coordinates. The
  **Mouse** integration shows **Mouse positioning may be unreliable**.

To avoid these limits, log in to an X11 session if your desktop offers one.

## Troubleshooting

- Keys do nothing in one app on Windows: see
  [Keyboard actions do nothing in an app started as administrator](/guide/troubleshooting/#keyboard-actions-do-nothing-in-an-app-started-as-administrator).
- Keys do not reach an app on Linux: see
  [Keyboard actions or Automatic activation do not reach an app on Wayland](/guide/troubleshooting/#keyboard-actions-or-automatic-activation-do-not-reach-an-app-on-wayland).
- Keyboard and mouse stopped working on Linux: see
  [Keyboard and mouse stop working after the X server restarts](/guide/troubleshooting/#keyboard-and-mouse-stop-working-after-the-x-server-restarts).
- A key or mouse button stays pressed: run **Release Key (Up)** or **Release All Mouse Buttons**.
