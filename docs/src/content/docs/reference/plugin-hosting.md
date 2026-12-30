---
title: Plugin hosting
description: Build and run an out-of-process .NET plugin with MacroDeck.Plugin.Hosting.
---

```csharp
var plugin = MacroDeckPlugin.CreatePlugin(args)
    .UseMacroDeckLogging()
    .UseLocalization(Strings.LocalizationCatalog)
    .RegisterIntegration<PluginIntegration>()
    .Build();

await plugin.RunAsync();
```

`MacroDeck.Plugin.Hosting` turns a .NET application into an out-of-process Macro Deck plugin. The project
file, manifest and `Program.cs` are on [Project setup](/introduction/manual-setup/). For an integration
compiled into Macro Deck itself, see
[Contributing an integration](https://github.com/Macro-Deck-App/Macro-Deck/blob/main/engineering/development/contributing-integrations.md).

## What the SDK does for you

Protocol negotiation, sessions, reconnection, heartbeats, backpressure, dispatch, cancellation, host
callbacks and the reserved runtime endpoints. Plugin code implements integrations and capabilities, never
a second protocol client.

## Builder API

| Member | Does |
| --- | --- |
| `MacroDeckPlugin.CreatePlugin(args)` / `CreatePlugin()` | Starts a `PluginHostBuilder`, optionally reading configuration from the command line. |
| `RegisterIntegration<T>()` | Registers the integration as a DI singleton plus a handler per capability interface it implements. The only supported door - raw `AddSingleton` is flagged by MDP2004. |
| `RegisterIntegration<T>(Func<IServiceProvider, T>)` | Same, built by a factory. |
| `RegisterCapabilityHandler<T>()` | Adds a handler for one capability kind. |
| `UseLocalization(catalog)` | Publishes the plugin's strings and declares the `localization` capability. The catalog scope must be `plugin:<plugin-id>`. |
| `UseRegistrationMode(mode)` | Forces a [registration mode](#registration-modes) instead of inferring it. |
| `ConfigureServices((ctx, services) => ...)` | Registers services, in the order added. |
| `Configure((ctx, app) => ...)` | Adds middleware, in order, after the SDK's reserved-path middleware. |
| `UseStartup<T>()` | An `IPluginStartup` class for both halves, built once with `ActivatorUtilities`. |
| `Services`, `Configuration`, `Logging`, `Environment`, `WebApplicationBuilder` | The underlying ASP.NET Core builder. |
| `Build()` | Validates locally and returns a `PluginApplication`; throws `PluginConfigurationException` listing every problem. |
| `PluginApplication.RunAsync()` / `StartAsync()` / `StopAsync()` | Runs the plugin. Exposes `Services`, `Configuration`, `Metadata`, `Logger`, `WebApplication`. |

## Registration modes

```csharp
builder.UseRegistrationMode(PluginRegistrationMode.SelfRegistering);
```

| Mode | Started by | Credentials |
| --- | --- | --- |
| `Managed` | The Macro Deck supervisor, for an installed plugin. | Id and secret injected in the environment. The plugin never calls the registration endpoint, never enrolls and persists nothing. |
| `SelfRegistering` | A developer or tooling, on the same machine as the host. | Interactive pairing by default: the plugin requests approval, the desktop app prompts, and the approved secret is stored locally and reused. A Developer token (`EnrollmentToken`) is the headless fallback for CI and unattended setups; it skips the prompt but still needs **Developer Mode** on the host. Not for installed store artifacts. |

Left unset, the mode is inferred: an id plus a secret in configuration means managed. A managed plugin
must not override the host-provided listener; the supervisor observes it through the reserved health
endpoint. See [Authentication](/reference/authentication/).

## What the supervisor injects

A managed launch gets these environment variables. The launcher first scrubs every inherited
`MACRO_DECK_PLUGIN_*` variable and `ASPNETCORE_URLS`. Treat them as host-owned: do not replace the
listener URL or persist credentials for later runs.

| Variable | Option (`MacroDeck:Plugin:*`) | Value |
| --- | --- | --- |
| `MACRO_DECK_PLUGIN_MODE` | `Mode` | `Managed` |
| `MACRO_DECK_PLUGIN_HOST_URL` | `HostUrl` | `http://127.0.0.1:<host port>` |
| `MACRO_DECK_PLUGIN_ID` | `Id` | Plugin id |
| `MACRO_DECK_PLUGIN_SECRET` | `Secret` | Plugin secret |
| `MACRO_DECK_PLUGIN_DATA_DIRECTORY` | `DataDirectory` | Plugin state directory that survives updates and rollbacks |
| `MACRO_DECK_PLUGIN_INSTANCE_ID` | `InstanceId` | New id per launch |
| `MACRO_DECK_PLUGIN_LAUNCH_ID` | `LaunchId` | Launch id, for diagnostics and log correlation only |
| `MACRO_DECK_PLUGIN_HOST_PROCESS_ID` | `HostProcessId` | Host pid |
| `MACRO_DECK_PLUGIN_HOST_STARTED_AT` | `HostStartedAt` | Host start time, UTC round-trip format |
| `ASPNETCORE_URLS` | - | `http://127.0.0.1:<health port>` |

The SDK also reads, but the supervisor does not set: `MACRO_DECK_PLUGIN_ENROLLMENT_TOKEN`
(`EnrollmentToken`), `MACRO_DECK_PLUGIN_STATE_DIRECTORY` (`StateDirectory`, where a self-registering plugin
keeps its credentials), `MACRO_DECK_PLUGIN_PAIRING` (`PairingEnabled`, default `true`) and
`MACRO_DECK_PLUGIN_PAIRING_TIMEOUT` (`PairingTimeout`). `HostUrl` defaults to `http://127.0.0.1:8193`. All
of `PluginHostOptions` binds from `MacroDeck:Plugin`, so `appsettings.json` and the command line work too.
The SDK reads configuration files once at startup and does not watch them, because a file watcher can hold
up a plugin's start for a minute on macOS. To reload them when they change, set
`hostBuilder:reloadConfigOnChange` to `true`: `DOTNET_hostBuilder__reloadConfigOnChange=true` (or the
`ASPNETCORE_` variant) in the environment, or `--hostBuilder:reloadConfigOnChange=true` on the command line.

`macrodeck-plugin run` additionally sets `MACRO_DECK_PLUGIN_BUNDLED_ICON_PACKS` (`BundledIconPacks`) for a
self-registering launch against a real host: `sync` brings the host's copy of the plugin's
[bundled icon packs](/reference/manifest/#bundled-icon-packs) in line when the session starts, `watch`
(with `run --watch`) also resyncs whenever `icon-packs/` or the manifest's `bundledIconPacks` change. The
supervisor never sets it: an installed plugin's bundled packs are imported by the host from its package.
With `--project`, `run` also sets `MACRO_DECK_PLUGIN_BUNDLED_ICON_PACKS_ROOT` (`BundledIconPacksRoot`) to the
project directory; the manifest and the packs are read from there instead of the content root.
See [Bundled icon packs](/cli/run/#bundled-icon-packs).

`HostUrl` is where the plugin connects, for the REST calls and the session socket alike. A stored credential
records the host that issued it, but does not redirect the plugin there: when the two differ (the same Macro
Deck on another port), the plugin connects to `HostUrl` and logs a warning. A different Macro Deck rejects the
credential when the session is opened; on first connect, with pairing on and no enrollment token, the plugin
then pairs again.

## Lifecycle

```
connect -> session established -> InitializeAsync
  resume            -> integrations keep running
  session lost      -> ShutdownAsync -> new session -> InitializeAsync
shutdown requested  -> ShutdownAsync -> process exits
```

- Integrations initialise only after a session exists, because `IIntegrationContext` host APIs need a live
  connection.
- `InitializeAsync` and `ShutdownAsync` may run more than once per process; make them safe across session
  replacement.
- Capability invocations run concurrently. Protect mutable shared state as in any concurrently used ASP.NET
  Core service.

### A switched-off integration stops a managed plugin

When the user switches a managed plugin's integration off, the supervisor shuts the plugin down the same
way as at [shutdown](#what-to-expect-at-shutdown) and does not start it again, including at the next start
of Macro Deck, until the integration is switched back on. Your process then starts fresh and
`InitializeAsync` runs as on any connect.

- An integration that was never configured and that the user never switched off keeps running, because
  its config flow is served by the process. Deleting the last configuration counts as switching off.
- While the integration is switched off, Macro Deck starts the plugin when the user opens its config flow
  and stops it again when the flow is closed, is completed without switching the integration on, or has
  seen no step for 15 minutes.
- Macro Deck keeps the names of your actions, variables and events, your icon and your localization
  catalog from the last run and shows them while the plugin is stopped.
- A self-registering plugin, such as one under `macrodeck-plugin run`, is not supervised and is not stopped.

Do not rely on running while switched off: keep nothing in the process that has to survive a stop.

## What to expect at shutdown

1. Macro Deck requests graceful shutdown over the protocol.
2. The plugin honours cancellation; hosted services and integrations stop.
3. If it has not exited within the grace period (`shutdown.gracefulTimeoutSeconds`), the supervisor kills
   the process.

### A managed plugin exits when its host does

```csharp
builder.Services.Configure<PluginHostOptions>(options =>
{
    options.ExitWhenHostProcessDies = false;
});
```

If the host crashes or is force-killed, no shutdown request is sent and a dropped connection looks the same
as a restart. So a managed plugin watches the host process that launched it and stops itself, as a normal
application stop (hosted services and `ShutdownAsync` run), within a few seconds - the check runs about
every five seconds.

| `ExitWhenHostProcessDies` | Managed | Self-registering |
| --- | --- | --- |
| unset (default) | Watches | Keeps running |
| `true` | Watches | Watches |
| `false` | Keeps running (useful to keep a debugger attached across a host restart) | Keeps running |

The host is identified by pid **and** start time, since pids are reused. If a host does not supply both, as
an older Macro Deck or `macrodeck plugin run` does not, the watch is disabled.

## `IIntegrationContext`

Host capabilities: variables, configuration, deck navigation, scripts, widgets, events, notifications and
action interactions. Out of process these are protocol calls or cached protocol state, so prefer cached or
event-driven designs to tight loops over host APIs. See [Capabilities](/features/) and
[Capability parity](/reference/capability-parity/).

`Storage` is the exception: it never crosses the protocol. The SDK keeps the documents itself under
`integration-data/<plugin id>/` in `DataDirectory`, so they survive updates and rollbacks like the rest of
that directory. A plugin started without a data directory, such as one run outside a supervisor without
`MACRO_DECK_PLUGIN_DATA_DIRECTORY`, reads every key as missing and gets an `InvalidOperationException` from
a write. See [Integration storage](/features/integration-storage/).

### Outgoing HTTP requests

Users can set the User-Agent Macro Deck sends in its network settings, and some services filter on it.
Send `context.Http.UserAgent` with every HTTP request and WebSocket handshake your integration makes, and
read it per request, because the user can change it while the plugin runs. A config flow, which may run
before the integration was ever initialized, gets the same value from `IConfigFlowContext.Http`.

```csharp
public sealed class UserAgentHandler(IHostHttp http) : DelegatingHandler(new SocketsHttpHandler())
{
	protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
	{
		if (request.Headers.UserAgent.Count == 0)
		{
			request.Headers.TryAddWithoutValidation("User-Agent", http.UserAgent);
		}

		return base.SendAsync(request, cancellationToken);
	}
}

// In InitializeAsync:
_client = new HttpClient(new UserAgentHandler(context.Http));
```

Out of process the value comes from the host's `http` `host.state` push, so it is the SDK default,
`MacroDeck/` and the SDK version, until the first push arrives, and always on a Macro Deck that predates the
push. In process it is the live setting. `IHostHttp` is also registered for dependency injection.

### The keyboard layout

`context.KeyboardLayout` answers the keysyms of the Linux keyboard layout Macro Deck reads, so a keyboard hook
names letters by their label, see [The active layout on Linux](/features/events/#the-active-layout-on-linux). Out of
process it comes from the revisioned `keyboard-layout` `host.state` push, sent on registration and on every layout
switch, so it knows no layout until the first push arrives, and never on a Macro Deck that predates the push. It is
the layout of the computer Macro Deck runs on, not of the one the plugin runs on. `IKeyboardLayoutApi` is also
registered for dependency injection.

### The theme

`context.Theme` answers the theme the user chose in Macro Deck and raises `Changed` when it changes, see
[Reading the theme](/ui/concepts/theming/#reading-the-theme). Out of process it comes from the revisioned `theme`
`host.state` push, sent on registration and on every change, so `Current` is `null` until the first push arrives, and
always on a Macro Deck that predates the push. Handlers added through `context.Theme` are released when the
integration shuts down or initializes again. `IThemeApi` is also registered for dependency injection; handlers added
through that one stay until you remove them.

### Pacing calls to Macro Deck

Macro Deck refuses calls past a per-plugin budget with `RATE_LIMITED`, which the SDK surfaces as the
member's own error, for example `UiResourceException` with `RateLimited`. `context.RateLimits` reports
those budgets, so an integration that animates images or writes data in a loop can pace itself instead of
being refused. Each property is a `HostRateLimit` with `Burst` and `PerSecond`, or `null` when this Macro
Deck does not report that budget; a missing budget is unknown, not unlimited.

| Property | Pays for |
| --- | --- |
| `HostCallbacks` | Every call into Macro Deck that no other budget covers, widget data writes included |
| `UiResourceRegistrations` | `UiResources.RegisterAsync` and `RemoveAsync`, and music player artwork |
| `MusicPlayerArtworkRegistrations` | Music player artwork, on top of `UiResourceRegistrations` |
| `WidgetDataWrites` | Writing a stored widget's data, on top of `HostCallbacks` |
| `WidgetTypeRegistrations` | Registering and withdrawing widget types |
| `VideoStreamCalls` | Every video stream provider call: registering, reporting streams and session changes |
| `MessagingCalls` | `IMessageChannel` publish, send and request |

The budgets count calls to Macro Deck, not SDK operations. `RegisterAsync` costs one call, or two when Macro
Deck does not hold the bytes yet, so new images can be registered at half of
`UiResourceRegistrations.PerSecond`; replacing an image by removing it first costs one more. Updating a UI
tree is not charged here. An SVG can still be refused with `RateLimited` while Macro Deck is busy drawing
other SVGs, however you pace; retry it later. The [WebSocket reference](/reference/websocket/#rate-budgets) has the values
and the full list of what each budget charges.

```csharp
// Registers a fresh frame for every tile, spread so the budget never runs dry.
var budget = context.RateLimits.UiResourceRegistrations;
var perFrame = budget is null
	? TimeSpan.FromSeconds(1)
	: TimeSpan.FromSeconds(2.0 / budget.PerSecond);
foreach (var tile in tiles)
{
	await context.UiResources.RegisterAsync(tile.ResourceName, tile.RenderFrame(), "image/png", cancellationToken);
	await Task.Delay(perFrame, cancellationToken);
}
```

Out of process the value follows the current session, so read it when you pace rather than caching it: a
reconnect to an updated Macro Deck can change it, and it is `HostRateLimits.Unknown` until the first session
opens. An integration built into Macro Deck is not held to these budgets, but reports the ones a plugin gets,
so its pacing stays right when it moves out of process. `FakeIntegrationContext.RateLimits` starts with the
real values and can be set in a test.

## Reserved routes

| Route | Answers |
| --- | --- |
| `/_macrodeck/health` | Liveness - as soon as the process serves, regardless of session. |
| `/_macrodeck/ready` | Readiness - only once a session is open. |
| `/_macrodeck/info` | The plugin's metadata and mode. |
| `/_macrodeck/diagnostics` | Connection state, queue depths, capability counts. |

All of `/_macrodeck/*` is reserved (`/_macrodeckery` is not). Do not map routes there: middleware added
with `Configure` runs after the SDK's and cannot answer them, and a constant path there is analyzer error
MDP2005. The plugin's own listener defaults to loopback; exposing custom endpoints to the network is a
separate, explicit security decision.

## Errors and connection loss

| Option | Default | Effect |
| --- | --- | --- |
| `FailFastOnFirstConnect` | `false` | Stop instead of retrying when the host is unreachable at startup. |
| `StopApplicationOnFatalProtocolError` | on when managed, off when self-registering | Stop on an unsupported version, a session replaced by another instance, or repeated authentication failures. |
| `MaxAuthenticationFailures` | `3` (1-100) | Consecutive failures before giving up: socket closes with `4003`, and `401` on the upgrade of a just-issued session token. A stored secret is never discarded automatically. |

Report domain and provider failures through the SDK result types and honour cancellation tokens. Do not
wrap the hosting runtime in a second connection loop.

## Logging

Use normal application logging; `MacroDeck.Plugin.Serilog` forwards Serilog into Macro Deck's log
pipeline. See [Logging](/features/logging/). Never log credentials, OAuth tokens, authorization headers or
other reusable secrets.

## Signing

Signing belongs to packaging and publishing, not the hosting API. Store artifacts are signed server-side by
the Creator Portal; no signing key reaches a plugin author or CI - see
[Publishing to the Store](/guides/publishing/). Check an artifact with [`verify`](/cli/signing/#verify); the
trust model and what the host still does not enforce are in the [security model](/policies/security/).

## The .macroDeckPlugin artifact

A ZIP containing `manifest.json` and the declared platform payload. A development process can run straight
from its build output; installed plugins come as artifacts - create and validate them with
[the plugin CLI](/cli/). Installation and activation policy belongs to the packaging contract and the
installer, not the hosting runtime.

The installer enforces only the Development
[manifest requirement level](/reference/manifest/#requirement-categories). Package and Publication are
tooling-side (`build`, `pack`, `validate`, the Creator Portal), so missing publishing metadata never blocks a
local install.

## Testing

Use `MacroDeck.Plugin.Testing` - see [Testing plugins](/features/testing/) and the
[Conformance suite](/reference/conformance/). Test observable capability behaviour and lifecycle
assumptions, not protocol internals the hosting package owns.

## Related reference

- [SDK reference](/reference/sdk-packages/)
- [Plugin protocol](/reference/protocol/)
- [Manifest](/reference/manifest/)
- [Capabilities](/features/)
- [Compatibility policy](/policies/compatibility/)
