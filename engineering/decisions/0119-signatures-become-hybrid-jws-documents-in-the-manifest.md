# ADR 0119: Signatures become hybrid JWS documents carried in the manifest

Status: Proposed

## Context

Every signature in the trust chain is Ed25519: the root, the issuer, package and registry certificates, the
registry manifest and each package ([ADR 0042](0042-plugin-signing-and-trusted-publishing.md),
[ADR 0096](0096-offline-root-with-an-online-issuer.md)). A sufficiently large quantum computer could forge all
of them. Nothing can be harvested today and forged retroactively, so this is not urgent, but a trust anchor
only helps installations that already ship it, and that lead time cannot be recovered later.

The documents are also our own format. A certificate is a JSON file whose detached signature covers its exact
bytes, so reformatting it breaks it, and a signed package carries up to four extra files: `certificate.json`,
`certificate.sig`, `issuer.json` and `issuer.sig`.

Three facts limit the options:

- Released hosts accept only `ed25519`, and refuse a plugin with an undeclared archive entry. They ignore
  unknown JSON properties, and no canonical digest covers them.
- .NET's ML-DSA comes from the operating system. It is missing on macOS, on older Windows versions and on
  Linux with OpenSSL before 3.5.
- ML-DSA is standardized for JWS in RFC 9964, with the JWK key type `AKP`.

## Decision

### JWS replaces the custom signature and certificate documents

A version 3 signature is a JWS in the general JSON serialization (RFC 7515). A certificate is a JWS too, whose
payload holds what a certificate states today plus its two public keys as JWKs. The chain keeps its shape and
rules: a pinned root, at most one issuer, exactly one key usage, validity evaluated at `signedAt`.

X.509 is not used. It would not make anything quantum-safe, .NET cannot verify ML-DSA certificates on every
supported platform, and the chain rules above would still be ours to enforce.

### Every signature is hybrid

A version 3 JWS carries exactly two signatures over the same payload, `Ed25519` and `ML-DSA-65`, at every
level from the root down. **Both must verify.** A missing, additional, repeated or unknown algorithm makes the
document malformed. Ed25519 stays because ML-DSA implementations are young: a flaw in either one alone does
not break the chain.

The verifier fixes the algorithms and takes each key from the pinned root or the verified parent certificate.
It never selects a key type from `alg` and never follows a key or URL in a header. The protected header of
both signatures carries a `typ` that names the document kind (package, certificate or registry), and the
verifier requires the expected one, so a signature of one kind cannot be replayed as another.

### One manifest property replaces the certificate files

A signed package carries a `signatureV3` object in its manifest: the JWS and its certificate chain. Its payload
holds the package format, the SHA-256 of the existing canonical digest document, and `signedAt`. The canonical
digests do not change. The registry carries the same object in `registry-signature.json`, with the SHA-256 of
the exact registry manifest bytes as its payload.

`signedAt` is now signed, which stops third parties from changing it. A key holder can still choose it, so
revocation stays the control for a compromised key.

### A new hybrid root is pinned before anything needs it

The version 3 root is a new key pair of both algorithms with its own `rootKeyId`, generated and kept offline
like the current one. The current root keeps anchoring only the old format. A version 3 certificate has its
own `certificateId` and the same `subject`, so the publisher pin of
[ADR 0112](0112-a-trusted-plugin-id-stays-with-its-publisher.md) holds across the change.

### Rollout

1. **Ship the verifier and the root.** A host verifies `signatureV3` whenever it is present, and a failure
   refuses the package even if the old signature is valid.
2. **Sign the registry in both formats.** It carries the digest of every Store artifact, so this alone
   protects new Store downloads on updated hosts.
3. **Sign packages in both formats.** The old signature and its files stay for released hosts.
4. **Require version 3**, in an announced release. For the registry this is unconditional. A package with only
   the old signature is refused on install and update unless the hybrid-signed registry lists its digest. An
   installed version admitted earlier keeps launching, for the reason ADR 0096 gives for revocation.
5. **Stop writing the old format** once hosts from before step 1 no longer matter. Only then do the four files
   disappear.

Before step 4, removing `signatureV3` downgrades a package to the old signature. Two ratchets narrow that gap:
once a host has accepted a version 3 signature for a plugin id, or from a registry origin, it refuses one
without it.

## Consequences

- Until step 4, a forged Ed25519 signature still gets a sideloaded plugin admitted if its id was never seen
  with a version 3 signature. The hybrid format protects nothing it is not required for.
- During the transition a signed package gets larger and carries both formats. A version 3 signature with its
  issuer chain is estimated at 20 to 25 KB, almost all of it ML-DSA keys and signatures.
- ML-DSA needs an implementation that behaves the same on every supported platform. NSec has none, so this
  needs a new dependency in `MacroDeck.Signing`, which is published and shared with the Platform. It has to be
  reviewed and approved before this ADR is accepted.
- `MacroDeck.Signing` gains an API for version 3 and keeps the existing one, which is a public contract. The
  verdict for a package refused in step 4 must be distinct from `Unsigned`, so it can never be consented to.
- Revoking a publisher or issuer means listing both its old and its version 3 certificate while both are in use.
- The Platform, its issuer, the offline key tool and the Store registry schemas all have to support version 3
  before step 2. The ML-DSA private keys need the same custody as the Ed25519 ones.
- That released hosts ignore `signatureV3` was read from the 3.0.0 source. Before step 2 it needs a test that
  feeds dual-signed plugins, icon packs, portable archives and a registry to the released verifier.
- When accepted, ADR 0042, ADR 0044 and ADR 0096 each need a note that this one amends them.

## Open questions

- Which ML-DSA implementation to use.
- Whether to pin a second, unused standby root, so that losing or replacing the root needs no app update.
- Which release starts step 4, and how long released hosts from before step 1 are supported.

## References

- [RFC 7515](https://www.rfc-editor.org/rfc/rfc7515), JSON Web Signature
- [RFC 9964](https://www.rfc-editor.org/rfc/rfc9964), ML-DSA for JOSE and COSE
- [RFC 9864](https://www.rfc-editor.org/rfc/rfc9864), which registers `Ed25519` in place of the deprecated `EdDSA`
- [Cross-platform cryptography in .NET](https://learn.microsoft.com/dotnet/standard/security/cross-platform-cryptography#post-quantum-cryptography)
