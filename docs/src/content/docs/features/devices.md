---
title: Device providers
description: Bring hardware or a custom client into Macro Deck with IDeviceProvider - register devices, report presence, render the deck and send presses back.
---

A device provider brings hardware or a custom client into Macro Deck: a control surface, a macro pad, an
ESP32 panel. You discover devices and register them; Macro Deck owns everything else about them -
persistence, global ids, naming, startup profiles and the **Devices** page the user sees.

## Quick start

```csharp
using MacroDeck.Sdk;
using MacroDeck.Sdk.Devices;

public sealed class MacroPadIntegration(IPadWatcher watcher) : IPluginIntegration, IDeviceProvider
{
	private readonly IPadWatcher _watcher = watcher;

	public string ProviderName => "Macro Pad";

	public async Task InitializeAsync(IDeviceProviderContext context, CancellationToken cancellationToken = default)
	{
		foreach (var pad in _watcher.ConnectedPads())
		{
			await context.RegisterDeviceAsync(Describe(pad), cancellationToken);
		}

		_watcher.Attached += (_, pad) => _ = context.RegisterDeviceAsync(Describe(pad));
		_watcher.Detached += (_, pad) => _ = context.SetDevicePresenceAsync(pad.SerialNumber, DevicePresence.Offline);
		_watcher.Start();
	}

	public Task ShutdownAsync(CancellationToken cancellationToken = default) => _watcher.StopAsync();

	private static DeviceDescriptor Describe(Pad pad)
		=> new(pad.SerialNumber,
			pad.ProductName,
			Model: pad.ProductName,
			Manufacturer: "Example",
			LayoutReference: "com.example.macropad::pad-3x2",
			Capabilities: new DeviceCapabilities { KeyCount = 6, SupportsImages = true });

	// IPluginIntegration members omitted.
}
```

Every connected pad now shows up on Macro Deck's **Devices** page, where the user can name it and change
its startup profile. Unplugging it takes it offline; plugging it back in is the same device.

Things to know:

- **`DeviceDescriptor.Id` is the device's identity.** Derive it from something the hardware carries (a
  serial number), never from an enumeration index or a connection handle.
- **Every later call takes that provider-local id** - `SetDevicePresenceAsync`, `UpdateDeviceAsync`,
  `UnregisterDeviceAsync`. The host's global id comes back in `DeviceRegistration.DeviceId`.
- **Order is fixed.** The host calls `IDeviceProvider.InitializeAsync` after the integration's own
  `InitializeAsync` (in a plugin, also after its `ILayoutProvider`), and `IDeviceProvider.ShutdownAsync`
  before the integration stops.
