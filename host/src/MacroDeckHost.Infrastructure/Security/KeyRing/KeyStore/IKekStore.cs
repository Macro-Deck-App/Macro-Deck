using MacroDeckHost.Application.Security.KeyRing;

namespace MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;

/// <summary>
/// The outcome of a keystore operation. <see cref="NotFound"/> and <see cref="Unavailable"/> must never
/// be conflated: the first means the entry can be recreated from the escrow, the second means the
/// backend could not answer and nothing may be rewritten - treating a locked keychain as "no entry"
/// would mint a second key encryption key and strand every secret the first one protects.
/// </summary>
public enum KekStoreStatus
{
	Found,
	NotFound,
	Unavailable
}

public sealed record KekStoreAvailability(bool Supported, string? Reason);

public readonly record struct KekStoreReadResult(KekStoreStatus Status, byte[]? Kek, string? Reason)
{
	public bool FromStagedRestore { get; init; }

	public static KekStoreReadResult Found(byte[] kek)
	{
		return new KekStoreReadResult(KekStoreStatus.Found, kek, null);
	}

	public static KekStoreReadResult NotFound()
	{
		return new KekStoreReadResult(KekStoreStatus.NotFound, null, null);
	}

	public static KekStoreReadResult Unavailable(string reason)
	{
		return new KekStoreReadResult(KekStoreStatus.Unavailable, null, reason);
	}
}

public readonly record struct KekStoreWriteResult(bool Stored, string? Reason)
{
	public static KekStoreWriteResult Ok()
	{
		return new KekStoreWriteResult(true, null);
	}

	public static KekStoreWriteResult Failed(string reason)
	{
		return new KekStoreWriteResult(false, reason);
	}
}

/// <summary>
/// Identifies the keystore entry. The account carries the installation id so that two checkouts, or a
/// portable install beside a packaged one, can never write over each other's entry.
/// </summary>
public sealed record KekStoreIdentity(string Service, string Account)
{
	public const string AccountPrefix = "key-ring-kek";

	public static KekStoreIdentity For(string applicationDisplayName, Guid installationId)
	{
		return new KekStoreIdentity(applicationDisplayName, $"{AccountPrefix}:{installationId:D}");
	}

	// The key of a restore that is staged but not applied. It has its own entry, because the key ring on
	// disk still needs the current one until the restore really happened.
	public KekStoreIdentity ForStagedRestore()
	{
		return this with { Account = Account + ":restore" };
	}
}

public interface IKekStore
{
	KeyRingBackend Backend { get; }

	/// <summary>
	/// Probes the backend without mutating it. A backend that is present but cannot answer - a locked
	/// keychain, no D-Bus session - reports unsupported with a reason rather than throwing.
	/// </summary>
	KekStoreAvailability Availability { get; }

	KekStoreReadResult Read(KekStoreIdentity identity);

	KekStoreWriteResult Write(KekStoreIdentity identity, ReadOnlySpan<byte> kek);

	KekStoreStatus Delete(KekStoreIdentity identity);
}
