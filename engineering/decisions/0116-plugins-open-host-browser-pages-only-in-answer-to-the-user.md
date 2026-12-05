# ADR 0116: Plugins open host browser pages only in answer to the user

Status: Accepted

## Context

An integration sometimes ends a press in a web page on the computer Macro Deck runs on, for example the
issue a deck button just created in a tracker. ADR 0108 gave a UI session `IUiEventOrigin.OpenUrlAsync`,
which opens a page only on the client that pressed, and only within 10 seconds of a discrete event on that
connection. It cannot serve an action, which has no origin connection, nor a press from a hardware deck,
whose client cannot open links. Built-in integrations have to reach anything they use through the SDK
(ADR 0107), so a host-only shortcut is not an option, and a plugin process could already start a browser
itself, so any rule is user control rather than isolation.

## Decision

- The SDK gains `IIntegrationContext.Browser` (`IHostBrowser`), a default interface member returning
  `UnsupportedHostBrowser.Instance`. `OpenAsync(Uri)` accepts only an absolute `http` or `https` URL and
  answers a `HostBrowserOpenResult` for every refusal; out of process it is the `browser` host API
  (`open`), gated by the manifest permission `host:browser` (`BROWSER_NOT_ALLOWED`), with a per-plugin
  `host.state` push of whether the plugin may open pages.
- A page opens only in answer to the user. The host keeps one registry of grants, keyed by provider id:
  every action that runs, as a flow step (presses, triggers, scripts) or on its own (a test run, an MCP or API
  run), grants its integration one open, and every discrete UI event (press, long press, double press, tap,
  change, adjust, swipe, drag end) dispatched to a provider's session grants that provider one open, from a
  web client that names its acting client and from a device press the host dispatches alike. Reveal,
  pointer and press-start events grant nothing. A grant lasts the same 10 seconds as a client link and is
  consumed by one open; a call without an unexpired grant answers `OutsideInteraction`.
- Grants belong to the provider, not to the call path that earned them: the SDK carries no execution id, so
  other work of the same provider running at that moment, a background poll for example, may use one. It
  still cannot open more pages than the user caused interactions.
- The host refuses while it is locked (`HostLocked`) and hands the URL to the operating system through the
  same opener the calendar's links use. Plugin calls also pay the per-plugin callback throttle and run off
  the session's dispatch loop with at most 4 in flight (`Throttled` in the SDK); built-in integrations are
  bounded by the grant rule alone.
- This amends ADR 0108's link rules: a page may open on the pressing client through the origin, or on the
  computer through the host browser, and both require a user interaction moments before.

## Consequences

- An action that opens a page works from every trigger, including automations nobody watches; the 10 second
  window and the lock check keep such a page in front of a user who just acted or no one at all.
- A plugin compiled against an older SDK never sees the API, an older host answers `CAPABILITY_UNSUPPORTED`
  and pushes nothing, which the SDK reports as `Unsupported`, and an older host installs a manifest that
  declares `host:browser` with the `unknown-permission` warning.
- Enforcing `host:browser` from the start breaks no plugin, because none used the API before.

## References

- [ADR 0107](0107-built-in-integrations-are-built-as-extractable-plugins.md)
- [ADR 0108](0108-ui-events-carry-their-origin-and-config-entries-are-a-plugin-capability.md)
- [Opening web pages on the computer](../../docs/src/content/docs/features/host-browser.md)
