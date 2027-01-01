using System.Security.Cryptography;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Infrastructure.Security.KeyRing.Crypto;
using Serilog;

namespace MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;

public static class StagedKek
{
	public static KekStoreReadResult Read(IKekStore store, KekStoreIdentity identity, string? ringKekId)
	{
		var primary = store.Read(identity);
		if (primary.Status == KekStoreStatus.Unavailable || Opens(primary, ringKekId))
		{
			return primary;
		}

		var staged = store.Read(identity.ForStagedRestore());
		if (Opens(staged, ringKekId))
		{
			Wipe(primary);

			return staged with { FromStagedRestore = true };
		}

		Wipe(staged);
		if (staged.Status != KekStoreStatus.Unavailable)
		{
			return primary;
		}

		// Reported as unavailable, not as a wrong or missing entry: only then is the keystore asked again.
		Wipe(primary);

		return staged;
	}

	// The staged entry can still be the only one that opens the key ring on disk, when an earlier start could
	// not move it. It may only be replaced or deleted after that key is in the regular entry.
	public static bool Release(IKekStore store, KekStoreIdentity identity, string? ringKekId)
	{
		var staged = store.Read(identity.ForStagedRestore());
		try
		{
			if (staged.Status == KekStoreStatus.Unavailable)
			{
				return false;
			}

			if (!Opens(staged, ringKekId))
			{
				return true;
			}

			var primary = store.Read(identity);
			var settled = Opens(primary, ringKekId);
			Wipe(primary);

			return settled || store.Write(identity, staged.Kek!).Stored;
		}
		finally
		{
			Wipe(staged);
		}
	}

	// Runs once the key ring on disk is final for this start. Everything that is not proven settled
	// keeps the staged entry, because it can be the only copy of the restored key ring's key.
	public static void Settle(
		IMacroDeckPaths paths,
		IKekStore store,
		KekStoreIdentity identity,
		KeyRingProtectionPlan plan,
		StagedRestoreOutcome restoreOutcome,
		TimeSpan deadline)
	{
		var restoreEnded = restoreOutcome is StagedRestoreOutcome.Applied or StagedRestoreOutcome.Abandoned;
		if (plan.Mode == KeyRingProtectionMode.Locked
			|| !restoreEnded && !plan.KekFromStagedRestore
			|| StagedRestoreApplier.IsPending(paths))
		{
			return;
		}

		var restoredKek = plan.KekFromStagedRestore ? plan.Kek!.ToArray() : null;
		try
		{
			if (!Task.Run(() => Settle(store, identity, restoredKek)).Wait(deadline))
			{
				Log.Warning("The {Backend} keystore did not answer while the key of a restore was put in place; "
					+ "the next start tries again",
					store.Backend);
			}
		}
		catch (AggregateException e)
		{
			Log.Warning(e, "The key of a restore could not be put in place; the next start tries again");
		}
	}

	private static void Settle(IKekStore store, KekStoreIdentity identity, byte[]? restoredKek)
	{
		if (restoredKek is not null)
		{
			try
			{
				var stored = store.Write(identity, restoredKek);
				if (!stored.Stored)
				{
					Log.Warning("The key of a restore could not be put in place ({Reason}); the next start tries again",
						stored.Reason);

					return;
				}
			}
			finally
			{
				CryptographicOperations.ZeroMemory(restoredKek);
			}
		}

		store.Delete(identity.ForStagedRestore());
	}

	private static bool Opens(KekStoreReadResult read, string? ringKekId)
	{
		return read is { Status: KekStoreStatus.Found, Kek: { } kek }
			&& ringKekId is not null
			&& string.Equals(KeyRingKeyDerivation.DeriveKekId(kek), ringKekId, StringComparison.Ordinal);
	}

	private static void Wipe(KekStoreReadResult read)
	{
		if (read.Kek is not null)
		{
			CryptographicOperations.ZeroMemory(read.Kek);
		}
	}
}
