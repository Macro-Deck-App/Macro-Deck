# Authentication and Authorization

Macro Deck 3 separates the trusted desktop transport from untrusted network clients. This document records the security model and invariants; source code remains authoritative for exact token lifetimes, cookie names, endpoint lists, and implementation details.

## Trust model

The desktop UI reaches the host through a dedicated loopback listener and is implicitly authenticated as admin only when the loopback trust predicate succeeds.

Public/LAN clients use normal JWT authentication. Authorization has two coarse scopes:

- `admin` for full configuration access.
- `client` for the public deck/client surface.

Authorization is deny-by-default. Endpoints without explicit wider authorization remain admin-only.

The relevant implementation is under `host/src/MacroDeckHost/Auth/` and `host/src/MacroDeckHost/Api/Controllers/AuthController.cs`.

## Loopback trust

Loopback trust is a transport property, not simply `remote IP == 127.0.0.1`.

A request is trusted only when it arrives through the private listener, satisfies the host's loopback/Host-header checks, and presents the per-launch loopback secret: as a header from the bootstrapper and local tools, or as the session cookie the desktop window obtains through a single-use code. The Host-header restriction is required to prevent DNS-rebinding attacks from turning an arbitrary local browser request into an admin request. See [ADR 0098](../decisions/0098-loopback-trust-requires-a-per-launch-secret.md) for who holds the secret and what it does not defend against.

The desktop window's session cookie is ambient, so a web page open in the user's browser must never borrow it. A request that a browser marks as coming from another site (`Sec-Fetch-Site` of `cross-site` or `same-site`), or, from a browser that sends no `Sec-Fetch-Site`, one whose `Origin` differs from the request's own origin, is not trusted and authenticates like any other client. The loopback listener also never answers with a CORS grant, so a foreign page can neither read its responses nor pass a preflight. The desktop UI is same-origin with the listener, and the `ng serve` proxy keeps it same-origin during development; native callers send neither header and are unaffected.

Public listeners never inherit loopback trust, even when reached through a local address. Transport mechanisms such as ADB reverse tunnels therefore terminate on the public listener and authenticate like any other client.

See [ADR 0003](../decisions/0003-loopback-trust-token-scopes-and-device-identity.md) and [ADR 0030](../decisions/0030-android-usb-connections-over-adb.md).

Resetting the account password (`POST /api/auth/reset-password`) is loopback-only and asks for no current password: sitting at this machine is the proof of ownership, the same as for first-run setup. A network client with an admin token is refused, and the route is excluded from CORS because loopback trust rides on an ambient cookie. A reset revokes every refresh token, refuses every access token issued before it (by its `iat`, in JWT validation and when a WebSocket ticket is redeemed), closes every device's live connection, and voids the pairing code and outstanding enrollment credentials. Known limits: the cutoff of a reset is held in memory, so after a host restart within the access-token lifetime a pre-reset access token is accepted again until it expires (its refresh token stays revoked); an already open WebSocket of a token session without a device keeps its rights until it disconnects; and a login that verified the old password just before the reset can finish after it, as with a password change.

Failed logins are limited per source: a USB-bridged device by its device key, anything else by its full remote address. The bucket ignores the username, because the host has a single account and every spelling of its name is part of the same guess, so five attempts from one source lock that source out, with a lockout that doubles up to a cap. Each attempt is counted before the password is checked and cleared only by a successful login or a password reset, so a parallel burst cannot pass the check more often than the limit, and an attempt that ends in a server error stays counted. Sources that share an address share the bucket: local browser clients and adb-reverse devices all present as 127.0.0.1, and any of them, a web page in the local browser included, can lock that bucket out without knowing the username. Known limit: an IPv6 caller that changes its address within its prefix gets a fresh bucket each time.

Backup download, preparing and discarding a download, checking a backup, import, restore, recovery-key reveal, recovery-key regeneration, recovery-key acknowledgement, and keeping a restored recovery key are loopback-only: each one reads or writes the reusable plaintext secret described below, takes a recovery key in its request, or records what the user decided about the key, so a network client must never reach it. Backup list, create, delete, cancelling a running backup or restore preparation, settings, and recovery-key *state* (whether a recovery key exists, not its value) stay available on the public listener, since they do not expose that content. So does creating a recovery key, but only a trusted loopback caller gets the new key in the response: for a network client the key is created, stays marked as never shown, and has to be revealed on the host computer. Opening the backups folder is loopback-only too, for another reason: it opens a file manager window on the host computer's desktop, which only the person sitting at it should trigger. See [ADR 0047](../decisions/0047-secrets-backups-and-restore.md).

## Sessions after a restore

A restore that includes accounts ends every session, those in the backup and those on this installation. The transaction that swaps the tables deletes all refresh tokens, marks every device's sessions as revoked, and stores the time in the `auth.sessionsEndedAt` preference, from which the host sets the access-token cutoff at start. The token signing key is never taken from an archive: the current one is moved aside and the host creates a new one, so no access token or plugin session token issued before verifies either. A restore that is put back leaves the old signing key and the old tables, and with them the old sessions. The host identity key is restored, because paired clients recognize the installation by it, and it signs nobody in. MCP access tokens are not part of a backup.

A restore of integrations can bring back an earlier backup recovery key. Before the restore the host remembers the id of the key in use, outside of what a restore replaces, and reports the change until the user creates a new key or keeps the restored one.

## JWT clients

Untrusted clients authenticate with short-lived access tokens and refresh credentials managed by the host. Access tokens carry the caller's scope and, when applicable, device identity.

