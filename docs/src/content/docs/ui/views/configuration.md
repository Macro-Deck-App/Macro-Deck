---
title: Serving a configuration view
description: Rendering a config flow or an action's configuration as a Macro Deck UI tree beside the declared fields it never replaces.
---

Serve a tree for an integration's config flow or one configured action instance, beside the declared
fields it never replaces.

## Example

A config flow whose step is also drawn as a tree. The input keys match the declared field names:

```csharp
public sealed class MediaServerIntegration : IPluginIntegration, IUiConfigFlowProvider
{
    public IReadOnlyList<IActionDefinition> Actions { get; } = [new ToggleAction()];

    public IConfigFlow CreateConfigFlow() => new MediaServerConfigFlow();

    public Task InitializeAsync(IIntegrationContext context) => Task.CompletedTask;

    public Task ShutdownAsync() => Task.CompletedTask;
}

public sealed class MediaServerConfigFlow : IUiConfigFlow
{
    private static ConfigFlowStep ConnectionStep() => new()
    {
        StepId = "connection",
        Title = Strings.Setup.ConnectionTitle(),
        Fields =
        [
            ActionParameter.Secret("api_key", label: Strings.Setup.ApiKey(), required: true),
            ActionParameter.Number("poll_seconds", label: Strings.Setup.PollInterval(), min: 5, max: 3600,
                defaultValue: 30),
        ],
    };

    public Task<ConfigFlowResult> StartAsync(IConfigFlowContext context, CancellationToken cancellationToken)
        => Task.FromResult(ConfigFlowResult.Step(ConnectionStep()));

    public async Task<ConfigFlowResult> SubmitAsync(string stepId, IReadOnlyDictionary<string, object?> input,
        IConfigFlowContext context, CancellationToken cancellationToken)
    {
        var apiKey = input.GetValueOrDefault("api_key") as string ?? string.Empty;

        return await MediaServerClient.CanConnectAsync(apiKey, cancellationToken)
            ? ConfigFlowResult.Complete("Media server")
            : ConfigFlowResult.Error(ConnectionStep(), Strings.Setup.CannotConnect());
    }

    public Task<IUiSession?> CreateUiSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
    {
        var apiKey = new UiState<string>(string.Empty);
        var pollSeconds = new UiState<double>(30);

        var root = new UiConfigStack
        {
            Key = "root",
            Children =
            [
                new UiSecretInput
                {
                    Key = "api_key",
                    Label = Strings.Setup.ApiKey(),
                    Required = true,
                    Binding = Bind.To(apiKey),
                },
                new UiNumberInput
                {
                    Key = "poll_seconds",
                    Label = Strings.Setup.PollInterval(),
                    Description = Strings.Setup.PollIntervalHint(),
                    Min = 5,
                    Max = 3600,
                    ShowSlider = true,
                    Binding = Bind.To(pollSeconds),
                },
            ],
        };

        return Task.FromResult<IUiSession?>(new ViewSession(new UiView(request.Surface, root)));
    }
}
```