- **Registration only is complete.** Rendering a deck on the hardware is opt-in - see
  [Rendering a session](#receiving-and-rendering-a-session).

## Registering a device

| `IDeviceProviderContext` member | What it does |
| --- | --- |
| `RegisterDeviceAsync` | Offers a device, or re-registers a known provider-local id as the same device. Returns `DeviceRegistration(DeviceId, ProviderDeviceId)`. Throws `ArgumentException` for an empty id or name. |
| `UpdateDeviceAsync` | Refreshes a registered device's metadata. Unknown devices are ignored. |
| `SetDevicePresenceAsync` | Reports whether a device is reachable right now. |
| `UnregisterDeviceAsync` | Withdraws a device from this session. The device is retained. |

| `DeviceDescriptor` parameter | Meaning |
| --- | --- |
| `Id` | Stable provider-local id. Non-empty, unique within your provider. |
| `Name` | Proposed name. A name the user has set wins. |
| `Model`, `Manufacturer` | Shown on the **Devices** page. |
| `LayoutReference` | The layout the device uses - see [Capabilities and layouts](#capabilities-and-layouts). |
| `Capabilities` | `DeviceCapabilities`: `KeyCount`, `DialCount`, `DisplayCount`, `SupportsImages`, `SupportsText`, plus an `Extra` map for hardware-specific facts. |
| `Presence` | `Online` (default), `Offline` or `Unknown` at registration. |
| `Metadata` | Provider-defined, opaque to the host. |
| `Kind` | Optional `DeviceKind`: `Desktop`, `Tablet`, `Phone`, `Deck` (a Stream Deck, macro pad or pedal) or `Unknown`. Macro Deck picks a matching built-in icon and groups the device with its kind when sorting the **Devices** page. |
| `Icon` | Optional `DeviceIcon`: your own picture of the device, shown on the **Devices** page. |

Set `Kind` and `Icon` as properties, so a descriptor built the old way compiles and behaves as before:

```csharp
await devices.RegisterDeviceAsync(
	Describe(pad) with
	{
		Kind = DeviceKind.Deck,
		Icon = new DeviceIcon { ContentType = DeviceIcon.Png, Data = padPng }
	},
	cancellationToken);
```

- **The descriptor is the full truth.** Like `Model` and `Manufacturer`, `Kind` and `Icon` are replaced on every
`RegisterDeviceAsync` and `UpdateDeviceAsync`. A descriptor without an icon removes the icon Macro Deck holds,
and one without a `Kind` shows the device as `Unknown`, so keep setting both on every refresh.
- **Icon limits.** `image/png`, `image/webp` or `image/jpeg`, at most `DeviceIcon.MaxBytes` (16 KiB). Check
`DeviceIcon.IsValid`. An icon outside that is ignored with a log entry; the rest of the descriptor still
applies and the device shows the icon of its `Kind`. SVG is not accepted.
- **Many devices.** The devices in one `describe` or `devices` reply may carry icons up to
128 KiB together; icons beyond that are left out of that reply. A single
`RegisterDeviceAsync` or `UpdateDeviceAsync` carries its own icon, so register devices individually when you
list many with different icons.
- **Older hosts** ignore both properties and show the generic icon; older plugins set neither and keep that.

The context is safe to keep until `ShutdownAsync` returns. The contract is transport- and vendor-agnostic;
no host-internal service crosses the plugin boundary.

## Presence and reconnects

```text
Provider starts   -> registers SERIAL-1        -> host mints a device, or finds the existing one
Hardware away     -> presence Offline, or unregister
Hardware returns  -> registers SERIAL-1 again  -> same device: same global id, name, startup profile
Host restarts     -> registers SERIAL-1 again  -> still the same device
```

Macro Deck resolves `(your plugin id, Id)` to exactly one device. Re-registering keeps its global id, the
user's name and its startup profile; the descriptor refreshes the rest.

**A new device starts with a profile.** The first time a device is registered, the host gives it a
startup profile, so the first surface a rendering provider receives is a deck rather than an empty one:

- When its layout has exactly one grid region, the host creates a profile named after the device with
  that grid's rows and columns, adds a few 1x1 built-in example widgets (a clock, a stopwatch and a
  labelled button) and assigns it. The device's layout then locks that profile's grid.
- When the device has no `LayoutReference`, or its layout has no single grid region, the host assigns the
  user's first profile instead.
- When `LayoutReference` names a layout that is not registered yet, the host waits and decides once that
  layout is registered.

This happens once per device. Re-registering, a restart or a reconnect never creates another profile, and
a device whose profile the user later changes, unassigns or deletes keeps that choice. A device the user
deletes on the **Devices** page is new when it registers again. Devices registered before this behaviour
existed get no starter profile. Nothing is needed from the provider for any of this.

**A device without a usable profile shows the first one.** When a device has no profile assigned, or its
assigned profile was deleted or is not available (for example a virtual profile whose integration is
stopped), the host renders the user's first profile, the same one a browser deck opens. The assignment
itself stays empty or unchanged, and no profile is created. Once the assigned profile is available again,
or the user assigns one, the device switches to it. Only when the user has no profile at all does the
device get a surface without a profile.

**Nothing you do deletes a device.** Unregistering takes it offline and stops offering it; the device stays
so a reconnect is a reuse, not a new row. The same happens when your integration stops or your plugin's
session drops, so you do not have to unregister everything on the way out. Deleting a device for good is
the user's decision: on the **Devices** page, or by uninstalling your plugin with its stored data deleted, which
removes every device it registered together with its profile assignment. An uninstall that keeps the data
keeps the devices, so a reinstall that registers the same ids finds them again.

A provider-registered device never signs in: it holds no credential or session, sign-out is not offered,
and its presence is whatever you last reported.

Implement `GetDevices()` to return what you currently offer; the host reads it to recover its view after a
reconnect without waiting for discovery. The default returns an empty list.

## Capabilities and layouts

```csharp
var layout = await layouts.RegisterLayoutAsync(PadLayout, cancellationToken);   // ILayoutProviderContext
await devices.RegisterDeviceAsync(Describe(pad) with { LayoutReference = layout.LayoutId }, cancellationToken);
```

`LayoutReference` is an **opaque string**: the host stores it and hands it back unparsed. Use the qualified
id (`your.plugin.id::layout-name`) that a [layout provider's](/features/layouts/) `RegisterLayoutAsync`
returns. The layout may belong to another plugin. An unresolvable reference is never an error: the device
registers, and its profile stays unconstrained until a layout with that id is registered.

Keep `DeviceCapabilities` to facts a consumer can act on generically; geometry and rendering ability belong
in the layout.

## Receiving and rendering a session

```csharp
private readonly ConcurrentDictionary<string, long> _lastRevisions = new(StringComparer.Ordinal);

public Task OnSessionOpenedAsync(IDeviceSession session, CancellationToken cancellationToken = default)
{
	_lastRevisions.TryRemove(session.ProviderDeviceId, out _);
	session.SurfaceChanged += (_, e) => Render(session.ProviderDeviceId, e.Surface);
	session.Closed += (_, e) => StopRendering(session.ProviderDeviceId);

	Render(session.ProviderDeviceId, session.CurrentSurface);
	return Task.CompletedTask;
}

private void Render(string serial, DeviceSurface surface)
{
	if (surface.Revision <= _lastRevisions.GetValueOrDefault(serial))
	{
		return;
	}

	_lastRevisions[serial] = surface.Revision;
	_watcher.Pad(serial).Clear(surface.Layout.Rows, surface.Layout.Columns, surface.Layout.BackgroundColor);

	foreach (var widget in surface.Widgets)
	{
		_watcher.Pad(serial).DrawKey(widget.PositionX, widget.PositionY, widget.Appearance?.Label,
			widget.Appearance?.BackgroundColor);
	}
}
```

The host calls `OnSessionOpenedAsync` once per registered device. Leave it at its default no-op and the
device stays registration-only forever. The host never waits for it while handling one of your own calls,
so the handler can call back into the host (icons, key images) before it returns.

- **Every surface is a complete snapshot** - profile, folder, effective layout, every widget - never a diff.
  There is no separate "initial" event: the host's first push arrives through `SurfaceChanged` after
  `OnSessionOpenedAsync` returns, and only while the device is online. Until then `CurrentSurface` is the
  placeholder `DeviceSurface.Empty`, with no widgets and revision 0.
- **`Revision` starts at 1 with the first push and increases within this session only.** The placeholder's 0
  is below every pushed surface, so rendering `CurrentSurface` at open never makes you drop the first real
  one. A reconnect opens a fresh session with a new sequence and a full snapshot, so start your last applied
  revision over for each session, as the example does. Drop any surface whose revision is not strictly
  greater than the last one you applied - it is your only out-of-order signal. Never persist a revision.
  SDK packages up to 3.1.0-beta.3 give the placeholder revision 1, the same as the first push: on those,
  start the drop rule at 0 instead of at the surface you read in `OnSessionOpenedAsync`.
- **`Layout` is already resolved:** rows, columns, spacing and border radius come from the folder, then its
  ancestors, then the profile defaults; the background is the folder's own or the profile default.
- **No reflow, clipping or validation.** A 3x2 device given a 5x3 profile gets the full 5x3 grid, positions
  included; paging, scrolling or cropping is yours. `Layout.LayoutReference` echoes your declared reference
  byte for byte.
- **`Widgets`** holds every widget in the folder plus any foreign pinned widget whose scope reaches it, each
  once. Labels are already resolved and localized - render them as-is.
- **An Action Button can carry up to three more labels.** `Appearance.Label` is its primary label and
  `Appearance.ExtraLabels` holds the others in drawing order, each a `DeviceSurfaceLabel` with its own
  resolved `Text`, `Color`, `FontSize` and position `X`/`Y`. `Appearance.LabelX`/`LabelY` carry the
  primary label's position once the widget stores one, which is the case after any save in the editor,
  and are null for a widget that only stores an alignment.
  - A position is a percentage of the button's content box: `0` is flush left or top, `50` centered,
    `100` flush right or bottom. At `X = 25` a quarter of the free space is left of the label, so a label
    never leaves the box.
  - For the primary label, `TextAlign` and `LabelPosition` always name the third of the box the position
    falls in (`left`, `center`, `right` and `top`, `center`, `bottom`), so a provider that draws it at nine
    places only can keep using them. An extra label carries `X`/`Y` alone.
  - The list is empty for every other widget and for a button without extra labels. A provider built
    against an SDK that predates these members never sees them and draws the primary label at
    `TextAlign`/`LabelPosition`, as before; nothing else about the surface changes.
- **A widget with a transparent background arrives without one.** When the user makes a widget's
  background transparent, its `Appearance.BackgroundColor` is null, the same as a widget with no colour of
  its own: draw the folder background behind that key, or your own default where there is none.
  `Layout.BackgroundColor` carries the folder background as the user stored it, which can be a CSS colour
  such as `rgb(...)` or the literal `transparent` rather than `#rrggbb`.
- **Two kinds of colour arrive flattened to an opaque `#rrggbb`:** one that follows a
  [Color variable](/features/variables/#color-variables), resolved to its current value, and one stored as
  translucent, such as `rgba(...)` or `#rrggbbaa` below full opacity, with the alpha dropped. This applies to the layout and widget
  colours alike, and the surface is rebuilt when a referenced variable changes. Every other colour arrives
  exactly as stored.

## Reporting interactions

```csharp
var result = await session.SendInteractionAsync(new DeviceInteraction
{
	Kind = DeviceInteractionKind.Press,
	Target = new DeviceInteractionTarget { WidgetId = widget.Id },
	SurfaceRevision = session.CurrentSurface.Revision
});

if (result.ReasonCode == DeviceSessionReasons.WidgetNotOnSurface)
{
	Render(session.ProviderDeviceId, session.CurrentSurface);
}
```

The host resolves the widget and runs its actions; a provider never sees or executes a flow. A press only
navigates *that* device: a folder change applies to the pressing session, and other devices on the same
profile keep what they show. `SurfaceRevision` lets the host discard a press aimed at a superseded surface.

The widget id must come from the surface you are rendering. A refusal is normal - nothing ran, the session
stays open, the next press works:

| Result | Meaning |
| --- | --- |
| `Accepted` | The host took it. For a `ShortPress` or `LongPress` on a tile a plugin or integration serves, or on a Slider, and for every `Analog`, it can mean *queued*: see below. On a Slider it does not mean a value was written. |
| `Rejected` + `WidgetNotOnSurface` | The press raced a surface push. Re-render the newest surface. |
| `Rejected` + `HostLocked` | The host is locked and runs nothing until unlocked. |
| `Rejected` + `TriggerFailed` | The widget was edited or deleted between push and press. |
| `Rejected` + `SessionNotFound` | The host no longer holds the session; `Closed` follows. |
| `NotSupported` | A contract kind with no widget model yet, or an `Analog` without a usable `Value` or aimed at a widget that cannot take one. |

Only `Press`, `Release`, `ShortPress`, `LongPress` and, on a slider, [`Analog`](#dragging-a-slider) execute
today; every other `DeviceInteractionKind` is answered `NotSupported`.

| You send | The host fires |
| --- | --- |
| `Press` | `onTouchStart` immediately, and starts a 600 ms timer. |
| (timer elapses while held) | `onLongPress`. |
| `Release` | `onTouchEnd`, plus `onShortPress` if the long press had not fired. |
| `ShortPress` / `LongPress` | That trigger directly - no synthesis. |

A built-in widget with a Double Tap action changes the `Release` row. The `onShortPress` is held for 400 ms. A second
`Press` in that window that is released before the long press runs `onDoublePress` after its `onTouchEnd`,
and neither tap runs `onShortPress`. If that second press becomes a long press, the held `onShortPress` runs
first, right before `onLongPress`. Navigation, the device going offline and the session closing drop a held
`onShortPress`. Double taps come only from `Press`/`Release` pairs: an explicit `ShortPress` always runs at
once and keeps its verdict, so hardware that reports whole presses never produces `onDoublePress`. A widget
whose only press action is a Double Tap advertises `Press` and `Release` only.

The built-in Countdown and Stopwatch widgets always advertise `Press`, `Release`, `ShortPress` and
`LongPress`, flows or not: a short press starts, pauses, resumes or dismisses the timer and a long press
resets it, and each change runs the widget's own timer flows. Their surface carries the label and colours
only, not the running time.

A widget whose type declares a
[default Short Press action](/ui/views/widget-types/#a-default-short-press-action) advertises `Press`,
`Release`, `ShortPress` and `LongPress` without any flow, and a short press runs that default unless the
user gave the widget a Short Press action of their own. The built-in Weather widget is the exception: its
default opens a dialog, which a hardware deck cannot show, so that default is neither advertised nor run.

A tile that a plugin or integration serves, rather than a built-in one, answers a press from its own UI tree
first, exactly as it does on screen: a [disabled region](/ui/components/modifier/) absorbs the press, and a
control that declares the press receives it instead of the tile's flows. A press the tree does not claim
runs the tile's flows only if its type is registered with
[`SupportsFlows`](/ui/views/widget-types/#running-the-users-actions). Double taps are never recognised on
such a tile: a tree's `double-press` is never sent from a hardware deck, so a button declaring it receives
`press` for every tap, and a Double Tap flow never runs from one. The host asks that tree once per
press and waits at most a second for it; a tree that does not answer in time absorbs the press. Because the
tree may arrive over the same connection your report came in on, the host never holds your report for it:
`Press` and `Release` return at once as always, and a `ShortPress` or `LongPress` whose tree has not answered
yet is answered `Accepted` and runs afterwards, so a failure of that flow no longer comes back as
`Rejected` + `TriggerFailed`. Built-in tiles other than the [Slider](#stepping-a-slider) keep the full verdict.

When the control that claims the press is a `ui.slider` declaring `change`, the press steps it exactly as it
[steps a Slider](#stepping-a-slider). Such a tile advertises only the kinds its flows give it, so a provider
that sends advertised kinds only never steps it.

Press state is tracked **per widget**: releasing one widget never ends another's press, and a second
`Press` for a widget already held is ignored (no timer restart, no second `onTouchStart`). If your hardware
already tells short from long, send `ShortPress`/`LongPress` instead of a `Press`/`Release` pair.

### Stepping a Slider

A key has no analog input, so a short press on the built-in Slider moves it one step up and a long press
moves it one step down, by the same amount. Both ends stop: a short press at the top and a long press at the
bottom change nothing. The host does the stepping: send an ordinary `ShortPress` or `LongPress`, or a
`Press`/`Release` pair, and the Slider writes its variable as if the user had dragged it there. A Slider
always advertises `Press`, `Release`, `ShortPress` and `LongPress`, whatever flows it carries, and `Analog`
for [dragging](#dragging-a-slider).

Older hosts differ, and a provider that follows `SupportedInteractions` works against all of them:

- A host that predates stepping advertises nothing for a Slider, and a press there changes nothing.
- Macro Deck 3.1.0-beta.4 and 3.1.0-beta.5 advertise `Press`, `Release` and `ShortPress`. A short press steps
  up and wraps from the top back to `0`, and a long press moves nothing.

The step is measured on the Slider's track, from `0` at its minimum to `1` at its maximum, using the level
and step the Slider's own [`ui.slider`](/ui/components/slider/) node carries:

- **Press step:** the node's step when it is at least `0.1`. A smaller step is multiplied by the smallest
  whole number that makes it at least `0.1`, so a `0..100` Slider with step `1` moves in tens and stays on
  its own grid. Without a usable step the press step is `0.1`.
- **Next level:** the current level plus the press step for a short press, minus it for a long press, kept
  within `0..1`, then snapped to the node's step. A `0..100` Slider with step `1` at `95` goes up to `100`,
  and at `5` it goes down to `0`.
- **Ends:** a press that would not move the Slider in its own direction sends nothing. The top is `1`, or the
  last level the step grid reaches below it, such as `0.9` for a step of `0.3`. A level above that grid top,
  which a variable can hold, is not pulled down by a short press.

A few consequences for a provider:

- **One step per press.** A `Press` held past the long-press threshold steps down once, when the threshold
  passes, and its `Release` adds nothing. Holding longer does not repeat. Double taps are not recognised:
  each tap steps up, and a Slider's Double Tap action and any press flows it carries do not run from a
  hardware deck.
- **The verdict.** The press is answered like one on a plugin tile (see above): `Accepted` can mean
  *queued*, and it does not mean the value was written: a variable that cannot be written or a range that is
  not usable refuses the change inside the Slider without a `Rejected`. A locked host still answers
  `Rejected` + `HostLocked`.
- **Each press reads the value the variable has.** Two presses in quick succession can land on the same
  level when the variable has not reported the first write yet. A variable that is unavailable reads as
  its minimum, so a press then steps from there.
- **The key does not show the level.** The surface carries the Slider's label and colours, not its value.

### Dragging a Slider

A touchscreen or a fader can do better than stepping: `Analog` reports put the Slider at absolute positions
on its track. `Value` is the position, from `0` at the Slider's minimum to `1` at its maximum. Send one
report for each position the finger or fader passes. A device showing [key images](#key-images) maps a
touch with the picture's `Slider`, in the picture's own pixels:

```csharp
if (keyImage.Slider is { } slider
	&& x >= slider.Left && x <= slider.Left + slider.Width
	&& y >= slider.Top && y <= slider.Top + slider.Height)
{
	var dx = slider.EndX - slider.StartX;
	var dy = slider.EndY - slider.StartY;
	var level = ((x - slider.StartX) * dx + (y - slider.StartY) * dy) / (dx * dx + dy * dy);

	await session.SendInteractionAsync(new DeviceInteraction
	{
		Kind = DeviceInteractionKind.Analog,
		Target = new DeviceInteractionTarget { WidgetId = slider.WidgetId },
		Value = Math.Clamp(level, 0, 1),
		SurfaceRevision = session.CurrentSurface.Revision
	});
}
```

A fader, or a device that draws keys itself, sends its own position along the Slider.

The host turns the reports into a drag exactly like one on screen, and the Slider writes its variable as
it does for that drag. A host that predates this does not advertise `Analog` and answers it with
`NotSupported`, so a provider that sends only advertised kinds falls back to [stepping](#stepping-a-slider)
on its own.

- **Snapping.** Each position is clamped to `0..1` and snapped to the step of the Slider's own
  [`ui.slider`](/ui/components/slider/) node, and the Slider then rounds it onto its variable's grid as it
  does on screen. A `0..100` Slider with step `10` sent `0.46` lands on `50`.
- **While the reports keep coming**, the Slider moves to the newest position at most every 100 ms, and the
  positions in between are dropped. A variable that is written only on release, such as a music player's
  track position, is not written yet.
- **The drag ends** once no report has arrived for 300 ms: the last position is committed, as when the
  user lets go on screen. There is nothing to report at the end of a drag. Report at least every 300 ms
  while the finger moves, or each pause commits on its own: for a variable written only on release, such
  as the track position, each commit is a separate seek. A report after the commit starts a new drag.
- **Do not send `Press` or `Release` for a drag.** A press on a Slider steps it.
- **The verdict.** `Accepted` means queued, never that a value was written, as for a press on a Slider. A
  locked host answers `Rejected` + `HostLocked`, a widget not on the surface `Rejected` +
  `WidgetNotOnSurface`, and a report whose `Value` is missing or not a finite number `NotSupported`. A drag
  the host locks during, or whose session closes, commits nothing.
- **Plugin tiles.** A tile that a plugin or integration serves takes `Analog` too when the control that
  claims its press is a `ui.slider` declaring `change`, and drags that slider the same way: `adjust` while
  the reports keep coming, if the slider declares it, and one `change` at the end. The host cannot know
  that before it asks the tile's tree, so such a tile never advertises `Analog`, but its key pictures carry
  the slider; on any other tile the report is `Accepted` and changes nothing. Every other built-in widget
  answers `NotSupported`.

## Fetching icons

```csharp
var appearance = widget.Appearance;
if (appearance?.IconId is { } iconId)
{
	var cached = _icons.GetValueOrDefault((iconId, appearance.IconVersion));
	var image = await session.GetIconAsync(iconId, size: 72, knownETag: cached?.ETag);
	if (image is { NotModified: false })
	{
		_icons[(iconId, appearance.IconVersion)] = image;
	}
}
```

- **`knownETag`** skips an unchanged transfer: the result has `NotModified` set and empty `Content`.
- **Cache by `IconId` and `IconVersion`.** Re-rendering an icon keeps its id; the version says the bytes
  changed.
- **`IconId` names the image to draw.** When the user's icon has
  [appearances](/guide/icons/#icon-appearances), `IconId` is the GUID of the appearance Macro Deck chose
  for this device, which can differ from the icon id stored on the widget. If your layout declares
  `Visuals` with `AnimatedIcons` false, that is the icon's static appearance when it has one. Fetch it with
  `GetIconAsync` like any other id; it does not appear in icon listings.
- **`size: null`** serves the largest size variant (512 px), which Macro Deck creates from the master when a
  pack arrived without it. An icon no larger than that is served as it is.
- **Too large** throws `DeviceSessionException` with `ReasonCode` `IconTooLarge`; the session stays open.

The bytes travel the `host.asset.*` chunked channel; `GetIconAsync` hides that.

## A second icon

An Action Button can show a second icon in front of or behind its first one. `Appearance.SecondaryIconId`
names it, or is null when the button shows none, and the rest of the second icon's look comes with it:

- **`SecondaryIconId` and `SecondaryIconVersion`** work like `IconId` and `IconVersion`: fetch the image
  with `GetIconAsync` and cache it by both. It is always an icon-pack GUID, never a provider icon.
- **`SecondaryIconPlacement`** is `front` or `behind`: draw the second icon over the first one or under it.
- **`SecondaryIconFit`, `SecondaryIconZoom`, `SecondaryIconOffsetX`, `SecondaryIconOffsetY` and
  `SecondaryIconOpacity`** frame it as the matching `Icon` fields frame the first icon; opacity is in percent
  and null means fully opaque.
- In state mode the fields describe the shown state's own second icon. A state without one has none, even
  when the button stores one for itself.

A provider built against an older SDK does not know these fields and draws the first icon alone.

## Fetching a provider-controlled icon

```csharp
if (appearance is { HasProviderIcon: true })
{
	var image = await session.GetWidgetIconAsync(widget.Id, knownETag: cachedETag);
	// null: nothing to serve right now - render label and colour instead.
}
```

An action can own the icon a widget renders (album artwork, an avatar, weather imagery). `IconId` stays
GUID-only forever, so such an icon has none: `HasProviderIcon` is true exactly when the rendered icon comes
from a provider, and `IconId` is then null. `IconVersion` is the content identity of whatever is rendered,
either kind, so a cache keys on the same value.

`GetWidgetIconAsync` addresses the owning widget and otherwise mirrors `GetIconAsync` (`knownETag`, same
channel). It returns null rather than throwing when the provider went inactive, answered blank, or the
widget is not on the current surface. It is default-implemented to return null, and a provider built
before `HasProviderIcon` existed simply renders label and colour, as for an icon-less widget.

## Key images

A deck of display keys does not have to draw the surface itself. Declare `KeyImages` on the layout's grid
and Macro Deck renders every key - widget, label, icon, border, background - into a finished picture
in the size and encoding the hardware takes, and sends you one picture per key.

```csharp
new LayoutGrid
{
	Rows = 3,
	Columns = 5,
	KeySize = new LayoutKeySize(72, 72),
	KeyImages = new LayoutKeyImageFormat { Encoding = KeyImageEncodings.Jpeg, Rotation = 180 }
}
```

```csharp
public async Task OnSessionOpenedAsync(IDeviceSession session, CancellationToken cancellationToken = default)
{
	if (session.KeyImageFormat is null)
	{
		session.SurfaceChanged += (_, e) => Render(session.ProviderDeviceId, e.Surface);
		return;
	}

	var pad = _watcher.Pad(session.ProviderDeviceId);
	session.KeyImageChanged += (_, e) => pad.WriteKey(e.Image.Row, e.Image.Column, e.Image.Content);

	for (var row = 0; row < pad.Rows; row++)
	{
		for (var column = 0; column < pad.Columns; column++)
		{
			if (await session.GetKeyImageAsync(row, column, cancellationToken) is { } image)
			{
				pad.WriteKey(row, column, image.Content);
			}
		}
	}
}
```

- **Opt-in, per layout.** `LayoutGrid.KeyImages` is null by default, and the device then gets surfaces
  only, as before. It needs `KeySize`, which is the size of every delivered picture. A format Macro Deck
  cannot honour - no `KeySize`, a rotation other than 0, 90, 180 or 270, an unknown encoding, a negative
  `CornerRadius` - means no key images for that layout and a warning in the host log, never a failed
  registration.
- **`IDeviceSession.KeyImageFormat` is the signal.** It is the format the host renders this session in,
  fixed for the life of the session (a layout change takes effect when the session reopens). It is null
  when the layout asks for no pictures, the format cannot be honoured, or the host predates key images,
  so a provider built for both checks it and falls back to rendering `CurrentSurface`.
- **Encodings** are `KeyImageEncodings` values, and each picture's `ContentType` is the matching
  `KeyImageContentTypes` value:

  | Encoding | Content type | Bytes |
  | --- | --- | --- |
  | `rgba` | `application/x-macrodeck-rgba` | 8-bit RGBA, top row first, `width * 4` bytes per row with no padding, always opaque |
  | `png` | `image/png` | PNG |
  | `jpeg` | `image/jpeg` | baseline JPEG, quality 90 |
  | `bmp` | `image/bmp` | 24-bit BMP, rows bottom-up |

- **Orientation:** the key is mirrored left to right first when `MirrorHorizontal` is set, then rotated
  clockwise by `Rotation`. For 90 and 270 it is rendered at the swapped size, so the delivered picture is
  always `KeySize`.
- **Cells are the hardware grid**: `Row` and `Column` count from 0 at the top left over the layout's
  single grid region, rows x columns. Every cell has a picture, an empty key included, and a key the
  current folder does not reach (a smaller folder, or no profile at all) is drawn as background. A widget
  outside the hardware grid is not rendered. A layout with no grid region, or several, gets no key images.
- **First paint:** `GetKeyImageAsync` answers for every cell from the moment the session exists, inside
  `OnSessionOpenedAsync` included, so a device can paint all keys on connect instead of waiting for changes. It returns null for a session without key
  images, for a cell outside the grid, and on a host that does not serve key images - never an exception.
- **Fetch budget:** fetching every cell at once, sequentially or with `Task.WhenAll`, never counts
  against your plugin's general callback budget. Key image fetches have a budget of their own, sized by
  the cells of every key image session your plugin holds: about two full repaints at once, refilling one
  full repaint per second, and a session that opens adds its cells right away. Beyond it a fetch is refused
  with `RATE_LIMITED`; after the first paint, rely on `KeyImageChanged` instead of fetching again.
- **Changes:** `KeyImageChanged` carries one cell's new picture, never for a picture that did not change.
  A change Macro Deck rebuilds the surface for (an edit, a widget's state or label, a navigation) has its
  pictures raised after that rebuild: after its `SurfaceChanged`, or right after the host found the surface
  unchanged. A change only the picture shows (a clock tick, live widget content) is raised on its own,
  with no surface; a clock on one key updates that key only.
  `Revision` is per cell, starts at 1 and increases with every change; drop a picture whose revision is not
  greater than the last one you applied for that cell. A session already drops those before it raises the
  event, counting the pictures `GetKeyImageAsync` handed you.
- **Rate:** Macro Deck caps updates at the layout's `Visuals.MaxUpdatesPerSecond`, or 30 per second when
  that is unset.
- **Press feedback:** a `Press` the host accepts redraws every key of that widget in the pressed look (the
  tile lightened and drawn at 85% of its size inside a black frame, the way a hardware deck shows a held
  key) and raises those pictures through
  `KeyImageChanged`; the `Release` raises the resting pictures again. The pressed look stays on the keys
  for at least 60 ms after it was raised, so a short tap is visible, and a `ShortPress` or `LongPress`
  shows it for that long. The pictures are drawn beside the press, never in its way: the interaction result
  does not wait for them, and the rate cap above applies to them too. Nothing is required from you; apply
  them like any other picture.
- **What the visual capabilities change:** with `AnimatedIcons` false a key shows the icon's first frame;
  with `Borders` false no border ring is drawn; corners are rounded only when `CornerRadius` is true and
  keys of a widget spanning several cells are separated by the profile's spacing only when `WidgetSpacing`
  is true.
- **A fixed corner radius:** set `LayoutKeyImageFormat.CornerRadius` to round every key by that many pixels
  of one delivered picture (`KeySize`, the same before and after `Rotation`), to match the shape of the
  physical keys whatever the profile says. It replaces the profile's widget corner radius and the visual
  capability `CornerRadius` for every shape that is rounded today: widget tiles, empty keys and the border
  ring. A widget spanning several keys is one shape, so it is rounded at its outer corners. A key drawn as
  plain background (no profile at all, or outside the folder's grid) has no shape and stays a full
  square picture. `0` draws square keys, a value above half the smaller side of the key is clamped to it,
  and the editor shows the profile's corner radius setting as having no effect on the device. Null, the
  default, keeps the profile's radius. A host that predates the property ignores it and rounds by the
  profile's radius when the visual capability `CornerRadius` is true, so declare that false as well if the
  keys must stay square there.
- **Animated images:** with `AnimatedIcons` true an animated picture plays on the key. That includes SVG
  images animated with SMIL (`<animate>`, `<animateTransform>` and the like), such as the Music Player's
  playing mark; a key showing one changes up to 10 times per second, within the rate above. An SVG
  animated only with CSS `@keyframes`, or whose animations begin on another one's begin or end (`a.end`)
  or at a `wallclock()` time, is drawn still.
- **What a key is drawn in:** the host's theme (light draws light, dark and system draw dark, since a
  device has no colour scheme of its own), accent colour, app font and language. Changing any of them, or
  importing or removing a font, draws every key again; only the keys that look different are sent. An
  empty cell takes the folder's empty-cell style, so a transparent one is drawn as background.
- **Widget content:** Macro Deck follows each widget's view the way a client does, one view session per
  widget on the keys, so a widget's provider sees one more viewer. A key waits up to one second for its
  widget's first view; past that it is drawn without the content and updated when the view arrives.
- **Offline devices:** while a device is offline nothing is sent to it, and `GetKeyImageAsync` still
  answers with the last picture drawn for each key; a clock is not redrawn while the device is away.
  When it comes back, every key is drawn again and sent with a new revision, after the surface.
- **Only the widget grid is rendered.** A folder view cannot be drawn onto keys, so declare
  `CustomFolderViews = false` on a key-image layout; the editor then does not offer one for it.
- **Interactions do not change.** Keep reporting presses with the widget ids of `CurrentSurface`, which
  still arrives as before; the picture of a key and the widget at that position come from the same
  surface.
- **Sliders on a picture:** a picture that shows a slider a touch can [drag](#dragging-a-slider) carries
  `DeviceKeyImage.Slider`, null on every other picture. It says where that slider lies on this picture, in
  pixels of the picture as you receive it (after mirroring and rotation), and which widget to report for:

  | Member | Meaning |
  | --- | --- |
  | `WidgetId` | The widget an `Analog` report for this slider targets. |
  | `StartX`, `StartY` | Where the level is `0`. |
  | `EndX`, `EndY` | Where the level is `1`. |
  | `Left`, `Top`, `Width`, `Height` | The part of the slider on this picture: a touch inside it drags the slider. |

  The level under a touch at (`x`, `y`) is its projection onto the line from start to end, clamped to
  `0..1`. That is the same mapping a pointer gets on screen: the slider's whole extent, bottom to top for a
  vertical one. On a slider spanning several keys each picture carries the slider with the same line, so
  the start or end lies outside the picture. The built-in Slider has it, and so does a tile a plugin
  serves when the control that claims its press is a `ui.slider` declaring `change`. A pressed picture
  carries the same geometry as the resting one, and a picture whose geometry changes is sent again even
  when its pixels did not. A host that predates it never sets it.

A plugin receives the pictures over `session.key-images` (inline, or over `host.asset.*` when one is too
large for a message) and fetches a cell with the `devices` host API's `key-image`; the session hides both.

## Ending a session

```csharp
await session.DisposeAsync();
```

`DisposeAsync` closes the session on the host too, so you are not pushed to any more. `Closed` is raised
exactly once, whichever side ends it first - your `DisposeAsync`, a host-initiated close, or the device
going away. `DeviceSessionClosedEventArgs.Reason` may be null.

## In a plugin

Declare the `device-provider` capability and `host:devices` in [`manifest.json`](/reference/manifest/).
`MacroDeck.Plugin.Hosting` starts the provider once the plugin is connected and its integration has
initialized, and stops it on shutdown. The provider is always the authenticated plugin: it cannot register
or withdraw a device in another plugin's name.

Sessions need `device-provider` **capability version 2**. The host opens a session only when the negotiated
version is 2 or higher; a plugin that negotiates version 1 keeps registering, updating and unregistering
as before and is never sent a session operation - it degrades to registration only.

[Key images](#key-images) need **capability version 3**, which `MacroDeck.Plugin.Hosting` declares from the
SDK version that added them. A plugin that negotiated version 2 is never sent `session.key-images` and
never gets a key-image format on `session.open`: it keeps rendering surfaces. A plugin built against a
newer SDK on an older host sees `KeyImageFormat` null and `GetKeyImageAsync` return null.

## Testing

```csharp
using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Sdk.Devices;

[Test]
public async Task A_replugged_pad_is_the_same_device_and_renders_its_surface()
{
	var context = new FakeDeviceProviderContext();
	var integration = new MacroPadIntegration(new FakePadWatcher("SERIAL-1"));

	await integration.InitializeAsync(context);
	var firstId = context.AssignedIdOf("SERIAL-1");

	await context.UnregisterDeviceAsync("SERIAL-1");
	await context.RegisterDeviceAsync(new DeviceDescriptor("SERIAL-1", "Macro Pad"));

	var session = await context.OpenSession(integration, "SERIAL-1");
	session.PushSurface(new DeviceSurface
	{
		Revision = 1,
		Layout = new DeviceSurfaceLayout { Rows = 2, Columns = 3 },
		Widgets = []
	});

	Assert.Multiple(() =>
	{
		Assert.That(context.AssignedIdOf("SERIAL-1"), Is.EqualTo(firstId));
		Assert.That(context.IsOnline("SERIAL-1"), Is.True);
		Assert.That(session.Interactions, Is.Empty);
	});
}
```

`FakeDeviceProviderContext` keeps the host's identity rules: re-registering a known id is the same device,
unregistering retains it and only takes it offline. Assert on `Devices`, `IsOnline`, `AssignedIdOf`,
`Calls` and `Interactions`.

`OpenSession` hands your provider a `FakeDeviceSession` (the device must be registered first). Drive it with
`PushSurface` and `Close`, script the verdict with `NextResult`, and seed `Icons` / `WidgetIcons`; read back
`Interactions`, `IconRequests` and `WidgetIconRequests`.

For [key images](#key-images), set `FakeDeviceProviderContext.KeyImageFormat` before `OpenSession` (or
`FakeDeviceSession.KeyImageFormat` before the provider reads it), push pictures with `PushKeyImage`, which
raises `KeyImageChanged`, and seed `KeyImages` for the answers `GetKeyImageAsync` gives; read back
`KeyImageRequests`. The fake drops nothing, so a test can push a stale revision and check that your
provider ignores it.

Against a real plugin process, the harness's `DeviceProvider` client (`PluginTestHarness`,
`PluginSessionView`) invokes `describe`, `devices`, `session.open`, `session.surface`, `session.key-images`
(`PushKeyImagesAsync`) and `session.close`. Pass a `DeviceSessionOpenArguments` with `KeyImages` set to
`OpenSessionAsync` to open a session the way a host that renders key images does.
See [Testing](/features/testing/).

## Over the plugin protocol

The host-to-provider direction of the `device-provider` capability describes the provider, re-reads its
catalogue after a reconnect, from capability version 2 drives rendering sessions and from version 3
delivers key images:

| Operation | Purpose |
| --- | --- |
| `describe` | The provider's declared name and capability version. |
| `devices` | The provider's current device catalogue, re-read after a reconnect. |
| `session.open` | Opens a device's session and hands over the first surface to render; carries the key-image format when the host renders pictures for the session. Version 2 only. |
| `session.surface` | Pushes a new, complete surface to an already-open session. Version 2 only. |
| `session.close` | Closes an open session. Version 2 only. |
| `session.key-images` | Pushes changed key pictures, several cells per message, each inline or over `host.asset.*`. Version 3 only, and only to a session opened with a key-image format. |

Registration, interactions and icon fetches travel the other way as the `devices` host API:

| Operation | Purpose |
| --- | --- |
| `register` | Registers a device, or re-registers a known provider-local id as the same device. |
| `update` | Refreshes a registered device's metadata. |
| `presence` | Reports whether a registered device is currently reachable. |
| `unregister` | Withdraws a device from this session; the device itself is retained. |
| `interaction` | Reports a hardware interaction from an open device session. |
| `icon` | Fetches icon bytes referenced by a device's current surface, over the `host.asset.*` pipeline. |
| `widget-icon` | Fetches the bytes behind a widget's currently rendered action-icon-provider icon, over the `host.asset.*` pipeline. |
| `close` | Closes an open device session at the provider's own request. |
| `key-image` | Fetches the current picture of one cell of a session with key images, inline or over the `host.asset.*` pipeline; no value when there is none. |

## See also

- [Layout providers](/features/layouts/) - the geometry a `LayoutReference` points at.
- [Button icons](/features/button-icons/) - where provider-controlled icons come from.
- [Manifest](/reference/manifest/) - `device-provider` and `host:devices`.
- [WebSocket reference](/reference/websocket/) - the wire format for the tables above.
- [Testing](/features/testing/) - the fakes and the test harness.