Bearer tokens are the normal API authentication path. The UI WebSocket never accepts a bearer token in its URL: clients first mint a short-lived one-time ticket through the authenticated HTTP endpoint. Safe media requests can use the host-supported cookie path where headers cannot be supplied by browser elements.

Token validation, extraction rules, lifetimes, signing-key persistence, and cookie settings are implemented in the authentication source. Do not duplicate their current literal values here.

## Device identity

A logged-in network client can have persistent device identity so individual clients can be named, listed, signed out, or permanently removed. The trusted desktop UI does not log in and therefore is not represented as a normal authenticated device. Permanent removal revokes every refresh token for that device, pushes session revocation, aborts its live connections, and deletes the registration; an already-issued access token may remain usable until its normal expiry. The removed device id and secret cannot restore the old registration: a later login with them mints a fresh device identity.

Device identity is separate from authorization scope: it identifies a client; it does not grant additional permission.

See [ADR 0003](../decisions/0003-loopback-trust-token-scopes-and-device-identity.md).

## Companion scripts

`GET /api/companion/scripts` and `POST /api/companion/scripts/{id}/run` are client scope, so a signed-in companion device can run scripts from outside the deck, such as from iOS Shortcuts. They are deliberately narrower than the admin `/api/scripts` routes:

- A script that runs on a widget is neither listed nor run, because it needs an owner widget the caller would have to name.
- The listing carries names, descriptions and input definitions, never the flow JSON.
- A run accepts only input values and a client id. The client id is taken as sent, as it is by `POST /api/actions/execute`, and only decides which client "this client" actions reach. The call depth and the owner widget are never taken from the caller, so a client cannot spoof a nested call or aim a script at a widget.
- A run goes through the action execution coordinator: it answers `Accepted` once the run outlasts `CompanionScriptsController.RunBound`, counts towards the coordinator's cap on detached runs, and is stopped by the host shutting down or the coordinator's own time limit, never by the caller dropping the request.
- The answer is the outcome only (`success`, `status`, `error`), not the per-action detail.

This widens client scope on purpose. Before it, a client could only press the widgets an admin had placed; now every client-scope token, the web client's included, can list and run every script that does not run on a widget, including scripts only an automation or another script uses. The maintainer chose this over a per-script opt-in.

## HTTPS and browser security features

The public listener can be configured for HTTPS. Browser features that require a secure context, such as service workers and wake locks, require a certificate the client device actually trusts and an origin covered by the certificate.

Changing between HTTP and HTTPS changes the browser origin, so browser-local state and credentials do not automatically move between them.

See [ADR 0040](../decisions/0040-public-listeners-and-tls.md).

## Security rules for changes

When adding or changing an endpoint:

- Keep the fallback authorization policy restrictive.
- Widen access explicitly only when the client scope requires it.
- Do not use loopback address alone as proof of trusted-desktop intent.
- Keep state-changing cookie authentication paths protected from CSRF by the existing method/scope rules.
- Never return stored credential hashes or reusable plaintext secrets. A full backup archive counts as one: it contains the Data Protection key ring, the auth token signing key, the TLS private key, and every `secret` row.
- Treat access tokens, refresh tokens, plugin credentials, OAuth codes, and authorization headers as secrets in logs.
- Add a security-focused regression test when changing trust selection, scope evaluation, token handling, or credential revocation.

Plugin-process authentication is a separate public protocol contract. See the [plugin protocol documentation](https://docs.macro-deck.app/reference/protocol/) and [ADR 0028](../decisions/0028-plugin-credentials-and-pairing.md).

## Macro Deck Account

Signing in to a Macro Deck Account is separate from the authentication described above. That is the
host's own account, protecting this installation; the Macro Deck Account is a cloud identity the
installation signs in to. Neither grants the other anything, and no claim of the Macro Deck Account is
used to authorize a host request.

Sign-in uses the device code grant. The host requests a device authorization, hands the client the
issuer's verification URI and user code, and polls until the authorization resolves; because the
complete URI already carries the code, the normal path is one confirmation in a browser and nothing
to type. The whole account surface requires the `admin` scope, so the desktop app in its own window
and the desktop UI opened over the public listener are both covered by one policy, while the web
client — which holds a `client`-scope token — is deliberately unaware that Macro Deck accounts exist.
The change notification to admin connections carries no fields, so clients re-read the
session rather than trusting a payload.

Nothing binds the confirmation to the device that asked for it: whoever holds the code can approve it
with their own account, so a code shown on a shared screen signs the installation into whichever
account confirms it.

The refresh token is stored through `ISecretService` and is therefore protected by ASP.NET Data
Protection, never written as plaintext into configuration or data files. The key ring behind that is
itself wrapped by a key held in the platform keystore - the Windows Credential Manager, the macOS
keychain, or the Secret Service over libsecret - and escrowed under the backup recovery key, so a
copy of the data directory no longer carries the material that opens it. Until the recovery key has
been saved, where no keystore is available, and in a portable installation, the ring stays readable on
disk and the host reports that state rather than implying protection it does not have. This is not
specific to the account credential: the same key ring protects every secret in the installation,
which is why the ring itself was protected rather than one credential moved into a keystore.
`IConnectCredentialStore` remains a seam if a per-credential store is ever wanted. See
[ADR 0047](../decisions/0047-secrets-backups-and-restore.md).

Backups never carry the credential: it is removed from the database snapshot before the archive is
written, without leaving bytes in free space, and a backup whose snapshot cannot be cleaned fails.
`connect.` preference keys are refused on restore, so a restored installation — on this
machine or another — comes back signed out. See [ADR 0054](../decisions/0054-connect-session-is-a-host-owned-refresh-credential.md).
