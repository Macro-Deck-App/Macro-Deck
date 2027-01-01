using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;

namespace MacroDeckHost.Tests.UnitTests.Security.KeyRing;

/// <summary>
/// A stand-in for a real keystore that can be put into each of the three read states, and that records
/// writes so a test can assert nothing was stored.
/// </summary>
internal sealed class FakeKekStore : IKekStore
{
	private readonly Dictionary<string, byte[]> _staged = [];

	private byte[]? _kek;
	private int _reads;

	public KeyRingBackend Backend { get; init; } = KeyRingBackend.MacOsKeychain;

	public KekStoreAvailability Availability { get; set; } = new(true, null);

	public KekStoreStatus? ReadOverride { get; set; }

	public string? ReadFailure { get; set; }

	public bool WriteFails { get; set; }

	public bool DeleteFails { get; set; }

	public List<KekStoreIdentity> Deleted { get; } = [];

	public ManualResetEventSlim? ReadGate { get; set; }

	public int Writes { get; private set; }

	public int Reads => Volatile.Read(ref _reads);

	public byte[]? Stored => _kek?.ToArray();

	public byte[]? StagedRestore => _staged.Values.SingleOrDefault()?.ToArray();

	public bool StagedUnavailable { get; set; }

	public int StagedCalls { get; private set; }

	private static bool IsStaged(KekStoreIdentity identity)
	{
		return identity.Account.EndsWith(":restore", StringComparison.Ordinal);
	}

	public void Seed(byte[] kek)
	{
		_kek = kek.ToArray();
	}

	public void Forget()
	{
		_kek = null;
	}

	public KekStoreReadResult Read(KekStoreIdentity identity)
	{
		Interlocked.Increment(ref _reads);
		ReadGate?.Wait();

		if (ReadOverride == KekStoreStatus.Unavailable)
		{
			return KekStoreReadResult.Unavailable(ReadFailure ?? Availability.Reason ?? "unavailable");
		}

		if (IsStaged(identity))
		{
			StagedCalls++;
			if (StagedUnavailable)
			{
				return KekStoreReadResult.Unavailable("staged entry unavailable");
			}

			return _staged.TryGetValue(identity.Account, out var staged)
				? KekStoreReadResult.Found(staged.ToArray())
				: KekStoreReadResult.NotFound();
		}

		if (ReadOverride == KekStoreStatus.NotFound || _kek is null)
		{
			return KekStoreReadResult.NotFound();
		}

		return KekStoreReadResult.Found(_kek.ToArray());
	}

	public KekStoreWriteResult Write(KekStoreIdentity identity, ReadOnlySpan<byte> kek)
	{
		if (WriteFails)
		{
			return KekStoreWriteResult.Failed("write failed");
		}

		if (IsStaged(identity))
		{
			StagedCalls++;
			_staged[identity.Account] = kek.ToArray();

			return KekStoreWriteResult.Ok();
		}

		Writes++;
		_kek = kek.ToArray();

		return KekStoreWriteResult.Ok();
	}

	public KekStoreStatus Delete(KekStoreIdentity identity)
	{
		if (DeleteFails)
		{
			return KekStoreStatus.Unavailable;
		}

		Deleted.Add(identity);
		if (IsStaged(identity))
		{
			StagedCalls++;

			return _staged.Remove(identity.Account) ? KekStoreStatus.Found : KekStoreStatus.NotFound;
		}

		var existed = _kek is not null;
		_kek = null;

		return existed ? KekStoreStatus.Found : KekStoreStatus.NotFound;
	}
}
