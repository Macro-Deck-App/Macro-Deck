---
title: Button icons
description: Let an action own an action button's rendered icon with IIconProviderActionDefinition - album art, avatars, weather imagery - by version, reference or bytes.
---

An icon-provider action supplies the image an action button currently shows, such as album artwork, an
avatar or a weather symbol. It overrides the button's configured icon while it answers, and hands it
back when it doesn't.

## Quick start

```csharp
using MacroDeck.Sdk.Actions;

internal sealed class NowPlayingAction(PlayerClient player) : IActionDefinition, IIconProviderActionDefinition
{
	public string Id => "now-playing";

	public Task<ActionIconSnapshot?> GetActionIconAsync(
		IReadOnlyDictionary<string, object?> parameters,
		CancellationToken cancellationToken)
	{
		var artwork = player.CurrentArtwork; // already held - never fetch here
		ActionIconSnapshot? snapshot = !player.IsConnected ? null
			: artwork is null ? new ActionIconSnapshot { NoIcon = true }
			: new ActionIconSnapshot { Version = artwork.TrackId, MediaType = artwork.MediaType };

		return Task.FromResult(snapshot);
	}

	public Task<ActionIconContent?> GetActionIconContentAsync(
		IReadOnlyDictionary<string, object?> parameters,
		string version,
		CancellationToken cancellationToken)
	{
		var artwork = player.CurrentArtwork;
		return Task.FromResult(artwork?.TrackId == version
			? new ActionIconContent(artwork.Bytes, artwork.MediaType)
			: null);
	}

	// Name, Description, Parameters and CreateExecutor omitted - see Actions.
}
```

A button running **Now playing** shows the current track's cover. Bytes are fetched once per track, and
the button's own icon comes back when the player is disconnected.

Things to know:

- **Three answers.** `null` means "I can't answer", and the button's configured icon is shown. `NoIcon`
  means "deliberately blank". A `Version` means "this image".
- **Bytes follow `Version`.** The host calls `GetActionIconContentAsync` only when `Version` changes, which
  keeps polling cheap.
- **Render-time only.** The button's configured icon is never rewritten, and it reappears the moment the
  provider is removed or disabled.
- **Independent of states.** It is free-standing (it does not extend `IActionDefinition`) and separate
  from [`IStateProviderActionDefinition`](/features/button-states/). Enabling one never enables the
  other.

## Choosing an answer

```csharp
// Can't answer right now - the widget shows its configured icon.
return Task.FromResult<ActionIconSnapshot?>(null);

// Working, and deliberately showing nothing.
return Task.FromResult<ActionIconSnapshot?>(new ActionIconSnapshot { NoIcon = true });

// An icon the host already has - no bytes needed.
return Task.FromResult<ActionIconSnapshot?>(new ActionIconSnapshot
{
	Version = condition,
	Reference = ActionIconReference.IconPack(WeatherIcons.For(condition))
});

// Your own bytes - fetched through GetActionIconContentAsync when Version changes.
return Task.FromResult<ActionIconSnapshot?>(new ActionIconSnapshot { Version = avatarHash, MediaType = "image/png" });
```

| `ActionIconSnapshot` | |
| --- | --- |
| `Version` | Stable identity of the image. The host refetches bytes only when it changes. Empty with `NoIcon`. |
| `Reference` | A host-resolvable icon: `ActionIconReference.IconPack(id)` or `ActionIconReference.PluginIcon(key, name)`. Opaque, and **never a URL** - the host never fetches one on a provider's say-so. |
| `MediaType` | Media type of the bytes, when there is no `Reference`. |
| `NoIcon` | Render nothing. |

`GetActionIconContentAsync` returns the bytes for the `version` asked for. Return `null` when that version
has already moved on, and the host keeps the image it already holds rather than blanking the button. It
is never called for a snapshot with a `Reference` or `NoIcon`. The default implementation returns `null`,
so a reference-only provider does not override it.

## Your own bundled icons

A plugin that [bundles icon packs](/reference/manifest/) can point at one of its own icons by the pack's
key and the icon's name, with no bytes and no pack id:

