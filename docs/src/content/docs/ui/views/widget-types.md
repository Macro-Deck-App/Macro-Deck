---
title: Widget types
description: Offering your own deck widget - registering the type, drawing it, and configuring it.
---

A widget type is a kind of tile a user can add to a deck, next to Macro Deck's six built-in ones.

## Example

```csharp
public sealed class GaugeIntegration : IPluginIntegration, IWidgetTypeProvider, IUiProvider
{
    private const string GaugeSchema = """
        {"type":"object","properties":{"unit":{"type":"string"}},"required":["unit"]}
        """;

    private string? _gaugeType;

    public string ProviderName => "Gauges";

    public async Task InitializeAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken = default)
    {
        var registration = await context.RegisterWidgetTypeAsync(
            new WidgetTypeDescriptor(
                "gauge",
                MyStrings.GaugeName(),
                MyStrings.GaugeDescription(),
                DefaultData: """{"unit":"km/h"}""",
                DataSchema: GaugeSchema,
                HasConfiguration: true),
            cancellationToken);

        _gaugeType = registration.WidgetTypeId; // "com.example.gauges::gauge"
    }

    public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
    [
        new UiSurfaceDeclaration { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
        new UiSurfaceDeclaration { Kind = UiSurfaceKinds.Preview, SessionMode = UiSessionModes.Shared },
        new UiSurfaceDeclaration { Kind = UiSurfaceKinds.Config, SessionMode = UiSessionModes.Exclusive },
    ];

    public Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
    {
        var surface = request.Surface;
        var attributes = surface.Attributes;

        UiElement? root = surface.Kind switch
        {
            UiSurfaceKinds.Widget or UiSurfaceKinds.Preview
                when attributes[UiWidgetSurfaceAttributes.WidgetType].GetString() == _gaugeType
                => GaugeView(70, attributes[UiWidgetSurfaceAttributes.Data].GetProperty("unit").GetString()!),
            UiSurfaceKinds.Config
                when attributes[UiConfigSurfaceAttributes.EntryPoint].GetString() == UiConfigEntryPoints.WidgetConfig
                && attributes[UiConfigSurfaceAttributes.WidgetType].GetString() == _gaugeType
                => GaugeConfig(attributes[UiConfigSurfaceAttributes.WidgetData]),
            _ => null,
        };

        return Task.FromResult<IUiSession?>(root is null ? null : new ViewSession(new UiView(surface, root)));
    }

    // IPluginIntegration members, GaugeView and GaugeConfig omitted.
}
```

![A gauge widget tile with the reading 70 km/h above a half-circle gauge and its needle](../../../../assets/ui/view-widget-type.png)

