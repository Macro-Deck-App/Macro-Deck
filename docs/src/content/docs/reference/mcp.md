---
title: MCP server
description: The Model Context Protocol server built into the Macro Deck host - transport, access tokens, the macrodeck-mcp/1 tool contract, how secrets stay out of reach, and the error codes a client sees.
---

The Macro Deck host runs a [Model Context Protocol](https://modelcontextprotocol.io) server so an AI
client - Claude, VS Code or any other MCP client - can read a user's setup, build widgets and flows,
run actions and store secrets **without ever reading a secret value**. This page is the contract for
client and tool authors. The reasoning is in
[ADR 0113](https://github.com/Macro-Deck-App/Macro-Deck/blob/main/engineering/decisions/0113-the-mcp-server-is-an-untrusted-principal.md).

## At a glance

```http
POST /mcp HTTP/1.1
Host: 127.0.0.1:<public port>
Authorization: Bearer mdmcp_<token>
Content-Type: application/json
Accept: application/json, text/event-stream

{"jsonrpc":"2.0","id":1,"method":"tools/call","params":{"name":"catalog","arguments":{"kind":"actions"}}}
```

| | |
| --- | --- |
| Transport | Streamable HTTP at `/mcp` |
| Listeners | The public listener (the port in **Settings > Network**; reachable from the local network only while **Allow AI clients on other devices** is on) and the private loopback listener the desktop app and the Claude Desktop extension use |
| Protocol revisions | `2026-07-28` (stateless, elicitation as multi round-trip results) and `2025-11-25` and earlier (a session with `Mcp-Session-Id`) on the same endpoint |
| Credential | An MCP access token the user creates in **Settings > AI clients** |
| Contract | `macrodeck-mcp/1`, versioned in every tool's `_meta.contractVersion` |

The address is shown in **Settings > AI clients**: `http://127.0.0.1:<public port>/mcp` on the same
computer, or the computer's network address instead of `127.0.0.1` from another one. The public port
only changes when the user changes it. It is plain HTTP, so on an untrusted network a token can be read
in transit; revoke it if that may have happened. When HTTPS is turned on for network connections, the
HTTPS port serves `/mcp` as well.

## Network access

**Allow AI clients on other devices** in **Settings > AI clients** decides whether the public listener
serves `/mcp` to other computers. It is one switch for every token, and `GET /api/mcp/endpoint` reports it
as `networkClientsAllowed`.

- A new install starts with it off. An install that already had a live (not revoked) MCP token when it
  was updated to a version with this switch keeps it on, so existing network clients keep working.
- While it is off, the public listener and its HTTPS port answer `/mcp`, the secret page and the
  confirmation page only for a request from this computer: a loopback peer, a `Host` of `localhost` or a
  loopback address, and no forwarding header (`Forwarded`, `X-Forwarded-For`, `X-Real-IP`). Everything
  else gets `403`. A request a reverse proxy passes on is refused, trusted proxy or not, as long as the
  proxy adds a forwarding header; a proxy on this computer that adds none looks like a local client.
- Turning it off also ends what is already connected from elsewhere: requests in progress are aborted,
  those clients disappear from the connection list, and their requests get `403`. Their old sessions stay
  ended: once the switch is on again they answer `404` and the client initializes a new one. Clients on
  this computer keep their sessions.
- The loopback listener, and with it the Claude Desktop extension, is not affected.

## Access tokens

A token is created, listed, revoked and removed by the user in **Settings > AI clients**. The
plaintext (`mdmcp_` followed by 64 hex characters) is shown once; the host stores only a SHA-256
hash. A token does not expire; revoking it rejects its next request and closes the requests and sessions
it has open.

The token is accepted **only** on `/mcp`:

- It authenticates nothing under `/api` and nothing on the UI or plugin WebSockets.
- An admin, client or plugin credential, and the desktop app's loopback secret, are not accepted on
  `/mcp`.
- A session created with one token cannot be continued with another (`403`).

## Claude Desktop extension and stdio bridge

For clients that start a local stdio server instead of speaking HTTP, the Macro Deck desktop app's own
executable doubles as a bridge:

```sh
MACRODECK_MCP_TOKEN=mdmcp_<token> <Macro Deck executable> mcp
```

It reads newline-delimited JSON-RPC on stdin, forwards it to `/mcp` with the token as bearer credential,
and writes the responses and server requests (elicitations included) to stdout. Diagnostics go to stderr.

- It never starts Macro Deck or opens a window. It finds the running host through the loopback port file
  in the app's configuration directory, and sends the token only after that host proved the desktop app's
  loopback secret. Nothing depends on `TMPDIR`, which Claude Desktop does not pass on.
- When the session is lost (the host restarted, also on another port), it re-initializes with the
  client's original `initialize` and replays a request only when it provably never reached the host. A
  request that was in flight is answered with a JSON-RPC error instead, so a tool call never runs twice.
- Instead of `MACRODECK_MCP_TOKEN`, `MACRODECK_MCP_TOKEN_ID=<token id>` makes it read the token from the
  operating system's credential store, where Macro Deck saved it for the Claude Desktop extension.
  `MACRODECK_MCP_TOKEN` wins when both are set.
- Without a host, with a rejected token (`401`) or while `/mcp` is unavailable (`404`), every request
  gets a JSON-RPC error that says so, in the operating system's language. Without either variable, or
  when no token is stored for that id, it exits with status 2.
- For development, a host started without the desktop app can be reached by setting both
  `MACRODECK_HOST_PORT` and `MACRODECK_LOOPBACK_SECRET_FILE` (a file holding that host's loopback secret).
  The pair is honoured only because the environment comes from the user's own client configuration, and
  the port still has to prove that secret before the token is sent. Setting only one of them has no
  effect.

**Download for Claude Desktop** in **Settings > AI clients** builds a
[Claude Desktop Extension](https://github.com/modelcontextprotocol/mcpb) (`.mcpb`, manifest version 0.3)
of type `binary`, with the Macro Deck icon, that runs this bridge from the installed app. Its `env` holds only
`MACRODECK_MCP_TOKEN_ID`; the token itself never goes into the file. It is offered on macOS and Windows
when the host was started by the installed desktop app, and not in a portable installation. The admin
endpoint behind it is `POST /api/mcp/tokens/{id}/claude-desktop-extension` with
`{ "token": "<plaintext>" }`; it answers `application/zip`, or the settings' JSON error body with
`invalid_token`, `token_revoked`, `extension_unavailable` or `secure_store_unavailable`.
`GET /api/mcp/endpoint` reports whether it is offered in `extensionAvailable`.

Before it answers, the host has the desktop app's executable save the token: on macOS as a generic
password in the login keychain, never synchronized, created by that executable so the bridge reads it
without a prompt; on Windows as a local-machine generic credential in Credential Manager, its value
additionally DPAPI-protected for the current user. The entry is keyed by the token id and per build
channel, so downloading again for the same token replaces it. `mcp-token store|delete <id>` is the
host's internal call for this, not an interface for clients. Revoking or deleting the token deletes
the entry. Nothing else does: an entry stays for every token whose extension was downloaded (even if the
file was never saved or the extension was removed) until that token is revoked, and when the token
disappears without a revoke, for example through a backup restore.

## Browser and DNS-rebinding protection

Every request to `/mcp`, the secret page and the confirmation page is refused unless:

| Check | Refusal |
| --- | --- |
| On the loopback listener: it comes from a loopback address | `404` |
| On the loopback listener: `Host` is `localhost` or a loopback address | `403` |
| `Origin` is absent or the listener's own origin, and `Sec-Fetch-Site` is absent, `same-origin` or `none` | `403` |
| On the public listener while [network access](#network-access) is off: it comes from this computer | `403` |

Native MCP clients send no `Origin`, so they pass. A web page in a browser cannot reach the endpoint,
neither through the network address nor through a hostname that resolves to this computer. On the
public listener the MCP token is the only credential; while network access is on, nothing else limits
which computer connects.

While the host's key ring is locked, `/mcp` and the secret page are not mapped and answer `404`.

## Secrets

No tool returns a secret value, and none can make the host decrypt one on the client's behalf.

- Secrets appear only as references: `{"$secret":"<id>"}`. A parameter marked `secret: true` in the
  catalog takes such a reference as its value.
- There is no tool for revealing a secret, exporting with secrets, backups, the backup recovery key,
  integration configuration or the key ring.
- `set_secret` asks the user to type the value into a Macro Deck page in their browser (URL-mode
  elicitation). The value never passes through the client; the tool returns only the new reference.

## Tools

Tool names, argument names and result fields are the contract. Titles and descriptions are English
contract text: the model reads them, and localizing them would change the contract with the host's
language. A field may be added to a result; nothing is removed or changes meaning within
`macrodeck-mcp/1`.

Errors are tool results with `isError: true` and a text of the form `CODE: message`.

### catalog

Read-only. What can be built.

| Argument | Type | |
| --- | --- | --- |
| `kind` | `actions` \| `events` \| `widgetTypes` \| `theme` | Optional; the first three when omitted |
| `integrationId` | string | Optional; only entries of this integration or provider |

Result: `{ contractVersion, actions?, events?, widgetTypes?, theme? }`.

- `actions[]`: `{ integrationId, actionId, integration, name, description, riskCategory, policy, parameters[] }`.
  `riskCategory` is the action's declared category (`none`, `scripts`, `programs`, `input`, `network`,
  `files`, `power`); `policy` is what the [action policy](#action-policy) does with it right now: `allow`,
  `ask-first` or `off`.
- `events[]`: `{ id, providerId, provider, name, description, deliveryKind, configurationParameters[], payloadParameters[] }`
- `widgetTypes[]`: `{ type, providerId, name, description, defaultData, dataSchema }`
- `theme`: `{ colors[], derivedColors, accent[], elevations[], metrics, layout, icons[], imageSlots[], imageFits[], modes[], baseThemes[], example }`,
  everything a theme document can set. `metrics` gives the range of each size, `layout` the choices of each
  layout option, `baseThemes` the themes a document can extend. `example` is a document `apply_changes`
  accepts as it is. What each part changes is described in [Themes](/guide/themes/#make-your-own-theme).
- `parameters[]`: `{ name, type, label, description, required, secret, default, options[]?, children[]? }`.
  `default` is always `null` for a secret parameter.

Names and descriptions are in the language the user chose in Macro Deck.

### list

Read-only.

| Argument | Type | |
| --- | --- | --- |
| `entity` | `profiles` \| `folders` \| `widgets` \| `automations` \| `scripts` \| `variables` \| `iconPacks` \| `icons` \| `themes` | Required |
| `profileId` | string | Optional; folders or widgets of this profile |
| `folderId` | string | Optional; widgets of this folder |
| `iconPackId` | string | Optional; icons of this icon pack |
| `search` | string | Optional; icons with this text in their name |
| `offset`, `limit` | number | Optional; the part of the matching icons to return. `limit` is 1 to 500, 100 by default |

Result: `{ entity, items[], total? }`. Automations and scripts are listed without their flows, themes without
their document; use `get`. `total` is there for icons and counts every match.

- `iconPacks`: `{ id, name, description, author, version, readOnly, isDefault, iconCount }`. Packs from the Store
  or a plugin are `readOnly`.
- `icons`: `{ id, iconPackId, name, readOnly, state, error, isAnimated, width, height, reference }`. `reference` is
  what widget data takes as an icon, for example as the `icon` of a button. `state` is `ready` once the icon can be
  shown.
- `themes`: `{ id, name, author, version, description, builtIn, inUse, storePackageId? }`. `storePackageId` is set for a
  theme installed from the Store.

### get

Read-only.

| Argument | Type | |
| --- | --- | --- |
| `entity` | as for `list` | Required |
| `id` | string | Required |

Result: `{ entity, item, secretBlocks[] }`. A widget carries its `data` (including action flows), an
automation or a script its `flows`. A theme carries its `document`, what it sets itself, and `resolved`, every
value it ends up with. `secretBlocks[]` is `{ blockId, approved }` for every block that uses a
secret: a block the user has not approved yet does not run its secret. Error `NOT_FOUND` when there is no
such entry.

### set_secret

| Argument | Type | |
| --- | --- | --- |
| `kind` | `password` \| `secret` | A password can later be shown to the user in Macro Deck; a secret never |
| `label` | string, 1-100 characters | What the user sees on the page |

The client must declare the `elicitation.url` capability. The host sends a URL elicitation for a
one-time page `<origin>/mcp/secret-entry/<id>`, valid for 10 minutes and for one
submission. After the user accepted and saved the value, the result is
`{ secret: { "$secret": "<id>" }, kind, label }`.

`<origin>` is the scheme and address the client reached the host on, so the page opens on the computer
the client runs on. Over the public listener the value travels like the token: plain HTTP within the
local network.

| Code | When |
| --- | --- |
| `ELICITATION_UNAVAILABLE` | The client does not support URL elicitation |
| `SECRET_ENTRY_DECLINED` | The user declined to open the page |
| `SECRET_ENTRY_EXPIRED` | The page was not submitted in time, or the request is no longer valid |

### add_image

Hands the host a picture for an icon or a theme: SVG, PNG, JPEG, WebP or GIF, recognized by its content.

| Argument | Type | |
| --- | --- | --- |
| `svg` | string | The picture as SVG text, up to 2 MiB |
| `base64` | string | The picture file as Base64, up to 2 MiB |

Result: `{ imageId, uploadUrl, expiresAt }`. With neither argument the picture is still missing, and
`uploadUrl` is a one-time link, `<origin>/mcp/upload/<id>`, valid for 10 minutes:

- the client sends the raw file with `PUT` and gets `{ imageId, expiresAt }`, or `{ error: { code, message } }`
  with status `400`, `404` or `413`;
- or the user opens the link in a browser and chooses a file there.

A file sent this way can be up to 64 MiB. A picture that cannot be used leaves the link open for another try.
The link itself is the permission to upload, so it needs no token; it follows the same `Origin` and
[network access](#network-access) rules as `/mcp`.

An `imageId` works only for the token it was made for, for one hour. A token can hold 100 pictures and 256 MiB
at a time. Revoking the token removes its pictures and links.

The host never reads a file path and never downloads an address a client names, also not one inside an SVG:
such a reference draws nothing. Error `INVALID_IMAGE` when the picture cannot be used, `UPLOAD_UNAVAILABLE` when
no link can be made.

### view_image

Read-only. Returns a picture as an MCP image block (`image/png`), an animation as its first frame.

| Argument | Type | |
| --- | --- | --- |
| `kind` | `icon` \| `themeImage` \| `image` | Required |
| `id` | string | The icon id, the file name in a theme document, or the `imageId` from `add_image` |
| `size` | number, 16-1024 | Optional; the longest edge in pixels, 256 by default |

### apply_changes

Writes a batch of changes. Everything is validated before anything is written; with `dryRun` nothing is
written at all.

| Argument | Type | |
| --- | --- | --- |
| `changes` | array, 1-100 | `{ op, entity, id?, ref?, data? }`, applied in order |
| `dryRun` | boolean | Validate only, and list what would need the user's confirmation |

| `entity` | `create` data | `update` data | `delete` |
| --- | --- | --- | --- |
| `profile` | `name`, `defaultRows`, `defaultColumns` | same | not supported |
| `folder` | `profileId`, `name`, `parentId` | `name`, `rows`, `columns` | yes, with its widgets |
| `widget` | `folderId`, `type`, `positionX`, `positionY`, `width`, `height`, `data` (object) | same, except `folderId` | yes |
| `automation` | `name`, `description`, `enabled`, `flows` (array) | same | yes |
| `script` | `name`, `description`, `flows` (array), `inputs`, `runsOnWidget` | same | yes |
| `variable` | `name`, `scope` (`global`, `script`, `automation`), `scopeRefId`, `type`, `value` (string, number or boolean) | `value` | yes |
| `iconPack` | `name`, `description`, `author` | same | yes, with its icons |
| `icon` | `iconPackId`, `name` and one of `svg`, `base64`, `imageId` | `name` | yes |
| `theme` | `name`, `document` (object), `copyOf`, `use` | `name`, `document`, `use` | yes |

A `create` may carry `ref`, for example `"r1"`. A later change of the same batch names that object as
`"@r1"` in any id field, including ids inside widget data and flows. Moving a widget to another folder,
and changing an object created in the same batch, are not supported in `macrodeck-mcp/1`.

Result: `{ valid, applied, batchId?, problems[], confirmations[], createdIds, reused? }`, where
`problems[]` is `{ index, path, code, message }` and `confirmations[]` is `{ index, kind, detail }`.
If any change fails while the batch is applied, the changes already applied are reverted and
`applied` is `false`.

Icon packs and icons:

- Packs from the Store or a plugin cannot be changed (`READ_ONLY`), and the default pack cannot be deleted.
- A pack holds the same picture once. Adding it again returns the icon that is already there: `reused[]` is
  `{ id, name }` for each of them, and `undo` leaves them alone.
- The host waits up to 30 seconds for new icons to be processed. A picture that turns out to be unusable reverts
  the batch with `INVALID_IMAGE`; an icon that needs longer stays and appears once it is ready.

Themes:

- `document` is a theme as JSON, as `get` returns it and the `example` in `catalog` shows it. `id` and
  `schemaVersion` can be left out: the host makes the id.
- `copyOf` starts from another theme. A copy of a built-in theme extends it.
- On `update`, `document` is a JSON merge patch (RFC 7396): what it does not name stays, `null` removes a value.
- A picture is named by its `imageId` where a theme file names a file: in `icons`, `preview` and
  `variants.<mode>.images.<slot>.file`. Theme pictures can be up to 8 MiB each and 30 MiB per theme.
- A value the host cannot use fails the batch with its path, unlike a theme file the user imports, where it is
  skipped.
- `use: true` switches Macro Deck to the theme. It is the only change a built-in theme or one from the Store accepts;
  every other is refused with `READ_ONLY`. A copy of a Store theme can be changed.

Rules the batch is checked against:

- Every action block that is new or changed against the stored version is checked against the
  [action policy](#action-policy): a provider turned off fails the batch with `PROVIDER_BLOCKED`, one
  that asks first makes the host ask the user once (see [Action policy](#action-policy)) before
  anything is written. This also covers blocks the host runs on its own later: timers, schedules, calendars and
  widget states.
- A `{"$secret":"<id>"}` reference is accepted only if this client created the secret with
  `set_secret` (or the block is unchanged), otherwise `FOREIGN_SECRET_REF`.
- Writes are made as an untrusted writer: a block that uses a secret stays inactive until the user
  approves it in Macro Deck.
- Changing a variable that an approved secret-using block reads asks the user first
  (`protected-variable`), whether the change is a variable `update` or a new or changed block whose
  parameter names that variable. A new or changed block that calls a script with an input an approved
  secret-using block reads asks too (`steering-value`).

### undo

| Argument | Type | |
| --- | --- | --- |
| `batchId` | string | Optional; by default the newest batch of this client that is not undone |

Reverts a batch: created objects are deleted, changed ones get their previous state back, deleted ones
come back with their original ids and their secrets. An object changed after the batch is left as it is
and reported as `ENTITY_CHANGED_SINCE`. A restored folder becomes the start folder again only while the
profile still has the start folder the batch left; a start folder picked after the batch stays and is reported
the same way. Deleted icons come back with their pictures. A theme goes back to its previous values, and a switch
to another theme is undone only while that theme is still in use. Result: `{ undone, batchId, problems[] }`.

The host keeps the last 20 batches of all clients that delete nothing. Batches that delete something
are kept apart and are not pushed out by those: the last 100 of them, each for up to 30 days, so an
`undo` with its `batchId`, or the default `undo` once newer batches are undone, can still bring back a
deletion from weeks ago. Restoring a backup clears both.

### run_action

| Argument | Type | |
| --- | --- | --- |
| `integrationId`, `actionId` | string | From `catalog` |
| `parameters` | object | Values by parameter name |

Result: `{ status, errorCode, message, durationMs }`. The [action policy](#action-policy) applies. A
secret parameter takes only a reference this client created, and the action receives it unresolved.

### run_script

| Argument | Type | |
| --- | --- | --- |
| `scriptId` | string | From `list` |
| `inputs` | object | Values by input name |

Every action the script would run, through nested scripts too, is checked against the action policy. An
input that an approved secret-using block reads asks the user first (`steering-value`).

### trigger_event

| Argument | Type | |
| --- | --- | --- |
| `eventId` | string | From `catalog`; scheduled events cannot be triggered |
| `parameters` | object | Payload values by name |

Result: `{ triggered, queuedTriggers }`. Every action of the automations and widget triggers listening to
the event is checked against the action policy, and payload values that an approved secret-using block
reads ask the user first.
A number payload value that is not finite (`NaN`, `Infinity`, or a number beyond the range of a 64-bit
float) is refused with `VALIDATION_ERROR` and nothing is triggered.

## Action policy

The user sets, per provider, whether an AI client may run its actions directly (**Allow**), must ask
first (**Ask first**), or may not run them at all (**Off**), in **Settings > AI clients**. By default:

- a built-in action asks first when it declares a
  [risk category](/features/actions/) (`IActionDefinition.RiskCategory`): scripts, programs and
  commands, keyboard and mouse input, network requests, files, power. Every other built-in action is
  allowed;
- every action of a plugin provider asks first, whatever it declares, and so does any provider or action
  the host does not know right now.

If the stored policy cannot be read, every provider is treated as **Off** until the user saves it again.

Asking first, and the confirmations for protected variables and steering values, use form elicitation
in the client when it declares `elicitation.form` (or an empty `elicitation` capability). A client that
declares only `elicitation.url` gets a URL elicitation for a one-time Macro Deck page
`<origin>/mcp/confirm/<id>` instead, with the same guards as the secret page, valid for 5 minutes and
for one answer. The page names the token, the
actions with their provider, for run_action also its values (secret values only as "a secret"), and offers **Allow** and
**Decline**; once it is answered the host sends `notifications/elicitation/complete`. The answer is bound
to that exact call either way.

A client that declares neither, such as Claude Desktop, is asked in Macro Deck itself. The desktop app
shows the same lines in a dialog, with an entry in its notifications and an operating system
notification. The question can only be answered in the desktop app on the same computer: the host
refuses the answer from any other connection, an MCP token included.

- The host holds the call for up to 45 seconds. An answer in that time lets the call go on, or ends it
  with `CONFIRMATION_DECLINED`.
- Without an answer the call returns `CONFIRMATION_PENDING`, and the question stays open for 5 minutes.
  Once the user allowed it, the same tool called again with the same arguments runs once without asking
  again. The order of the arguments does not matter; other arguments ask again.
- When the question asks only about actions, the dialog also offers **Always allow these actions for
  `<token>`**. From then on those actions run for that token without asking, and its `catalog` reports
  them with `policy: "allow"`. A provider set to **Off** still blocks them. The user removes them under
  **Settings > AI clients**, and revoking the token removes them too.

| Code | When |
| --- | --- |
| `CONFIRMATION_DECLINED` | The user said no, did not open the page, or did not answer in time |
| `CONFIRMATION_PENDING` | The client cannot ask, and the user has not answered in Macro Deck yet. Call the same tool again with the same arguments once they did |
| `CONFIRMATION_UNAVAILABLE` | Part of `macrodeck-mcp/1`, but no longer returned: a client that cannot ask is asked in Macro Deck instead |

## Variables and attribution

While an action runs for an MCP client, and for 30 seconds after, a write by that action's provider to a
variable that an approved secret-using block reads is refused with `VARIABLE_APPROVAL_REQUIRED`, unless the
user confirmed that variable for this call. Writes are attributed by provider, so a write the same
provider makes for another reason in that window is refused too, and a write an action makes after the
30 seconds is not attributed.

### Common error codes

| Code | When |
| --- | --- |
| `INVALID_ARGUMENT` | An argument is missing or out of range |
| `NOT_FOUND` | No entry with that id |
| `PROVIDER_BLOCKED` | The action's provider is turned off for AI clients |
| `FOREIGN_SECRET_REF` | A secret reference this client did not create |
| `CONFIRMATION_DECLINED`, `CONFIRMATION_PENDING`, `CONFIRMATION_UNAVAILABLE` | See [Action policy](#action-policy) |
| `VARIABLE_APPROVAL_REQUIRED` | See [Variables and attribution](#variables-and-attribution) |
| `REF_UNRESOLVED`, `ACTION_NOT_FOUND`, `PARAMETER_REQUIRED`, `EVENT_NOT_FOUND`, `WIDGET_TYPE_NOT_FOUND`, `INVALID_DATA`, `UNSUPPORTED`, `APPLY_FAILED`, `ENTITY_CHANGED_SINCE`, `READ_ONLY`, `INVALID_IMAGE`, `STILL_PROCESSING` | Problems reported by `apply_changes` and `undo` |

## See also

- [Security model](/policies/security/#mcp-clients) - where an MCP client sits in the trust model.
- [Compatibility policy](/policies/compatibility/) - what `macrodeck-mcp/1` promises.
- [MCP specification](https://modelcontextprotocol.io/specification) - transport, elicitation and
  multi round-trip requests.
