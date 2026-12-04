---
title: Opening web pages on the computer
description: Open a web page in the default browser of the computer Macro Deck runs on, in answer to one of your actions or a press on your UI, with IIntegrationContext.Browser.
---

An action or a widget sometimes ends in a web page: the issue a button just created, the dashboard of a
service, the article a tile shows. `IIntegrationContext.Browser` (`IHostBrowser`) opens such a page in the
default browser of the computer Macro Deck runs on.

```csharp
public async Task<ActionResult> ExecuteAsync(ActionExecutionContext context)
{
	var result = await _context.Browser.OpenAsync(issueUri, context.CancellationToken);
	return result == HostBrowserOpenResult.Opened
		? ActionResult.Success()
		: ActionResult.Failed("browser-refused", MyStrings.CouldNotOpen());
}
```

To open a page on the phone or browser that pressed one of your UI elements instead, use
[`IUiEventOrigin.OpenUrlAsync`](/ui/views/sessions/#opening-a-link-on-the-client-that-pressed). The two
differ only in where the page appears.

## Only in answer to the user

A page in front of the user that they did not ask for is a nuisance at best and a phishing aid at worst, so
Macro Deck opens one only in answer to the user:

- **An interaction grants one page.** Each time one of your actions starts, as a step of any flow or run on
  its own, and each time a user presses, taps, changes, adjusts, swipes or drops one of your UI elements, on
  a deck or on a device, your integration may open one page within the next 10 seconds. Revealing a view,
  moving the pointer and the start of a press grant nothing.
- **One page per interaction.** A second `OpenAsync` for the same interaction answers
  `OutsideInteraction`, and so does a call later than 10 seconds after it. The grant belongs to your
  integration, not to the code path, so answer the interaction with the page rather than keep it for later
  work.
- **Never while the computer is locked.** A press on a deck must not open a browser on a computer whose user
  stepped away; such a call answers `HostLocked`.
- **Plugins declare `host:browser`.** An installed plugin without it is answered `NotAllowed`; a session
  registered with a developer token or pairing counts as declaring it. An integration built into Macro Deck
  always may. See [the manifest](/reference/manifest/) and
  [the security model](/policies/security/#host-browser).
- **Plugins share their call budget.** Each call from a plugin counts against its
  [callback rate limit](/reference/websocket/#rate-budgets); a call beyond it answers `Throttled`. A built-in
  integration is bounded by the one-page rule alone.

## The contract

- **Only web pages.** `OpenAsync` accepts an absolute `http` or `https` URL and throws `ArgumentException`
  for anything else, such as `file:`, `javascript:` or a relative path, and `ArgumentNullException` for
  `null`. Only cancellation throws otherwise.
- **Every refusal is a result.** `OpenAsync` answers `Opened` when Macro Deck handed the page to the
  operating system, which does not prove a browser window appeared, and otherwise why it did not:
  `Unsupported`, `HostLocked`, `NotAllowed`, `OutsideInteraction` or `Throttled`. Treat a value your
  code does not know as a refusal.
- **`IsSupported`** is `false` when the computer cannot open pages and, for a plugin, when its manifest does
  not declare `host:browser`. `true` does not promise the next call succeeds.

## Older Macro Deck versions and SDKs

A plugin learns `IsSupported` when it registers. A Macro Deck that predates this capability reports
nothing, so `IsSupported` stays `false` and `OpenAsync` answers `Unsupported` without asking it. An
`IIntegrationContext` implemented against an older SDK inherits the same behaviour from
`UnsupportedHostBrowser`, and a plugin built against an older SDK never sees the capability at all.

On the wire this is the [`browser`](/reference/websocket/#browser) host API.

## Testing

In `MacroDeck.Plugin.Testing`, `FakeIntegrationContext.Browser` is a `FakeHostBrowser`, which
`PluginTestHarness` also registers as the plugin's `IHostBrowser`. It records every opened page in
`Opened`; set `NextResult` to a refusal, or `IsSupported` to `false`, to test the other cases.
