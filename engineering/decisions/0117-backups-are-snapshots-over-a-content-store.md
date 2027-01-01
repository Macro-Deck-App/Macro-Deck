# ADR 0117: Backups are snapshots over a content store that keeps each content once

Status: Accepted

## Context

[ADR 0047](0047-secrets-backups-and-restore.md) made every backup one self-contained
`.macroDeckBackup` archive. A scheduled backup therefore wrote the whole data folder again every time,
although most of it (icon packs, plugin packages, fonts) never changes: disk use and backup time grew
with the number of backups kept, not with what changed, and every run rewrote gigabytes for nothing.

The properties ADR 0047 set stay required: the provider only ever sees ciphertext, a backup is restored
by coarse component groups at boot, a backup can leave the installation as one file, and a backup made
with one recovery key is unreadable without it.

## Decision

### A backup is a snapshot file plus content it shares with other backups

Backups the host makes live in a store, `backups/store/<storeId>/`, with three kinds of entries:

- `store.json` (and a copy written before it) holds the store key, wrapped under the recovery key.
- `objects/<contentId>` holds one content exactly once, however many files and backups refer to it.
- `snapshots/<time>-<backupId>.macroDeckSnapshot` is one backup: a plaintext manifest and an encrypted
  index that lists every file with its content id, size, hash and component group.

A content id is an HMAC-SHA256 of the file's bytes under a key derived from the store key. It is keyed
so that an id tells nothing about the content to someone who only sees the store, and so that two
stores never share ids. Objects and snapshot indexes are encrypted with the STREAM construction of ADR
0047 under two further keys derived from the store key. All of it goes through
`IBackupStorageProvider`, which became key-addressed for this (prefix listing, write under a given
storage id) and still receives nothing but ciphertext.

Creating a backup reads every file once to compute its id, writes only content the store does not hold
yet, reads what it wrote back, and commits by writing the snapshot file last. Content is reused only
when a committed snapshot of the store refers to it **and** the stored object has a length such a
snapshot recorded for it: a file left behind by an interrupted run is never trusted, it is written again.

### The format lives in SecureSnapshot.NET

The store, the snapshots, the archive and the recovery key text are read and written by the
[SecureSnapshot.NET](https://github.com/Macro-Deck-App/SecureSnapshot.NET) package, which was extracted from
the host. Its [format specification](https://github.com/Macro-Deck-App/SecureSnapshot.NET/blob/main/docs/format.md)
is the reference for every byte on disk and for the cryptographic construction.

What makes the format Macro Deck's own stays here, in `BackupFormat`: the name that separates the derived
keys, the magic, the key prefix, the file extension and the limits. They are part of every backup users
already have, so they never change. The host also keeps what is not format: which files belong to which
component group and may be restored, schedules, retention, storage providers, progress, damage marks and the
staged restore.

### Deleting a backup deletes its snapshot, and content goes when nothing refers to it

Retention and manual deletion remove the snapshot file. A cleanup then removes every object no remaining
snapshot refers to. It runs under the same lease as every other backup operation, so no backup can start
referring to content while it is being removed, and it removes nothing as long as one snapshot of the
store cannot be read: what that snapshot needs is unknown. A store whose last snapshot is gone is
removed whole.

### One store per recovery key

A store belongs to the recovery key that wraps its store key. Regenerating the recovery key starts a new
store with the next backup; the older store stays as it is, its backups keep needing the old key, and it
disappears with its last snapshot. The store key is deliberately **not** re-wrapped under a new recovery
key: that would make backups made before a regeneration readable with a key issued after it, which is
the opposite of what regenerating a key is for. The cost is that the first backup after a regeneration
stores everything once more.

### The archive stays the exchange format

`.macroDeckBackup` (format 1 of ADR 0047) is unchanged and is what leaves and enters an installation.
A download builds one from a snapshot on demand; an import stores the archive as it is. Existing and
imported archives are never converted into the store: they stay restorable and downloadable as files and
age out through retention. Restore, inspect, verify and export read both kinds through one content
source, so the staged boot-time restore of ADR 0047 is untouched.

Because a snapshot no longer has to fit one archive, only its single files are bounded when it is made
and restored. The archive limits apply where an archive is involved: a download refuses a backup whose
content exceeds what an import would accept.

### Damage is found, reported and repaired by the next backup

A backup can be checked: every object it refers to is read back and compared with the recorded hash. An
object that is missing or fails authentication is removed, every snapshot that refers to it is marked
damaged in the list, and the next backup stores the content again when the source file still exists,
which clears the mark. An object that merely cannot be read right now (locked file, unavailable
provider) is neither removed nor called damaged. Damage is never reported as a wrong recovery key, and
a key that is not the backup's own is refused before anything is read. A snapshot whose index cannot be
read, a store whose document is lost and a changed archive are reported as unreadable instead: nothing
a later backup stores brings them back, so the list and the check say so and do not promise a repair.
Checking takes the recovery key of a backup made with another key, and is loopback-only for that reason.

## Consequences

- Disk use and the write time of a backup follow what changed since the store last saw it. Every backup
  still reads and hashes the whole data folder to find out what changed. The list shows the
  size of a backup's content and, separately, what all backups use on disk; the two no longer add up.
- Backups are no longer independent files. Losing one object damages every backup that refers to it,
  which is why checking a backup exists and why a download is the way to keep an independent copy.
- Each new object is flushed to the disk before it is listed in the store. That costs a few milliseconds
  per file, so a first backup of thousands of small files is slower than writing one archive was; the
  progress model counts a cost per new file for the same reason.
- A download is built before it is served, takes the time and temporary space of writing one archive,
  and holds the backup lease while it is built.
- The first backup after a recovery key regeneration is a full one, and two stores exist until the older
  one's last backup is deleted.
- A provider must be able to list by prefix and write under a caller-chosen id. The local provider does;
  a future remote provider has to as well.

## References

- [Issue #1483](https://github.com/Macro-Deck-App/Macro-Deck/issues/1483)
- [ADR 0047](0047-secrets-backups-and-restore.md), whose backup format this revises
- [SecureSnapshot.NET format specification](https://github.com/Macro-Deck-App/SecureSnapshot.NET/blob/main/docs/format.md)
- `host/src/MacroDeckHost.Application/Backups/BackupFormat.cs`
- `host/src/MacroDeckHost.Infrastructure/Backups/Store/`