`ViewSession` is the adapter from [Serving a view](/ui/views/sessions/#example).

## The tree renders a transaction it does not own

```csharp
// Declared fields stay - they are the fallback and they mark secrets.
ActionParameter.Secret("api_key", label: Strings.Setup.ApiKey(), required: true)

// The tree's top-level input with the same key feeds the same submit.
new UiSecretInput { Key = "api_key", Label = Strings.Setup.ApiKey(), Binding = Bind.To(apiKey) }
```

A configuration tree never completes a flow and never persists a parameter. `SubmitAsync` stays the only
way a flow accepts values, and the ordinary save path the only way an action instance is written - which
keeps secret encryption, OAuth and entry replacement unchanged
([ADR 0050](https://github.com/Macro-Deck-App/Macro-Deck/blob/main/engineering/decisions/0050-ui-sessions-are-host-brokered.md)).

- **Keep serving the declared fields.** `ConfigFlowStep.Fields` and `IActionDefinition.Parameters` are
  still required: they are the fallback, and for a config flow they tell Macro Deck which submitted values
  are secret.
- **Name top-level inputs after their fields.** A top-level input's node id is the field key it submits.

For a config flow, Macro Deck draws the dialog's Continue and Cancel buttons itself, so the tree needs no
submit control of its own:

- **Continue submits what the tree shows.** When the user presses it, the current value of each input whose
  id is a declared field name is sent to `SubmitAsync`, including a value the user typed and one you patched
  in. Inputs whose id is not a declared field name are not picked up this way.
- **`UiFlow.CanSubmit` gates Continue when you set it.** Leave it unset and Continue is enabled once every
  visible required declared field has a value in the tree. Either way, a `ConfigFlowResult.Error` from
  `SubmitAsync` is shown in the dialog.
- **The tree is not seeded from the stored entry.** On a reconfigure your flow is not handed the existing
  values, so the tree shows - and Continue submits - whatever you built it with. Seed it from your own live
  configuration if a reconfigure should start from the current values.

## From a config flow

```csharp
public sealed class MediaServerIntegration : IPluginIntegration, IUiConfigFlowProvider { /* ... */ }

public sealed class MediaServerConfigFlow : IUiConfigFlow
{
    public Task<IUiSession?> CreateUiSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
        => Task.FromResult<IUiSession?>(new ViewSession(new UiView(request.Surface, BuildTree())));
}
```

`IUiConfigFlowProvider` goes on the integration; `describe` then reports `servesConfigUiTree`.
`IUiConfigFlow` goes on the flow object itself, so the tree's state and `SubmitAsync`'s state are one
thing. Macro Deck relays the tree without inspecting it, so it cannot tell which tree values are secret:
**a flow serving a tree classifies its own secrets** by returning them as `ConfigFlowValue.Secret` from
`Complete`.

`CreateUiSessionAsync` can be called more than once for the same flow: Macro Deck opens a new session after
a session ended with a retryable error, and after .NET Hot Reload updated your plugin. Build each session
from state the flow holds, not from anything the previous session kept. The user's unsaved edits reach the
new session as `change` events, the same way they reached the first one.

## From an action

```csharp
public sealed class ToggleAction : IUiConfigurableActionDefinition
{
    public string Id => "toggle";

    public LocalizedText Name => Strings.Toggle.Name();

    public LocalizedText Description => Strings.Toggle.Description();

    public IReadOnlyList<ActionParameter> Parameters { get; } =
    [
        ActionParameter.Text("target", label: Strings.Toggle.Target(), required: true),
        ActionParameter.Text("mode", label: Strings.Toggle.Mode(), defaultValue: "toggle"),
    ];

    public IActionExecutor CreateExecutor() => new ToggleExecutor();

    public Task<IUiSession?> CreateConfigurationSessionAsync(ActionConfigurationRequest request,
        CancellationToken cancellationToken)
    {
        var target = new UiState<string>(Read(request, "target") ?? string.Empty);
        var mode = new UiState<string>(Read(request, "mode") ?? "toggle");

        var root = new UiConfigStack
        {
            Key = "root",
            Children =
            [
                new UiStringInput { Key = "target", Label = Strings.Toggle.Target(), Required = true, Binding = Bind.To(target) },
                new UiChoiceInput
                {
                    Key = "mode",
                    Label = Strings.Toggle.Mode(),
                    Segmented = true,
                    Binding = Bind.To(mode),
                    Options = UiValue.Of<IReadOnlyList<UiOption>>([
                        UiOption.Of("on", Strings.Toggle.ModeOn()),
                        UiOption.Of("off", Strings.Toggle.ModeOff()),
                        UiOption.Of("toggle", Strings.Toggle.ModeToggle()),
                    ]),
                },
            ],
        };

        return Task.FromResult<IUiSession?>(new ViewSession(new UiView(request.Session.Surface, root)));
    }

    private static string? Read(ActionConfigurationRequest request, string name)
        => request.Parameters.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
            ? value.GetString()
            : null;
}
```

One session is created per open configuration surface, so several can be live for the same action at
once - keep state on the session, never on the definition. `request.Parameters` holds the instance's
stored values, keyed by parameter name. `Secret` and `Password` parameters arrive **masked**
(`UiConfigSurfaceAttributes.MaskedSecretValue`, `"$masked"`), because opening a configuration surface is
not an intent to reveal a secret. You get the real value the ordinary way, when the user submits.

### Reporting values the tree edits

Macro Deck saves what the tree's top-level inputs report as `change` events, keyed by their ids. A value
the tree builds itself - nested fields, a list of rows, a value computed from several inputs - has no
top-level input to report it. Wrap the session in an `ActionConfigurationSession` and report the
parameter yourself:

```csharp
public Task<IUiSession?> CreateConfigurationSessionAsync(ActionConfigurationRequest request,
    CancellationToken cancellationToken)
{
    var rows = new UiState<IReadOnlyList<Row>>(ReadRows(request));
    ActionConfigurationSession? session = null;

    var root = BuildEditor(rows, onEdited: () =>
        session!.Report("rows", JsonSerializer.SerializeToElement(ToStoredMap(rows.Value))));

    session = new ActionConfigurationSession(new ViewSession(new UiView(request.Session.Surface, root)));
    return Task.FromResult<IUiSession?>(session);
}
```

- **A report is a user edit of that parameter.** The value goes into the action being edited exactly as if
  the user had typed it into the parameter list, and like any edit it is saved only when the user saves.
- **Only declared parameters.** A name that is not in `Parameters`, a `Secret` or `Password` parameter, and
  a value whose JSON shape does not fit the parameter type (a `KeyValue` must be an object of strings, an
  `Array` an array) are dropped - by the host and again by the client.
- **Report from the event handler.** Before it saves, the desktop app waits until every event it already
  sent has been handled and every value reported while handling it has arrived. That covers a report
  raised synchronously inside `Dispatch`. A report raised after awaited work, a lookup or a timer, can
  arrive after the user saved and is then lost until the next edit.
- **Older hosts and clients ignore reports.** The session still works as a plain session there: the tree
  shows and edits, but a value only reported is not saved. Keep a top-level input, or the declared
  parameter list, as the way to set anything that must be saved everywhere.
- `IActionConfigurationSession` is the interface behind the wrapper, for a session that raises
  `ParameterValuesReported` itself.

## Letting the user search a long list

A choice draws a plain select. When its list is long, a few dozen counters, scenes or devices, set
`Searchable` so the user can type into the field to find an option:

```csharp
new UiChoiceInput
{
    Key = "counterId",
    Label = Strings.Widget.Counter(),
    Searchable = true,
    Binding = Bind.To(counter),
    Options = UiValue.Of<IReadOnlyList<UiOption>>(counters),
}
```

- **Typing filters the options by label**, and the value is still one of the options: typed text alone is
  never stored, and the field shows the picked option's label, not its value.
- `UiDynamicChoiceInput` takes the same `Searchable`, and searches the options it resolved.
- For a list too long to send whole, declare a handler for `UiConfigEvents.Filter` on the choice: the
  desktop editor then sends the typed text with it, debounced by `FilterDebounceMilliseconds`, and you
  answer with the matching options. `UiConfigEvents.Open` tells you the list was opened again with an empty
  search. Older Macro Deck releases do not send the typed text and keep filtering the options they have.
- On a choice that is also `Segmented`, `Cards` or `AllowsCustomValue`, `Searchable` has no effect. A
  choice that allows a custom value is already a field that filters as the user types.
- A Macro Deck release from before `Searchable` ignores the property and draws the plain select.

For an action parameter, see [Action parameters](/features/actions/#letting-the-user-search-a-long-list).

## Letting the user pick a file, folder or image

For a path, use a path input rather than a `UiStringInput`, so the user can browse instead of typing:

```csharp
var folder = new UiState<string>(string.Empty);
var placeholder = new UiState<string>(string.Empty);

new UiConfigStack
{
    Key = "root",
    Children =
    [
        new UiFolderInput { Key = "folder", Label = Strings.Frame.Folder(), Required = true, Binding = Bind.To(folder) },
        new UiImageInput
        {
            Key = "placeholder",
            Label = Strings.Frame.Placeholder(),
            Description = Strings.Frame.PlaceholderHint(),
            FileExtensions = UiValue.Of<IReadOnlyList<string>>(["png", "jpg", "webp"]),
            Binding = Bind.To(placeholder),
        },
    ],
}
```

| Node type | DSL element | Value |
| --- | --- | --- |
| `folder` | `UiFolderInput` | A folder path |
| `file` | `UiFileInput` | A file path, optionally limited to `FileExtensions` |
| `image` | `UiImageInput` | An image file path, limited to image formats unless `FileExtensions` says otherwise |

The value is a plain path string on the computer that runs Macro Deck, not on the device the user is
looking from. The path inputs work in every configuration surface on this page, including widget, folder
view and screensaver configuration.

- **`FileExtensions` are bare extensions, without the dot**: `["png", "jpg"]`, not `[".png"]`. They narrow
  what browsing and dropping offer. Leave them unset and a file input accepts any file, while an image
  input offers the image formats the renderer can draw (PNG, JPEG, GIF, WebP, SVG). Setting them on an
  image input replaces that list rather than adding to it.
- **Macro Deck does not check the path.** The user can type or paste any value, including one outside
  `FileExtensions`, and a file can be moved or deleted after it was picked. Handle a missing file where you
  read it.
- `Label`, `Description` and `Placeholder` apply as on any input, and `Required` marks the label. Without a
  `Placeholder`, the renderer shows its own hint for the kind of path.

The Macro Deck desktop editor draws each as a text field with a Browse button. In the desktop app, Browse
opens the operating system's file or folder dialog; where that is not available, it opens Macro Deck's
own file browser. A file or folder dropped onto the field fills it in, if it matches the input. The image
input shows no preview of the picked file.

In a declared field list, the counterparts are `ActionParameter.File` (with `fileExtensions`),
`ActionParameter.Folder` and `ActionParameter.Image`, which takes no extensions and always offers the
image formats.

<a id="code-input"></a>

## Editing code

A `UiCodeInput` draws Macro Deck's code editor, with line numbers, undo, search and bracket matching:

```csharp
new UiCodeInput
{
    Key = "script",
    Label = Strings.Script.Label(),
    Language = UiCodeLanguages.AutoHotkey,
    VariableInsertFormat = "MacroDeck.GetVar(\"{name}\")",
    Binding = Bind.To(script),
}
```

| Node type | DSL element | Value |
| --- | --- | --- |
| `code` | `UiCodeInput` | The source text, or nothing in content-resource mode (below) |

- **`Language`** picks the highlighting. `UiCodeLanguages` names the languages Macro Deck ships
  highlighting for: `text`, `json`, `liquid` and `autohotkey` (v2). The vocabulary is
  open: a language a client does not know is edited as plain text, never refused. `ActionParameter.Code`
  takes the same values.
- **`VariableInsertFormat`** adds an **Insert variable** button. The editor inserts the format at the cursor
  with every `{name}` replaced by the picked variable's name; names are letters, digits and `_ . : -`, so
  nothing is escaped. Without it there is no button, and a client from before the property ignores it.
- **`Rows`** sets how many lines the editor shows, which is its visible height; longer text scrolls. Without
  it the editor keeps its default height. The desktop app clamps the value to 3 to 60 lines, and a client
  from before the property draws its default height.

### Text too large for the tree

Up to about a megabyte of source does not belong in a tree, which every patch would carry. Register the
text as a `text/plain` [UI resource](/ui/reference/resources/#registering-your-own-images) and hand the
handle to `ContentResource`; the editor loads the text from it instead of the bound value:

```csharp
var name = "script-" + Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
var handle = await context.UiResources.RegisterAsync(name, Encoding.UTF8.GetBytes(source), "text/plain");

new UiCodeInput
{
    Key = "script",
    Language = UiCodeLanguages.AutoHotkey,
    ContentResource = UiValue.Of(handle),
    Events =
    [
        UiCodeInput.OnContentUploaded(async (upload, cancellationToken) =>
        {
            var origin = _origin;
            _draft = await origin!.ReadUploadAsync(upload.UploadId, cancellationToken);
        }),
        UiCodeInput.OnContentUploadFailed(() => { }),
    ],
}
```

`_origin` is the origin your session keeps in `Dispatch`, as [Serving a view](/ui/views/sessions/) shows.

In this mode the text never travels in an event and the input sends no `change`:

1. While the user edits, the editor uploads the whole text (UTF-8, at most 2 MiB) to Macro Deck, shortly
   after typing stops and when the editor loses focus.
2. It then raises `content-uploaded` with `uploadId`, `length` and `contentHash`, the SHA-256 Macro Deck
   computed in the `sha256:<hex>` form a resource's content hash takes. `OnContentUploaded` hands you that
   as a `UiContentUpload`.
3. Read the bytes with `IUiEventOrigin.ReadUploadAsync(uploadId)` on the origin of that event. An origin
   reads only uploads of its own session. An upload is held for five minutes, until a newer upload of the
   same input replaces it, or until the session closes; after that the read throws
   `UiUploadNotFoundException`, and you ignore that event, because a newer one follows.
4. The client holds the session's later events until the upload event is sent, so a Save button pressed
   right after typing always sees the latest text.

When the upload fails (too large, the network, more than four uploads pending in the session) the client
shows the failure, raises `content-upload-failed` without data, and your handler keeps the previous draft.

To save, register the uploaded bytes unchanged as the input's next resource. When the tree then names a
resource whose content hash equals the client's own last upload, the client keeps its editor state,
cursor and undo history included. Changing the bytes, even only a byte order mark or line endings, makes
it reload the text.

- **Security:** a resource is readable by any client signed in to Macro Deck that knows its id, and the id
  is made of your plugin's id and the name. Use an unguessable name, as above, register again under a new
  name rather than reusing one that was shown before, and remove a name when nothing shows it.
- **Use it on a [page](/ui/views/page/).** The desktop app uploads edits only from a page session. In any
  other session, such as a config flow, a folder view or a modal, it raises `content-upload-failed`
  instead, so the provider never receives the edited text there.
- A client from before content resources ignores `ContentResource` and edits the bound value, which is
  empty when you keep the text out of the tree. `ReadUploadAsync` on a Macro Deck from before uploads
  throws `NotSupportedException`.
- In tests, `FakeUiEventOrigin.AddUpload` makes bytes readable under an upload id.

## Letting the user set colour thresholds

A `UiThresholdsInput` works in a config flow and an action's configuration as it does in a
[widget configuration](/ui/views/widget-configuration/#colour-thresholds): a bar of coloured bands with draggable
boundaries, whose value arrives in your binding as a `UiThresholds`.

## Showing what governs a setting

`UiStatus` is a compact, framed line for "this setting is currently controlled by something else": an
optional leading `Icon`, a muted `Label` and the emphasized `Value` it introduces. Its children are drawn
trailing the text; an icon-only `UiConfigButton` there becomes a borderless control, typically the one that
stops what the line names.

```csharp
var stop = new UiConfigButton
{
    Key = "stop",
    Label = "Stop using",
    Icon = "x",
    Events = [UiEventHandler.On(UiConfigEvents.Activate, StopUsingProvider)],
};

new UiStatus
{
    Key = "provider",
    Icon = "zap",
    Label = "Provided by",
    Value = "Mute / Unmute",
    Children = [stop],
    Fallback = new UiConfigStack
    {
        Key = "provider-fallback",
        Children = [new UiProse { Key = "provider-text", Text = "Provided by Mute / Unmute" }, stop with { Key = "stop-text", Icon = default }],
    },
}
```

A renderer that predates `status` declines it like any unknown type and draws the `Fallback`, so give it one
built from a `UiProse` and the same button where the line matters.

## Styled text and cards

`UiProse` can carry `Spans`, the same [text spans](/ui/components/text/#mixing-text-and-images) a `ui.text` draws,
in place of its plain `Text`, and a `Variant` that sets the paragraph as a block: `quote`, `code-block`,
`heading-1`, `heading-2`, `heading-3` or `subtext`. A paragraph with spans or a variant keeps the line
breaks in its text. Keep `Text` the plain equivalent of the spans: a renderer that does not know `spans`
draws `Text`, and one that does not know a variant draws a plain paragraph. An image span in prose is
drawn as its `Alt` text.

A `UiConfigStack` with an `Accent` colour (`#rrggbb`) is drawn as a card: a leading bar in that colour on
a fixed dark surface with light text, the same in the light and the dark theme, so text styled for that
surface keeps its contrast. A renderer that does not know `accent` draws a plain stack.

```csharp
new UiConfigStack
{
    Key = "preview",
    Accent = "#5865f2",
    Children =
    [
        new UiProse
        {
            Key = "message",
            Text = "Build finished\nnpm ci",
            Spans = UiValue.Of<IReadOnlyList<UiTextSpan>>(
            [
                UiTextSpan.FromText("Build ", weight: UiComponentTextWeights.Bold),
                UiTextSpan.FromText("finished") with { Italic = true },
                UiTextSpan.FromText("\n"),
                UiTextSpan.FromText("npm ci") with { Monospace = true, Background = "#1e1f22" },
            ]),
        },
        new UiProse { Key = "footer", Text = "Sent by Macro Deck", Variant = "subtext" },
    ],
}
```

## Asking before a button acts

A `UiConfigButton` can ask first. With `ConfirmMessage` set, the renderer shows a dialog (`ConfirmTitle`,
`ConfirmLabel`, and `ConfirmDanger` for a destructive action) and raises `activate` only when the user
accepts. With `PromptValue` set, the dialog asks for text instead, starting from that value with
`Placeholder` as its hint, and `activate` carries the entered text as a string payload:

```csharp
new UiConfigButton
{
    Key = "rename",
    Label = "Rename",
    ConfirmLabel = "Save",
    PromptValue = UiValue.From(() => current.Value),
    Events = [UiEventHandler.On(UiConfigEvents.Activate, data =>
    {
        if (data.TryGetString(out var name) && name.Trim().Length > 0)
        {
            current.Value = name.Trim();
        }
    })],
}
```

A renderer that predates these properties raises `activate` at once and without a payload, so a handler
has to tolerate a missing answer, and an action that cannot be undone should not rely on the question alone.

## Disabling a button

`Disabled` keeps a `UiConfigButton` from acting until a condition holds, such as a box the user has to tick
first. The renderer draws the button disabled, wherever it appears (on its own, in a status line, a menu or a
dialog), and raises no `activate` while it is. Bind it to state, and the button turns enabled as soon as the
state does: the change arrives as a property update, so the page keeps its tree, its scroll position and its
focus.

```csharp
var understood = new UiState<bool>(false);

new UiBooleanInput
{
    Key = "understood",
    Label = "I understand that this deletes every profile",
    Transient = true,
    Binding = Bind.To(understood),
},
new UiConfigButton
{
    Key = "delete-all",
    Label = "Delete all profiles",
    Variant = UiButtonVariants.Danger,
    Disabled = UiValue.From(() => !understood.Value),
    Events = [UiEventHandler.On(UiConfigEvents.Activate, () =>
    {
        if (understood.Value)
        {
            DeleteAllProfiles();
        }
    })],
}
```

A renderer that predates the property draws the button enabled and raises `activate` when it is clicked, so
the handler checks the condition itself, as above, instead of trusting that a disabled button is never
pressed.

## Hiding a row

A field hides with its own `VisibleWhen`, but the `UiConfigStack` row it sits in stays, and an empty row
still takes its parent's gap, so the form shows a blank strip. Give the row the same condition. A hidden
stack takes no space at all, so the next element sits where it would if the row were not there. The usual
reason for such a row is a segmented choice that should fill the pane's width, which it only does in a row
with `Wrap = false`:

```csharp
var layout = new UiState<string>("rings");

var onlyForRings = new UiVisibleWhen
{
    ParameterName = "layout",
    Values = ["rings"],
    SiblingValue = () => layout.Value,
};

new UiConfigStack
{
    Key = "ring-style-row",
    Direction = UiComponentDirections.Horizontal,
    Wrap = false,
    VisibleWhen = onlyForRings,
    Children =
    [
        new UiChoiceInput
        {
            Key = "ringStyle",
            Label = "Ring style",
            Segmented = true,
            RowWeight = 1,
            VisibleWhen = onlyForRings,
            Binding = Bind.To(ringStyle),
            Options = UiValue.Of<IReadOnlyList<UiOption>>([UiOption.Of("ring", "Ring"), UiOption.Of("arc", "Arc")]),
        },
    ],
}
```

The condition works as it does on a field. Exactly one sibling decides, any listed value shows the row, and
the comparison ignores case. The fields in a hidden row keep their values and are still submitted. While
the row is hidden they are also skipped by validation, so a required field there marks nothing invalid. The
same holds for the fields of an object or array input that is hidden by its own `VisibleWhen`. Skipping
validation needs `SiblingValue` on the condition, exactly as on a field. Without it the row still hides,
but its fields are validated as if it were shown.

Macro Deck's desktop app hides any node that carries `visibleWhen`, in older versions too, so the row
disappears there on any host version. A reader that ignores the key on a stack draws the row
and hides only the fields that carry their own condition. Keep the field's own `VisibleWhen` as well, as
above, so such a reader shows at most the blank strip, never a field that should be hidden. See
[UI model compatibility](/ui/reference/compatibility/#additions-that-moved-no-version).

## Grouping actions in a menu

`UiConfigMenu` is a compact trigger (`Icon`, with `Label` as its accessible name) that opens a list of its
child `UiConfigButton`s, each drawn with its icon and label and each asking first if it declares a question.
A renderer that predates `menu` declines it and draws the node's `Fallback`.

## Collapsible sections

`UiConfigSection` is a titled group of fields the user can collapse, for a form with more settings than fit
comfortably on one screen. `Label` is the header's caption and the children are the section's body, which is
not drawn while the section is collapsed.

```csharp
new UiConfigSection
{
    Key = "appearance",
    Label = "Appearance",
    DefaultExpanded = false,
    MemoryKey = "my-plugin.appearance",
    Modified = UiValue.From(() => color.Value.Length > 0 || !shadow.Value),
    Events = [UiEventHandler.On(UiConfigEvents.Reset, () =>
    {
        color.Value = string.Empty;
        shadow.Value = true;
    })],
    Children =
    [
        new UiColorInput { Key = "color", Label = "Colour", Binding = Bind.To(color) },
        new UiBooleanInput { Key = "shadow", Label = "Shadow", Binding = Bind.To(shadow) },
    ],
    Fallback = new UiConfigStack { Children = [/* the same fields, always shown */] },
}
```

- **Expansion belongs to the client.** `DefaultExpanded` (absent means open) is only where a user with no
  remembered choice starts. With a `MemoryKey` the client remembers the user's choice under that name, on that
  client, and applies it to every section carrying the same name, in any form. Without one the choice lasts
  as long as the open form. Your provider is never told the state and cannot set it, though it may declare
  `expand` and `collapse` to hear about a change.
- **`Modified` marks the header**, so a collapsed section still shows that it holds settings that differ from
  their defaults. You compute it; the section does not compare anything itself.
- **`reset` is yours to implement.** Declaring a handler for it puts a reset control in the header while
  `Modified` is true. The handler returns the section's own fields to their defaults; the section clears
  nothing by itself, and without a handler no control is drawn.

A renderer that predates `section` declines it and draws the node's `Fallback`, so give it one that shows the
same fields unless the form is only ever drawn by a renderer you know.

## Putting a question to the user

`UiConfigDialog` is a modal dialog shown for as long as the node is in the tree, so a provider opens it by
adding it inside a `UiWhen` and closes it by removing it. `Title` is the heading and `Text` the message; child
`UiConfigButton`s are the answers, drawn in order with the last one as the primary answer (or as a warning
when it declares `ConfirmDanger`), and other children such as boolean inputs are the dialog's body. Closing the
dialog without answering raises `cancel` on it:

```csharp
new UiWhen
{
    Key = "stop-when",
    Condition = () => asking.Value,
    Content = () => new UiConfigDialog
    {
        Key = "stop",
        Title = "Stop using this provider?",
        Text = "Your own states come back.",
        Events = [UiEventHandler.On(UiConfigEvents.Cancel, () => asking.Value = false)],
        Children =
        [
            new UiConfigButton { Key = "keep", Label = "Cancel", Events = [UiEventHandler.On(UiConfigEvents.Activate, () => asking.Value = false)] },
            new UiConfigButton { Key = "stop-now", Label = "Stop using", ConfirmDanger = true, Events = [UiEventHandler.On(UiConfigEvents.Activate, Stop)] },
        ],
    },
}
```

A renderer that predates `dialog` declines it and draws its fallback in place.

<a id="page-layout"></a>

## Page layout

A tree that fills a whole page, such as an [integration page](/ui/views/page/), is laid out like Macro
Deck's own library pages with four layout types and a few presentation properties. They work in every
configuration surface, but they are made for a page.

| Node type | DSL element | What it draws |
| --- | --- | --- |
| `split` | `UiSplit` | A titled rail beside a detail card; stacked on a narrow screen |
| `list` | `UiConfigList` | Selectable rows, each a `list-item` |
| `list-item` | `UiConfigListItem` | One row: label, description, icon, badge, status dot, trailing controls |
| `empty-state` | `UiEmptyState` | An icon, a title and a line of text for a region with nothing in it |

**`UiSplit`** has three regions: `RailActions` (controls in the rail's header beside `RailTitle`, such as an
icon button that adds an item), `Rail` (typically a `UiConfigList`) and `Detail` (drawn on a card). On the
wire a `split` node always has exactly three `stack` children in that order, keyed `rail-actions`, `rail` and
`detail`, each present even when empty, so a reader finds a region by its position and a patch edits a region
like any stack. A region does not open an input scope: an input in the detail keeps its bare key.

**`UiConfigListItem`** carries `Label`, `Description` (a muted second line), `Icon`, `Badge` (a short tag
such as a count), `Severity` (a status dot: `info`, `success`, `warning` or `error`, as on a banner) and
`Selected`. Choosing the row raises `activate`; set `Selected` in the handler. Its children are drawn
trailing the row, typically a `UiConfigMenu` with the row's own actions, and choosing one of those does not
activate the row. A list contributes no key and no value: the selection is the provider's own state.

**Selection is per session.** A page is an exclusive surface, so every client that opens it has its own
session, and one client's selection never shows up in another's tree. In a shared surface every attached
client sees the same row selected.

**`UiEmptyState`** carries `Icon`, `Title` and `Text`; its children, such as a button that creates the
first item, are drawn below the text.

The presentation properties change how existing types are drawn:

| Property | On | Values | Absent |
| --- | --- | --- | --- |
| `Variant` | `UiConfigButton` | `UiButtonVariants`: `primary`, `secondary`, `danger`, `ghost` | `secondary`, as before |
| `IconWithLabel` | `UiConfigButton` | `true` draws the `Label` beside the `Icon` | icon-only when `Icon` is set, as before |
| `Disabled` | `UiConfigButton` | `true` draws the button disabled and raises no `activate`; see [Disabling a button](#disabling-a-button) | enabled, as before |
| `Align` | `UiConfigStack` | `UiStackAlignments`: `start`, `center`, `end`, `space-between` | `start`, as before |
| `Gap` | `UiConfigStack` | `UiStackGaps`: `none`, `small`, `medium`, `large` | `medium`, as before |
| `Variant` | `UiConfigStack` | `UiStackVariants.Card` (`card`): a framed section on the theme's card surface | a plain stack |
| `VisibleWhen` | `UiConfigStack` | A `UiVisibleWhen`: the stack shows only while a sibling field holds one of its values; see [Hiding a row](#hiding-a-row) | always shown, as before |
| `Badge` | `UiHeading` | A short tag beside the caption, such as "Unsaved" | the caption alone |

`Accent` keeps its meaning on a plain stack (the fixed dark card described under
[Styled text and cards](#styled-text-and-cards)). On a stack whose `Variant` is `card`, it adds a leading bar
in its colour to the theme card instead. `ConfirmDanger` styles a button's confirmation dialog; use
`Variant = "danger"` to style the button itself. In a menu, either one draws the entry as a danger entry.

```csharp
new UiConfigStack
{
    Key = "footer",
    Direction = "horizontal",
    Align = UiStackAlignments.End,
    Gap = UiStackGaps.Small,
    Children =
    [
        new UiConfigButton { Key = "discard", Label = Strings.Page.Discard() },
        new UiConfigButton
        {
            Key = "save",
            Label = Strings.Page.Save(),
            Icon = "check",
            IconWithLabel = true,
            Variant = UiButtonVariants.Primary,
        },
    ],
}
```

**No fallback is invented.** Like `status`, `menu` and `dialog`, a reader that predates `split`, `list`,
`list-item` or `empty-state` declines the node and draws its explicit `Fallback`, or nothing without one. A
reader that predates the properties ignores them and draws an ordinary button, a plain stack and a heading
without a badge. Give a node a `Fallback` where an older reader matters; Macro Deck's own desktop app always
draws the current types. See [UI model compatibility](/ui/reference/compatibility/#additions-that-moved-no-version)
and the full example in [Integration pages](/ui/views/page/#a-master-detail-page).

## Declining and fallback

```csharp
public Task<IUiSession?> CreateUiSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
    => Task.FromResult<IUiSession?>(null); // the client renders the declared fields
```

| What happens | What the user gets |
| --- | --- |
| You return `null` | The declared fields. Not an error. |
| The provider times out, disconnects or trips a session limit | The declared fields, never an error. |
| The client cannot render your UI model version | The declared fields. Negotiated before any session opens - no session, no slot. |

A client renders one representation, never a mix of both.

## Entry points

A `config` surface names its entry point in `UiConfigSurfaceAttributes.EntryPoint`:

| `UiConfigEntryPoints` | Attributes | Served by |
| --- | --- | --- |
| `IntegrationConfig` (`integration-config`) | `IntegrationId`, `ConfigFlowSessionId` | `IUiConfigFlow.CreateUiSessionAsync` |
| `ActionConfig` (`action-config`) | `ActionId`, `Parameters` | `IUiConfigurableActionDefinition.CreateConfigurationSessionAsync` |
| `FolderViewConfig` (`folder-view-config`) | `FolderId`, `FolderViewId`, `FolderViewConfiguration` | Your `IUiProvider` - see [Folder views](/ui/views/folder-views/) |
| `ScreenSaverConfig` (`screensaver-config`) | `DeviceId`, `ScreenSaverId`, `ScreenSaverConfiguration` | Your `IUiProvider` - see [Screensavers](/ui/views/screensavers/#configuration) |
| `WidgetConfig` (`widget-config`) | `WidgetId`, `WidgetType`, `WidgetData`, `WidgetWidth`, `WidgetHeight` | Your `IUiProvider` - see [Configuring a widget](/ui/views/widget-configuration/) |
| `WidgetSetup` (`widget-setup`) | `WidgetType`, `WidgetData` | Your `IUiProvider` - see [Guided setup](/ui/views/widget-types/#guided-setup) |

Out of process, `MacroDeck.Plugin.Hosting` routes `integration-config` and `action-config` to the flow or
action first; if that target does not exist, serves no tree or declines, it falls through to your
`IUiProvider`s. Folder views and widgets have no declared field list, so their rules differ - see their
pages.

## See also

- [Setup flows](/features/setup-flows/)
- [Actions](/features/actions/)
- [Serving a view](/ui/views/sessions/)
- [Configuring a widget](/ui/views/widget-configuration/)