`GaugeView` builds the dial from a [transform](/ui/components/transform/); `ViewSession` is the
adapter from [Serving a view](/ui/views/sessions/#example). Decline a type you do not serve rather than
guessing from the data's shape. A widget of your type is placed, moved, resized, exported and imported
like a built-in one, and drawn by the same UI runtime.

## Registering the type

```csharp
var registration = await context.RegisterWidgetTypeAsync(descriptor, cancellationToken);
// registration.WidgetTypeId == "com.example.gauges::gauge"
```

The qualified id is what every widget stores as its type. **Keep it stable across releases** - renaming it
strands every widget already on a deck - and never reuse it for a different widget.

Registration is a push: register when you are ready, and register again under the same local id to change
the name, default data, schema or configuration flag; placed widgets pick the new descriptor up untouched.
`GetWidgetTypes()` only lets Macro Deck recover its catalog after a reconnect, and is optional. There is no
`ShutdownAsync` here: release what `InitializeAsync` acquired in your integration's own `ShutdownAsync`,
and Macro Deck withdraws your types itself.

### How many types and how fast

A provider whose types come from data it loads, such as one type per catalog entry, can register them in
a loop or all at once:

```csharp
await Task.WhenAll(catalog.Select(entry => context.RegisterWidgetTypeAsync(ToDescriptor(entry), cancellationToken)));
```

- **Rate.** Registering and withdrawing types have their own budget, separate from every other call your
  plugin makes into Macro Deck: a burst of 256 calls, refilling 32 per second. So 200 types register at
  once without a refusal, but withdrawing and re-registering a whole catalog of more than about 128 types
  inside one second exceeds the burst. Beyond it a call fails with `RATE_LIMITED`; wait and retry it.
- **Count.** You can have at most 1024 types registered at a time. Registering a new id beyond that
  registers nothing and fails: in process with `InvalidOperationException`, from a plugin process as a
  `HostInvocationException` whose `Code` is `WIDGET_TYPE_QUOTA_EXCEEDED`. Replacing a type you already
  registered is never refused, and withdrawing one frees its place. The same limit applies when Macro
  Deck recovers your catalog through `GetWidgetTypes()`: types past it are skipped, later replacements
  still apply.
- **Each call stands alone.** There is no batch call; every registration succeeds or fails on its own,
  so a refused one does not undo the others.

A Macro Deck release that predates this budget charges these calls to the general per-plugin limit of
20 calls with 10 more per second, so register in smaller steps and retry `RATE_LIMITED` there. The
[protocol descriptor](/reference/websocket/#limits-and-timeouts) carries the current values, absent on
such a release.

## Default data and schema

```csharp
DefaultData: """{"unit":"km/h"}""",
DataSchema: GaugeSchema,
```

`DefaultData` is the stored configuration a new widget starts with, as a JSON object; absent reads as
`{}`. `DataSchema` is a JSON Schema Macro Deck validates every save against, so configuration cannot write
a shape you cannot read back. It is optional for fixed data and **required when `HasConfiguration` is
true**. There is no icon: the picker draws a live sample instead.

## Drawing each tile

One session is opened per widget per viewer, so each tile sees only its own `data`. Push patches on the
session to update it; events its tree declares come back to that same session. Saved and draft data
arrive the same way, so a provider never has to look a widget up to draw it. By default a press runs nothing on
the host - a tile whose tree declares no events does nothing when pressed - unless the type
[runs the user's actions](#running-the-users-actions) or has a
[default Short Press action](#a-default-short-press-action).

## The picker card

```csharp
UiSurfaceKinds.Preview // with attributes["sample"] == true
```

A picker card is a live `preview` surface with `sample: true`: draw a representative sample without
reading anything live. Serving it is optional - declining gets a card naming the type, and the type stays
pickable either way. Write the sample's own words in the language `UiWidgetSurface.Culture(surface)` names,
see [Deck widget views](/ui/views/widget/#what-the-surface-carries).

## Required capabilities

```csharp
RequiresAnyOf =
[
    new WidgetTypeRequirement(WidgetTypeCapabilities.AiAgentProvider, WidgetTypeCapabilities.AiAgentFeatures.Usage)
]
```

A type that only makes sense while some provider feeds it declares what it needs in `RequiresAnyOf`. The type
is offered while **at least one** requirement is met; absent or empty means it is always offered.

- `Capability` is a provider capability from `WidgetTypeCapabilities`: `ai-agent-provider`, `music-player`,
  `weather`, `calendar`, `email-inbox` or `battery-provider`.
- `Feature` narrows it. Only `ai-agent-provider` has features, from `WidgetTypeCapabilities.AiAgentFeatures`:
  `sessions`, `interactions` and `usage`. An unknown capability or feature is never met.
- A requirement is met while an enabled integration or plugin provides the capability, connected or not, so
  a restarting plugin does not take the type away.
- While no requirement is met, the type is missing from the picker and from `GET /api/widgets/types`, its
  setup is refused, and placed widgets keep their data and show that their provider is not available. They
  come back as soon as a provider does.
- A requirement whose `Capability` is empty or whose `Feature` is blank is refused at registration.
- **An older Macro Deck ignores the declaration** and always offers the type.

## Reading a stored widget

```csharp
var widget = await context.Widgets.GetWidgetDataAsync(widgetId, cancellationToken);
var allowed = widget?.Data.TryGetProperty("allowModeration", out var value) == true && value.GetBoolean();
```

A dialog or an action outlives the press that started it, and the user may change the widget meanwhile.
`GetWidgetDataAsync` reads the widget's stored data at that moment, for a widget of one of your own types.
It answers `null` for a widget that does not exist, for another provider's or a built-in widget, and on a
Macro Deck that predates it, so treat `null` as "not known" and do the safe thing. The data is the saved
configuration as stored, never a draft and without resolved colour references.

### Where the widget is placed

A provider that lays its widgets out as a set, for example a board game spread over several keys, reads
where each one sits from `Placement` on the same answer, and listens to `WidgetsChanged` to learn when to
read it again:

```csharp
var latest = 0;
context.Widgets.WidgetsChanged += async (_, _) =>
{
    var read = Interlocked.Increment(ref latest);
    try
    {
        var placement = (await context.Widgets.GetWidgetDataAsync(widgetId))?.Placement;
        if (placement is not null && read == Volatile.Read(ref latest))
        {
            board.Place(widgetId, placement.Column, placement.Row, placement.FolderColumns, placement.FolderRows);
        }
    }
    catch (Exception exception)
    {
        logger.Warning(exception, "Could not read where {WidgetId} is placed", widgetId);
    }
};
```

Handlers are raised one at a time, but an `async` handler gives that up at its first `await`, so two quick
changes can overlap. The sample applies only the newest read and catches a failed one: an exception that
leaves an `async` handler ends the plugin.

| Member | Meaning |
| --- | --- |
| `ProfileId`, `FolderId` | The profile and the folder the widget is defined in. |
| `Column`, `Row` | The widget's top-left cell, counted from `0` at the top-left corner of the folder grid. |
| `ColumnSpan`, `RowSpan` | How many cells the widget covers, at least `1` each. |
| `FolderColumns`, `FolderRows` | The folder's grid size as the deck lays it out: the folder's own size, else the nearest parent folder's, else the profile default. A widget left behind when the grid shrank can reach past it. |
| `IsPinned` | Whether the widget is pinned. |

- A pinned widget reports the folder it is defined in, even where it is also shown in the folders below it
  or across its profile. Which folders and clients show it is not reported.
- `WidgetsChanged` is raised after a widget was added, removed, changed, moved or resized, and after a
  folder or profile changed in a way that can move a widget or change a folder grid. It carries no details,
  and one user action can raise it more than once, so read the placement again instead of counting events.
  Your own `SetWidgetDataAsync` raises it too; it is a notice only and never rebuilds a session.
- Moving a widget to another folder removes it and adds a copy under a new widget id; the old id then
  answers `null`.
- A widget in a [virtual profile](/features/virtual-profiles/) answers `null`, data and placement alike.
- Placement is not part of the surface a widget view is drawn from, see
  [Deck widget views](/ui/views/widget/#what-the-surface-carries), and it does not say which clients show the
  widget.
- On a Macro Deck that predates it, `Placement` is `null`, and a plugin still sees `WidgetsChanged` for
  widget changes, but not for a changed folder grid.

In a plugin, `WidgetsChanged` handlers run off the connection's receive loop. A handler
subscribed in `InitializeAsync` through the context is dropped when the integration is initialized again,
so subscribe there every time.

## Knowing which widgets are yours

A provider that keeps something per widget outside the widget's data, such as a cache, a connection or a
slot it assigned, has to let go of it when the widget is deleted. A widget session closing does not mean
that: sessions close whenever no client shows the widget. Compare which of your widgets exist instead:

```csharp
private readonly Lock _gate = new();
private HashSet<string>? _listed;
private int _latest;

public Task InitializeAsync(IIntegrationContext context)
{
    context.Widgets.WidgetsChanged += async (_, _) => await ReconcileAsync(context.Widgets);
    _ = ReconcileAsync(context.Widgets);
    return Task.CompletedTask;
}

private async Task ReconcileAsync(IWidgetApi widgets)
{
    var read = Interlocked.Increment(ref _latest);
    try
    {
        var owned = await widgets.GetOwnedWidgetsAsync();
        if (owned is null || owned.IsTruncated)
        {
            return;
        }

        var listed = owned.Widgets.Select(widget => widget.WidgetId).ToHashSet();
        List<string> deleted;
        lock (_gate)
        {
            if (read != _latest)
            {
                return;
            }

            deleted = _listed is null ? [] : [.. _listed.Except(listed)];
            _listed = listed;
        }

        foreach (var widgetId in deleted)
        {
            await ReleaseAsync(widgetId);
        }
    }
    catch (Exception exception)
    {
        logger.Warning(exception, "Could not read which widgets are ours");
    }
}
```

`GetOwnedWidgetsAsync` answers every stored widget of the types you registered, with its id and qualified
`WidgetTypeId`, and never a widget of another provider or a built-in one. Compare it with the list you read
before:

- an id that is new was created, an id that is gone was deleted, or changed to a type that is not yours;
- an id whose `WidgetTypeId` changed went from one of your types to another;
- moving a widget to another folder deletes it and creates a copy under a new id;
- a widget in a [virtual profile](/features/virtual-profiles/) has no stored widget and is never listed.
  Compare the list with the list, as the sample does, not with every id you hold state for: an id that
  was never listed is not a deleted one. Tie the state of a virtual widget to its sessions.

None of this needs a widget session. Read the list again after each `WidgetsChanged` and when your
integration is initialized. While your plugin is not running nothing reaches it, so a provider that keeps
state across restarts stores the last list next to it and compares the first list it reads with that. The
sample applies only its newest read, because an `async` handler gives up running one at a time at its first
`await`.

- `null` means the list is not known: the default implementation and a Macro Deck that predates it answer
  `null`. Never read it as "no widgets".
- `IsTruncated` means the list stopped at its size bound, `maxOwnedWidgetListBytes` (192 KiB, about two
  thousand widgets), and leaves widgets out. A widget missing from a truncated list may still exist.
- A plugin's call is a round trip charged to its callback throttle. A failed or `RATE_LIMITED` read says
  nothing about your widgets: try again later, or wait for the next event or initialization.
- `GetWidgets` lists every widget of every provider for pickers, and on a deck too large for one message a
  plugin's list, and `Exists` with it, leaves other widgets out, your own ones first in line to be kept. Use
  `GetOwnedWidgetsAsync` to decide what was deleted, never `GetWidgets`.

## Writing a stored widget

```csharp
var widget = await context.Widgets.GetWidgetDataAsync(widgetId, cancellationToken);
if (widget is not null)
{
    var data = JsonNode.Parse(widget.Data.GetRawText())!.AsObject();
    data["count"] = (data["count"]?.GetValue<int>() ?? 0) + 1;

    var result = await context.Widgets.SetWidgetDataAsync(widgetId,
        JsonSerializer.SerializeToElement(data),
        cancellationToken);
}
```

`SetWidgetDataAsync` stores state that belongs to one placed widget of your own type with the widget itself,
so it travels with a profile export, a widget copy and a backup, and every client sees the change. It
replaces the stored object as a whole; there is no partial update.

- **Read, change, write.** The stored object also carries keys Macro Deck writes, such as the widget's
  appearance. Start from `GetWidgetDataAsync` and change only your own keys. Never write back the data a
  `widget` surface was opened with: it is a snapshot from when the session opened, with colour references
  already resolved, so writing it back would flatten the user's colour variables into fixed colours.
- **Nothing guards the gap between the read and the write.** A change the user saves in the editor, or an
  appearance change, that lands in between is overwritten by your write. Keep writes short and infrequent.
- **Only your own widgets.** Another provider's widget or a built-in widget answers `NotOwned`, an unknown
  id `NotFound`.
- **The type's data schema applies.** Data that is not a JSON object, violates your `DataSchema`, or
  references a secret (`{"$secret": "..."}`) the widget did not already reference answers `InvalidData`.
  `Message` names the first problems, for your logs.
- **Bounded.** The data may be at most `maxWidgetDataBytes` (64 KiB) and a plugin may write about
  `maxWidgetDataWritesPerSecond` (2) times a second, with a burst of `maxWidgetDataWriteBurst` (5), and each write
  also counts toward the general callback budget (`context.RateLimits.WidgetDataWrites` and `HostCallbacks`);
  beyond that the answer is `TooLarge` or `RateLimited`. Every write saves the profile and reaches every client, so write
  when the state changes, not on a timer. A widget whose stored data, appearance included, is already larger
  than the limit cannot be written back.

Nothing is stored when the answer is not `Success`. On a Macro Deck that predates the operation, and from an
`IWidgetApi` written before it, the answer is `Unsupported`.

Your own write does not rebuild your open `widget` sessions for that widget: you already know the new data,
so update the session's tree yourself. Any other change to the stored data, such as the user saving the
widget's configuration, still ends the session and opens a new one built from the saved data. A widget
editor that is open while you write keeps the user's unsaved edits and takes your changed keys, the same
way it follows any other change to the stored widget.

## Configuration

```csharp
UiSurfaceKinds.Config
    when attributes[UiConfigSurfaceAttributes.EntryPoint].GetString() == UiConfigEntryPoints.WidgetConfig
```

With `HasConfiguration`, editing a widget opens a `config` surface with the `widget-config` entry point.
Build it with the [widget configuration view](/ui/views/widget-configuration/), whose two regions Macro
Deck lays out around your tree. What the user enters is stored with the widget and handed back on every
later `widget` surface. No second contract is needed - one more surface on the same `IUiProvider`.

Without `HasConfiguration`, no `config` surface is ever opened for your type: editing one of its widgets
shows the preview and the JSON view, and nothing else.

## Guided setup

```csharp
new WidgetTypeDescriptor("meter", MyStrings.MeterName(), DefaultData: MeterDefaults, DataSchema: MeterSchema,
    HasConfiguration: true)
{
    HasSetup = true,
}
```

```csharp
if (UiWidgetSurface.IsSetupFor(request.Surface, "your.plugin.id::meter"))
{
    var defaults = UiWidgetSurface.Data(request.Surface);
    // Build a UiWidgetConfiguration whose Properties region asks for what the widget needs first.
}
```

With `HasSetup`, Macro Deck asks the user to set a widget up right after they pick your type in the widget
picker, before the widget exists. It opens a `config` surface with the `widget-setup` entry point against
your `IUiProvider`, in a dialog with **Add** and **Skip**:

- **What the surface carries**: `WidgetType` and `WidgetData`, which holds your `DefaultData`. There is no
  `WidgetId`, `WidgetWidth` or `WidgetHeight`, because nothing has been placed yet.
- **What you build**: a `UiWidgetConfiguration` whose `Properties` region holds the inputs, as on
  [the configuration surface](/ui/views/widget-configuration/). The dialog draws only that region and the
  `WidgetEditor` one. Each input writes the data key its own key names.
- **Add** creates the widget with your `DefaultData` and the inputs' values written over it. **Skip**
  creates it with `DefaultData` alone. Closing the dialog adds nothing. Either way the widget editor opens
  next.
- **It stays optional**: a widget that is pasted, imported, created by a tool or added by a Macro Deck
  release older than this property never sees the setup, so the widget must work from `DefaultData` alone.
- **It needs a `DataSchema`**, like `HasConfiguration`, but not `HasConfiguration` itself.
- **Use no secret or password input** in a setup: it stores its value before the widget exists, and a
  user who then closes the dialog leaves it behind.
- **The cell may be taken meanwhile** by another client; the widget is then not added, as with any add.

## Running the user's actions

```csharp
new WidgetTypeDescriptor("battery", MyStrings.BatteryName(), DataSchema: BatterySchema, HasConfiguration: true)
{
    SupportsFlows = true,
}
```

A widget that only shows information can still work like a button. With `SupportsFlows`, Macro Deck runs the
widget's own action flows when its tile is pressed, the way it does for its built-in widgets: Short Press,
Long Press, Double Tap, Touch Start and Touch End each run the flow bound to that trigger. The flows come
from the top-level `flows` key of the widget's stored data, so give the user the actions editor bound
there in your configuration tree, and let your `DataSchema` allow the key:

```csharp
new UiActionsListEditor { Key = "flows", Binding = Bind.To(flows), CanRun = true }
```

```json
{"type":"object","properties":{"flows":{"type":"array"}}}
```

The [widget configuration view](/ui/views/widget-configuration/#reaching-an-editor-macro-deck-already-has)
covers the editor. Your tree keeps priority: a press that one of its controls declares is sent to that
control, as without the flag, and runs no flow.

- **Hardware decks never produce a Double Tap** for a widget of your type, only for built-in ones: a
  Double Tap flow runs from the desktop app and the web client. Set `UiActionsListEditor.Triggers` to the
  press tabs you want if that would confuse your users.
- **An older Macro Deck ignores the flag**, and presses of your widget run nothing there, as before.
- **While your type is not registered** - your plugin stopped or not installed - Macro Deck cannot tell
  that the type opted in, and a press of its widget is refused as it is for any unknown type.

The default is `false`, and a type that leaves it unset behaves exactly as described above.

## A default Short Press action

```csharp
new WidgetTypeDescriptor("lamp", MyStrings.LampName())
{
    DefaultShortPressAction = new WidgetDefaultAction("toggle",
        new Dictionary<string, string> { ["room"] = "kitchen" }),
}
```

A widget can come with a useful primary interaction before the user configures anything. With
`DefaultShortPressAction`, Macro Deck runs one of your own actions when the widget is short-pressed and the
user has not given it a Short Press action of their own. The built-in Weather widget works this way: a short
press opens its details.

- **The user's action wins.** The default runs only while the widget's Short Press flow is missing, empty
  or has every action disabled. A type without `SupportsFlows` has no such flow, so its default always runs.
  A press that your tree claims goes to the tree and never runs the default.
- **Only your own action.** `ActionId` names an action your plugin declares; another integration's action
  cannot be named, because a default runs without the user choosing it. A blank `ActionId` gets the type
  rejected at registration.
- **Parameters are text**, typed from the action's declared parameters and rendered like a value the user
  stored, so a template in one is resolved. A parameter you leave out gets its declared default.
- **The action runs like one from the widget's own flow**: `ActionExecutionContext.OwnerWidgetId` names the
  pressed widget and `OriginClientId` the client that pressed it, so the default can open a
  [modal](/ui/views/modal/) on that screen. `TriggerType` is `onShortPress` and `BlockId` a fixed id that
  is the same on every press of the widget
  ([Press phases and blocks](/features/actions/#press-phases-and-blocks)).
- **Every client runs it**: the desktop app, the web client, the Companion app and hardware decks. A
  hardware deck is offered a press for a tile of your type even when the widget has no flow. It has no screen
  for a modal, so keep a default that opens one for widgets meant for a screen: the built-in Weather default
  is the one exception Macro Deck makes itself, and it does not run from a hardware deck.
- **Nothing runs** while your plugin is disabled or does not declare the action.
- **An older Macro Deck ignores the property**, and short presses of your widget run nothing there, as before.

## Standard appearance

```csharp
new WidgetTypeDescriptor("frame", MyStrings.FrameName(), DataSchema: FrameSchema, HasConfiguration: true)
{
    AppearanceProperties =
    [
        WidgetAppearanceProperty.BackgroundColor, WidgetAppearanceProperty.Label,
        WidgetAppearanceProperty.LabelColor, WidgetAppearanceProperty.Font,
    ],
}
```

A widget of your type can share the appearance settings of Macro Deck's own widgets. Every type gets a
**border**: Macro Deck draws the ring around the tile from the `border` key of the widget's stored data, and
the Set Border action writes it, with or without a declaration. `AppearanceProperties` adds any of
`BackgroundColor`, `Label`, `LabelColor`, `Font`, `AccentColor` and `IconColor`. For each one you list, the widget
appearance actions (Set Background Color, Set Label, Set Label Color, Set Label Font, Set Accent Color, Set Icon
Color) accept a widget of your type and write the value to the stored data, under these keys:

| Key | Property | Value |
| --- | --- | --- |
| `border` | `Border`, `BorderColor` | `{ "style": "...", "color": "#rrggbb" }`. `style` is `off`, `static`, `heartbeat`, `breathing`, `blink`, `comet`, `ants`, `hue-shift` or `rgb`; without `color` the ring uses its default colour |
| `backgroundColor` | `BackgroundColor` | `#rrggbb` or `#rrggbbaa`, or `transparent` |
| `label` | `Label` | The text as entered |
| `labelColor` | `LabelColor` | `#rrggbb` or `#rrggbbaa` |
| `fontFaceId` | `Font` | A face id from the host's font catalogue (the `macrodeck.fonts` option source, which answers at most 2000 faces and is searched by filter, see [the font field](/ui/views/widget-configuration/)) |
| `fontSize` | `Font` | Size as a whole-number percentage |
| `textAlign` | `Font` | `left`, `center` or `right` |
| `labelPosition` | `Font` | `top`, `center` or `bottom` |
| `accentColor` | `AccentColor` | `#rrggbb` or `#rrggbbaa` |
| `iconColor` | `IconColor` | `#rrggbb` or `#rrggbbaa` |

`UiWidgetAppearanceKeys` holds the names. Clearing a setting removes its key. Other values of
`WidgetAppearanceProperty`, such as `Icon` and the second icon's `SecondaryIcon`, `SecondaryIconDisplay` and
`SecondaryIconColor`, are ignored for a provider's type, and so is
[`WidgetAppearancePatch.LabelNumber`](/features/button-labels/): a widget of your type has the one label.

Macro Deck draws only the border. Draw the rest yourself: the change reopens your widget's session with the
new data, and `UiWidgetAppearance.Read` gives you the values:

```csharp
attributes.TryGetValue(UiWidgetSurfaceAttributes.Data, out var data);
var appearance = UiWidgetAppearance.Read(data);

var root = new UiButton
{
    Key = "frame",
    Background = appearance.BackgroundColor ?? "#1f2937",
    Children = [new UiTextRun { Key = "caption", Text = appearance.Label ?? string.Empty, Color = appearance.LabelColor ?? "#ffffff" }],
};
```

Your `DataSchema` has to allow the keys you declare. A property is offered for a widget only if the schema
accepts a plain sample value under its keys (`#000000`, `Label`, a font id with size 12, `center`), so keep
patterns, enums and ranges on these keys permissive, and a value your schema rejects, such as a label that fails a `pattern`, makes the action fail
instead of storing data your configuration could no longer save:

```json
{
  "type": "object",
  "properties": {
    "border": { "type": "object" },
    "backgroundColor": { "type": "string" },
    "label": { "type": "string" },
    "labelColor": { "type": "string" },
    "fontFaceId": { "type": "string" },
    "fontSize": { "type": "number" },
    "textAlign": { "type": "string" },
    "labelPosition": { "type": "string" },
    "accentColor": { "type": "string" },
    "iconColor": { "type": "string" }
  }
}
```

The [widget configuration view](/ui/views/widget-configuration/#standard-appearance-fields) has ready-made
fields for the same keys.

`IconColor` was added after the other properties. A Macro Deck release older than it ignores the value in your
declaration, so Set Icon Color does not offer your widgets there; on a newer release a type that already
listed it starts receiving `iconColor`, provided its `DataSchema` allows the key.

- **A background can be `transparent`.** The Set Background Color action stores whatever value it is given,
  and the configuration field offers Transparent when you opt in with
  [`TransparentBackground`](/ui/views/widget-configuration/#standard-appearance-fields). Pass the value to
  your root `ui.stack` or `ui.button` `background` as it is: when the root node's background is
  `transparent`, Macro Deck also leaves out the tile's own face and shadow, so the folder background shows
  through. The border ring is still drawn. A background of `transparent` on any node below the root, or a
  root that is not a stack or button, keeps the tile face.
- **A colour can carry alpha.** The actions store `#rrggbbaa` for a translucent colour, including one taken
  from a [Color variable](/features/variables/#color-variables) when the action ran. Pass it on as it is: a
  reader draws it translucent.
- **The label is stored as entered.** It may contain a `{{ ... }}` variable template, which Macro Deck
  renders only for its own Action Button. Show the text as it is, or render it yourself.
- **Hardware devices read these keys too.** A device plugin receives `label`, `labelColor`,
  `backgroundColor`, `fontSize`, `textAlign` and `labelPosition` for every widget, but not the font face.
- **Every change reopens your widget's session** with the new data, so a flow that changes an appearance
  setting every second rebuilds your tree every second.
- **While your type is not registered** - your plugin stopped, or still starting - its widgets offer the
  border only, and the other actions fail for them.
- **An older Macro Deck ignores the declaration** and offers the border only, as before.

## When your integration is not running

```csharp
await context.UnregisterWidgetTypeAsync("gauge", cancellationToken);
```

A widget keeps its type and data whether or not anything provides them - stored, exported and re-imported
unchanged, including on a machine where your plugin is not installed yet. When the type comes back, every
widget of it returns exactly as it was. Unregistering only stops the type being offered in the picker.
Macro Deck keeps your catalog entry across a mere disconnect, so a restarting plugin does not leave its
widgets nameless; the entry goes only when the integration is uninstalled or stopped.

## Over the plugin protocol

Registration is driven from the plugin side, so the host-to-provider direction of the
`widget-type-provider` capability only has to describe the provider and re-read its catalog after a
reconnect:

| Operation | Purpose |
| --- | --- |
| `describe` | The provider's declared name and its current catalog. |
| `widget-types` | The provider's current widget type catalog, re-read after a reconnect. |

Registering and withdrawing a type travels the other way as the `widget-types` host API:

| Operation | Purpose |
| --- | --- |
| `register` | Registers a widget type, or replaces one already registered under the same provider-local id. |
| `unregister` | Withdraws a widget type. Widgets already using it keep their stored type and data and wait for it to return. |

The widgets themselves are drawn, previewed and configured over the `ui` capability, like every other
Macro Deck UI surface. `GetWidgetDataAsync` and `SetWidgetDataAsync` cross as the `widgets` host API's
`get-data` and `set-data` operations, and the `get-data` answer carries the optional `placement`; the host
takes the owner from the connection, never from the request. `GetOwnedWidgetsAsync` crosses as `list-owned`,
with the same owner rule. `WidgetsChanged` is raised for each `widgets` `host.state` push.

## See also

- [Deck widget views](/ui/views/widget/) - the attribute keys in full.
- [Configuring a widget](/ui/views/widget-configuration/) - the two-region configuration tree.
- [Folder views](/ui/views/folder-views/) - the same registration shape, one level up.
- [Serving a view](/ui/views/sessions/)
