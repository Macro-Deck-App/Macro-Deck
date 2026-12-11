---
title: Voicemod
description: Change your Voicemod voice, play soundboard sounds with their picture and name on the button, and switch the voice changer, hear myself, background effects and microphone mute from Macro Deck.
---

The **Voicemod** integration switches your Voicemod voice, plays sounds from your Voicemod soundboards and
turns the voice changer, hear myself, background effects and microphone mute on or off. It is available on
Windows and macOS, where Voicemod runs. Macro Deck talks to Voicemod on the same computer through the
Voicemod Control API; nothing goes over the internet.

## Set up Voicemod

The Control API needs a key of your own. Voicemod gives it out for free:

1. Open the [Voicemod developer portal](https://www.voicemod.net/developers/) and request a Control API key.
   Voicemod sends it to you by email.
2. Start Voicemod on the computer that runs Macro Deck.
3. In Macro Deck, open **Integrations**, find **Voicemod** and start its setup.
4. Paste the key into **API key** and continue. Macro Deck checks the key with Voicemod and finishes the
   setup.

The setup only finishes while Voicemod is running, because Macro Deck has to check the key with it. If it
says **Voicemod is not running**, start Voicemod and try again. If it says Voicemod rejected the key, check
that you copied the whole key from the email.

Keep Voicemod running while you use it from Macro Deck. When you close Voicemod, Macro Deck reconnects on
its own after you start it again; you do not have to set it up again. If Voicemod later rejects the key,
Macro Deck stops trying and shows an issue under **Integrations**. Choose **Open setup** there and enter
the key again.

## Examples

### A voice changer button that shows whether it is on

1. Add an **Action Button** and give it the action **Voice Changer**.
2. Leave **Action** on **Toggle**.
3. Let the action drive the button's states when the editor offers it, see
   [Button states](/guide/actions/#button-states), and style the on and off state.

**Mute Microphone** and **Hear Myself** work the same way.

### Switch to one voice with one button

1. Add an **Action Button** with the action **Select Voice**.
2. Pick the voice under **Voice**.
3. Let the action drive the button's states. The button shows its active state while that voice is on,
   also when you switch voices in Voicemod.

The voice is only heard while the voice changer is on.

### A sound button with the sound's picture and name

1. Add an **Action Button** with the action **Play Sound** and pick the sound under **Sound**.
2. Click **Use this action to provide the button's icon** in the action's header to show the sound's picture.
3. Switch the button to **Multi state** and click **Use this action to provide the button's state** to show
   the sound's name.

Add one button with **Stop All Sounds** to silence every sound at once.

### Pick a random voice and show its name

1. Add an **Action Button** with the action **Random Voice**.
2. Set **Choose from** to **Favorite voices**.
3. Use the label `{{ vars.voicemod_current_voice }}`. The label shows the voice you got. See
   [Variables](/guide/variables/).

## Actions

| Action | What it does |
| --- | --- |
| Select Voice | Switches Voicemod to the voice you pick. While that voice is active, the button shows its active state |
| Random Voice | Switches to a random voice, chosen from all voices, your free, favorite or custom voices |
| Play Sound | Plays a sound you pick from your soundboards. The button can show the sound's picture and name |
| Stop All Sounds | Stops every soundboard sound that is playing |
| Voice Changer | Turns the voice changer on or off, or toggles it |
| Hear Myself | Turns hearing your own changed voice on or off, or toggles it |
| Background Effects | Turns the background effects of the current voice on or off, or toggles it |
| Mute Microphone | Mutes or unmutes your microphone in Voicemod, or toggles it |

A voice you select is only heard while the voice changer is on. Picking from all voices with **Random
Voice** needs Voicemod Pro.

A **Play Sound** button can take the sound's picture and name from Voicemod:

- For the picture, click the picture button in the action's header, **Use this action to provide the
  button's icon**. The button shows the picture the sound has in Voicemod. For a sound without a picture in
  Voicemod, the button keeps its own icon.
- For the name, switch the button to **Multi state** and click the lightning button in the action's header,
  **Use this action to provide the button's state**. The sound's name then becomes the button's label. A
  button in **Single state** keeps its own label.

You can still give the button your own icon or label instead.

The pickers show the voices and sounds Voicemod has right now. Disabled voices are left out. After you add a
sound in Voicemod, open the picker again to see it.

The voice changer, hear myself, background effects and mute buttons show whether the switch is on. **Turn
on** and **Turn off** do nothing when the switch already is in that state. Right after Voicemod starts, it
may not have said yet whether a switch is on; the action then fails with a message instead of guessing, so
press it again.

## Variables

| Variable | Shows |
| --- | --- |
| `voicemod_is_connected` | Whether Macro Deck reaches Voicemod right now |
| `voicemod_current_voice` | The name of the active voice |
| `voicemod_voice_changer` | Whether the voice changer is on |
| `voicemod_hear_myself` | Whether hear myself is on |
| `voicemod_background_effects` | Whether the background effects are on |
| `voicemod_microphone_muted` | Whether your microphone is muted in Voicemod |

## Limitations

- Voicemod must run on the same computer as Macro Deck.
- Macro Deck can only use what the Voicemod Control API offers. Changing Voicemod's settings or editing
  soundboards still happens in Voicemod.
