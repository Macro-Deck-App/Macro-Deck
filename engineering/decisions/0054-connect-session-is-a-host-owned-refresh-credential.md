# ADR 0054: The Macro Deck Account session is a host-owned refresh credential

Status: Accepted

## Context

Macro Deck Account is the first cloud identity the application signs in to. It was called Macro Deck
Connect at first. Names that are stored or sent, such as the `connect.` preference keys and the
`/api/connect` routes, come from that time and stay as they are.

Identity is a self-hosted ZITADEL instance (the platform's own OpenIddict server until issue #811). It
registers Macro Deck 3 as a public OIDC client with no secret and issues short-lived access tokens
alongside a refresh token that rotates on every use. The refresh token's idle and absolute lifetimes are
set in the ZITADEL configuration, outside this repository.

The governing requirement is not the login. It is that a user who has not opened Macro Deck for
several weeks, or who starts it while Identity is unreachable, is not signed out. Refresh failures
are therefore not equivalent: some mean the credential is gone, and some mean the network is.
Treating them alike either signs users out over a transient outage or retries a dead session forever.

Sign-in originally ran Authorization Code + PKCE against a throwaway loopback listener. The client's
redirect URIs are registered without a port, but the host must be the literal `127.0.0.1`, which ties
the flow to the machine running the host: the desktop UI opened over the public listener from another
device would point the callback at *that* device, and the authorization code would never arrive. No
custom URI scheme is registered either, deliberately - desktop scheme ownership can be claimed by
another local application.

The existing integration OAuth path does not fit. It derives its redirect from the *public* listener,
which the user can disable, at a path Identity would reject, and its callback registrations neither
expire nor are single-use. Its `IOAuthSession` is also a public SDK contract with no PKCE members.

## Decision

The session is owned by the host, exposed through one `IAccountSessionService`, and surfaced to
clients as a snapshot. Future cloud features consume that service rather than adding a second login.

Sign-in runs the **device code grant** (RFC 8628). It carries no redirect URI at all, which is what
removes the `127.0.0.1` constraint and lets the desktop UI start a sign-in from wherever it is being
used. The host requests a device authorization, hands the client the issuer's `verification_uri`, its
`verification_uri_complete` and the user code, and polls the token endpoint until the authorization
resolves. Because the complete URI already carries the code, the normal path is one confirmation in a
browser and nothing to type.

The poll is closed over the four answers RFC 8628 §3.5 defines: `authorization_pending` waits,
`slow_down` lengthens the interval, `access_denied` ends the attempt as declined, and `expired_token`
ends it as expired and restartable. `access_denied` means something different here than on the
refresh path, where it means the account is suspended, so the device poll classifies its own errors
rather than sharing that mapping. Everything after the first token pair - rotation, refresh, backoff,
offline handling, suspension, storage and the state machine - is unchanged and shared with the
credential the loopback flow used to produce.

Session state is two orthogonal axes. The status — signed out, signing in, signed in,
reauthentication required, suspended — is the durable identity. Connectivity — ok or offline — is
reachability and is only meaningful while signed in. Refreshing is not a state.

Failure classification is closed and biased toward keeping the session:

- `invalid_grant` is terminal. The credential is deleted and interactive sign-in is required. This
  covers a revoked, reused or expired token, a rotated security stamp from a password or role change
  or an admin sign-out, and a deleted or locked-out account. ZITADEL does not answer `invalid_grant`
  for a dead credential: it answers a 400 `invalid_request` carrying its message key. On the refresh
  grant exactly `Errors.User.RefreshToken.Invalid`, `Errors.OIDCSession.RefreshTokenInvalid` and
  `Errors.User.NotActive` are terminal; every other key, `Errors.Internal` included, is an outage on
  its side and stays transient.
- `access_denied` means the account is suspended. Refreshing **stops** and the credential is
  **kept**, because suspension does not revoke the authorization and must recover when lifted.
  ZITADEL never sends it on a refresh: a locked or deactivated account arrives as
  `Errors.User.NotActive` and is terminal, so this branch is kept but unused.
- Everything else is transient: the session stays signed in, connectivity flips to offline, and the
  credential is never touched.

Rotation is persisted through a single serialized queue. A write that exceeds its budget is left
queued rather than abandoned; abandoning a rotation mid-write is how a session is permanently lost.

The refresh token is stored through `ISecretService`, which protects it with ASP.NET Data Protection.
`IAccountCredentialStore` is a narrow seam so an OS-keychain implementation can replace it without
touching the flow.

The whole account surface - reading the session and the avatar as much as signing in, cancelling and
signing out - requires the `admin` scope. A loopback connection authenticates as admin, so the
desktop app in its own window and the desktop UI opened over the public listener are both covered by
that one policy, and neither needs a loopback-only exception any more. The web client, which holds a
`client`-scope token, reaches none of it: it is deliberately unaware that Macro Deck accounts exist,
rather than being shown an account it cannot act on. The state-change notification broadcast to
clients carries no fields at all; clients re-read the session rather than trusting a payload.

Identity claims are taken only from an ID token that passed validation: its signature against the issuer's
JWKS with an asymmetric algorithm and the key its `kid` names, its issuer, audience, authorized party and
expiry, and on a refresh also its subject, which must be the account that is signed in.

No nonce is checked. A nonce binds an ID token to the authorization request that sent it, and the device
authorization request of RFC 8628 has no such parameter, so there is no value to compare with. A refreshed
ID token repeats the nonce of the original one at most (OpenID Connect Core §12.2), which here is none. A
flow that can send a nonce has to send and check one.

The keys are cached in memory and read again after a day, or earlier when a token names an unknown key, but
then not within five minutes of the last successful read. A failed read keeps the known keys. The keys are
read before the request that needs them, so unreachable keys neither spend a refresh token nor waste a
confirmed sign-in.

A failed validation never ends a session. The rotated refresh token is stored before the ID token that came
with it is validated, because its predecessor is already redeemed. If the ID token is then refused or cannot be
validated, its claims and the access token are not used, and the refresh counts as transient: the account
stays signed in with its last known profile and the refresh is retried. A new sign-in whose ID token is
refused fails, and its tokens are revoked.

Backups never carry the credential. It is removed from the database snapshot before the archive is
written, the snapshot is rebuilt so that no bytes of it stay in free space, and a snapshot that cannot be
cleaned or checked fails the backup. `connect.` preference keys are refused on restore.

The shown state and the held credential always agree. A sign-in that is cancelled, declined or expires while
an account is signed in returns to that account. A completed one replaces it, and the replaced credential is
revoked once the new one is stored. A revocation that fails is repeated while the host keeps
running, but not after a restart.

## Consequences

- Storage is only as strong as the Data Protection key ring. `IAccountCredentialStore` is a seam for
  a per-credential keystore, but the key ring is the shared root of every secret in the installation,
  so protecting *it* is the better fix. That is what
  [ADR 0047](0047-secrets-backups-and-restore.md) does: the ring is wrapped by a key held in
  the platform keystore, and stays readable on disk only where no keystore is available or the
  installation is portable.
- A session survives offline time only within the refresh token's idle lifetime, because the sliding
  window is only re-based by a successful refresh, and never past its absolute lifetime, which forces a
  new sign-in however often the host refreshes. Both come from the ZITADEL configuration.
- Moving the issuer invalidates every stored credential. The store records the issuer next to the
  credential and drops one from another issuer on load, so an update ends in a plain signed-out state
  and the old refresh token is never sent to the new issuer.
- The avatar is proxied from the issuer's public asset route only. ZITADEL keeps the picture URL
  stable when the picture is replaced, so the host versions its cached copy by a hash of the bytes and
  downloads it again hourly while signed in.
- A suspended account needs a retry floor that survives restarts; without one, relaunching the app
  repeatedly becomes an unbounded retry loop by another route.
- Copying a data directory to a second installation gives both the same refresh token. They rotate it
  independently, and the second use is a reuse that revokes the authorization for both.
- A restore comes back signed out, including a same-machine restore.
- The issuer has to publish a new signing key before it signs with it. A key that appears within five minutes
  of the last read is not known yet, and a sign-in completed in that window fails.
- A system clock that is ahead by more than the lifetime of an ID token makes every ID token look expired. The
  session then stays signed in but offline until the clock is corrected.
- Amended, then reverted: a Store tester gate once read JWKS-verified project roles and cached them with
  the credential. The gate is gone, the host no longer requests or reads roles, and a migration drops
  the cached copy. ZITADEL may still assert roles in the ID token; nothing reads them.
- Sign-out revokes this installation's authorization only. Other installations keep their own.
- An admin token is now enough to bind this installation to an account, from anywhere on the network.
  That is the point of the change, and it makes the admin credential the whole boundary; there is no
  second, physical factor behind it any more.
- The user has to confirm on a page that is not the one they started from, and a sign-in can now fail
  in ways the loopback flow could not: declined, or expired before anyone confirmed. Both end in a
  state the UI can restart, and are carried to clients as a closed set of reasons rather than as
  server-rendered text, so each client renders them in its own language.
- Nothing binds the confirmation to the device that asked for it. Whoever holds the code can approve
  it with their own account, so a code shown on a shared screen signs the installation into whichever
  account confirms it.

## References

- [Issue #524](https://github.com/Macro-Deck-App/Macro-Deck/issues/524)
- [Issue #673](https://github.com/Macro-Deck-App/Macro-Deck/issues/673) - the device code grant
  replacing the loopback callback
- [RFC 8628 - OAuth 2.0 Device Authorization Grant](https://www.rfc-editor.org/rfc/rfc8628)
- [ADR 0003 - Loopback trust, token scopes, and device identity](0003-loopback-trust-token-scopes-and-device-identity.md)
- [OpenID Connect Core 1.0 - ID Token validation](https://openid.net/specs/openid-connect-core-1_0.html#IDTokenValidation)
- [RFC 8252 - OAuth 2.0 for Native Apps](https://www.rfc-editor.org/rfc/rfc8252)