```csharp
return Task.FromResult<ActionIconSnapshot?>(new ActionIconSnapshot
{
	Version = "spotify",
	Reference = ActionIconReference.PluginIcon("logos", "spotify")
});
```

- **Your packs only.** The host resolves the reference against the calling plugin's own bundled packs, so
  the same key and name from another plugin never reaches yours, and yours never reaches theirs.
- **Unknown means no icon.** A key or name your packs do not hold renders no icon, the same as an unknown
  icon-pack id. `PluginIcon` itself throws `ArgumentException` for a key that is not a valid pack key
  (lowercase letters, digits and inner hyphens) and for a blank name or one containing `/`.
- **Older hosts.** A host that predates bundled icon packs does not know the `plugin-icon` reference type
  and renders no icon.
- **Updates keep it.** Replacing a pack in an update keeps its icons by name, so the reference goes on
  resolving to the new artwork.

## Reading the icon

The rules match [reading state](/features/button-states/#reading-state):

- **Answer for the configured instance**, from `parameters`. The same action on several buttons answers
  for each separately. The user adopts at most one instance as a button's icon provider, from the
  control the button editor shows on each such action or from the offer when one is added, and the host
  resolves it once per button - you own the icon currently rendered, not one icon per
  state.
- **Tolerate a half-filled draft.** It is called once per settled editor draft while the user configures
  the action, so a missing value must not throw.
- **Side-effect free.** Answer from state you already hold, honour the token, never connect or
  authenticate, and never route through `IActionExecutor`.

`IconPollInterval` (default five seconds) is a request, clamped like `StatePollInterval`, and the host
reads less often while nothing displays the button.

## Pushing a change

```csharp
public async Task InitializeAsync(IIntegrationContext context)
{
	_player.TrackChanged += async (_, _) => await context.Widgets.InvalidateIconAsync("now-playing");
	// ...
}
```

`InvalidateIconAsync` makes every button following that action re-read its icon now, instead of at the
next poll. Pass the action's **declared local id**, not a configured instance: the host qualifies it with
your integration, so you can only invalidate your own actions. It is a hint - the host still compares
`Version` before refetching. It does not replace polling, and against a host that predates it the call
does nothing.

## When the provider can't answer

A `null` snapshot, a timeout, an exception, or a missing or disabled block or integration all fall back to
the button's own configured icon. This is the opposite of a state provider, which holds its last state. An
icon has a meaningful default to return to, so a button never shows a stale image.

The **Set Icon** action fails on a button with an assigned icon provider, the same way it fails on a
state-controlled one. This holds even when the provider can't answer right now. In a patch that changes
several properties, only the icon is dropped and the rest still applies.

## Colouring the icon

An action button can draw its icon in one colour: every pixel takes the colour and keeps its own
transparency, so a white icon on a transparent background turns into an icon of that colour. The user sets
it in the button editor, and a flow sets it with the **Set Icon Color** action.

```csharp
await context.Widgets.ApplyAsync(new WidgetAppearanceRequest
{
	WidgetId = widgetId,
	Patch = new WidgetAppearancePatch { IconColor = "#ef4444" },
});
```

`IconColor` takes `#rrggbb`. To return the icon to its own colours, send
`ClearProperties = [WidgetAppearanceProperty.IconColor]` or an empty string. In state mode the colour
belongs to the targeted state, like the icon itself.

- Artwork from an icon provider is never tinted. On a button with a provider the call still succeeds and
  stores the colour, but nothing visible changes until the button falls back to its own icon.
- A host that predates `IconColor` ignores the field, so a patch that changes only the icon colour makes
  `ApplyAsync` return `false` there. `WidgetTargetInfo.AppearanceProperties` lists `IconColor` for a
  button on a host that supports it.
- A plugin's widget type can take the colour too. It lists `IconColor` in its
  [standard appearance](/ui/views/widget-types/#standard-appearance) and draws the stored `iconColor` itself.

## Choosing the icon's appearance

An icon can have [appearances](/guide/icons/#icon-appearances), such as a dark or a static version, and
Macro Deck normally picks the one that fits the screen. A button or slider can be pinned to one of them
instead. The user picks it under **Icon appearance** in the editor, and a flow sets it with the **Set Icon
Appearance** action.

```csharp
await context.Widgets.ApplyAsync(new WidgetAppearanceRequest
{
	WidgetId = widgetId,
	Patch = new WidgetAppearancePatch { IconAppearance = "colorScheme=dark;motion=static" },
});
```

`IconAppearance` takes an appearance key, its traits joined by `;`, or `default` for the icon's own image.
A custom appearance a user named, such as Outlined, has the key `variant=outlined`.
To return to automatic selection, send `ClearProperties = [WidgetAppearanceProperty.IconAppearance]` or an
empty string. In state mode the pin belongs to the icon of the targeted state, like the icon itself.

- The pin belongs to the icon, so it needs one: on a widget without an icon the call changes nothing, and
  **Set Icon** with a different icon drops the pin.
- A key that is not a valid appearance key is rejected and `ApplyAsync` returns `false`. A valid key the
  icon has no appearance for is kept, and the icon is shown as if it were not pinned.
- Like **Set Icon**, the call changes nothing on a button with an assigned icon provider, and the action
  fails there.
- A host that predates `IconAppearance` ignores the field, so a patch that changes only the appearance makes
  `ApplyAsync` return `false` there. `WidgetTargetInfo.AppearanceProperties` lists `IconAppearance` for a
  button or slider on a host that supports it.

## A second icon

An action button can show a second icon, in front of the first one or behind it, with its own framing
(fit, zoom, position, opacity) and its own colour. Users use it for badges, status overlays and frames. The
user sets it in the button editor, and a flow sets it with the **Set Icon**, **Set Icon Display**, **Set
Icon Color** and **Set Icon Appearance** actions, whose **Which icon** choice picks the first or the second
icon.

```csharp
await context.Widgets.ApplyAsync(new WidgetAppearanceRequest
{
	WidgetId = widgetId,
	Patch = new WidgetAppearancePatch
	{
		SecondaryIconId = badgeIconId,
		SecondaryIconZoom = 40,
		SecondaryIconOffsetX = 30,
		SecondaryIconOffsetY = -30,
		SecondaryIconPlacement = "front",
	},
});
```

The `SecondaryIcon` properties mean what their `Icon` counterparts mean, for the second icon alone.
`SecondaryIconPlacement` takes `front` or `behind`; a value the host does not know is stored as `front`. To
remove the second icon send an empty `SecondaryIconId` or clear `WidgetAppearanceProperty.SecondaryIcon`.
`SecondaryIconAppearance` pins an appearance of the second icon with the keys and rules of
`IconAppearance`. Clearing `SecondaryIconDisplay` returns its framing and its layer to the defaults,
clearing `SecondaryIconColor` returns it to its own colours, and clearing `SecondaryIconAppearance` returns
it to automatic selection.

- The second icon follows the first icon's state rule: in state mode each state has its own, and a state
  without one shows none, whatever the button itself stores.
- An icon provider owns only the first icon. A button with a provider still shows its own second icon, and
  the icon actions set to the second icon work on it.
- Only an action button has a second icon. Every other widget type, a plugin's included, drops the
  properties, and `WidgetTargetInfo.AppearanceProperties` lists `SecondaryIcon`, `SecondaryIconDisplay`,
  `SecondaryIconColor` and `SecondaryIconAppearance` only for a button on a host that supports them.
- A host that predates the second icon ignores the fields, so a patch that changes only the second icon
  makes `ApplyAsync` return `false` there.
- A device provider receives the second icon as `DeviceSurfaceAppearance.SecondaryIconId` and its sibling
  fields; see [Devices](/features/devices/).

## Over the plugin protocol

| Operation | SDK member |
| --- | --- |
| `icon` | `GetActionIconAsync` |
| `icon.content` | `GetActionIconContentAsync` |

Test both with `PluginTestHarness.Actions.GetActionIconAsync(localId, parameters)` and
`GetActionIconContentAsync(localId, version, parameters)`.

## See also

- [Actions](/features/actions/) and [Button states](/features/button-states/)
- [Capability parity: the icon-poll window](/reference/capability-parity/#the-icon-poll-window)
- [Devices: fetching a provider-controlled icon](/features/devices/#fetching-a-provider-controlled-icon)
