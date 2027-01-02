using System.Text.Json;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Infrastructure.Accounts;
using MacroDeckHost.Infrastructure.Adb;
using MacroDeckHost.Infrastructure.Backups.Restore;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Infrastructure.Security.KeyRing;
using MacroDeckHost.Infrastructure.Security.KeyRing.KeyStore;
using Serilog;

namespace MacroDeckHost.Infrastructure.Reset;

public enum PendingResetOutcome
{
	NothingPending,
	Applied,
	Failed,
	Locked
}

public static class PendingResetApplier
{
	internal const string AsidePrefix = ".reset-";

	private const int MoveAttempts = 5;

	private static readonly TimeSpan _moveRetryDelay = TimeSpan.FromMilliseconds(200);
	private static readonly TimeSpan _keystoreDeadline = TimeSpan.FromSeconds(15);

	// Named one by one: the data root can be the install folder or a folder that holds other files.
	public static IReadOnlyList<string> OwnedEntries { get; } =
	[
		"database.db",
		"database.db-wal",
		"database.db-shm",
		"database.db-journal",
		"config",
		"data",
		"keys",
		"plugins",
		"resources",
		"store",
		AccountAvatarCache.DirectoryName,
		Path.Combine("backups", "restore-staging")
	];

	// Downloads without user data. A running adb.exe can hold its folder on Windows, so they may stay.
	public static IReadOnlyList<string> OptionalEntries { get; } =
	[
		AdbPlatformToolsInstaller.DirectoryName,
		"companion-app"
	];

	public static string MarkerPath(IMacroDeckPaths paths)
	{
		return Path.Combine(paths.DataRootDirectory, PendingResetDocument.FileName);
	}

	public static async Task<PendingResetOutcome> ApplyPending(
		IMacroDeckPaths paths,
		Func<IKekStore> createKekStore,
		Func<Guid, Task> removeMcpToken)
	{
		var markerPath = MarkerPath(paths);
		var pending = File.Exists(markerPath);
		if (!pending && AsideDirectories(paths).Length == 0)
		{
			return PendingResetOutcome.NothingPending;
		}

		FileStream lockFile;
		try
		{
			lockFile = new FileStream(Path.Combine(paths.DataRootDirectory, StagedRestoreApplier.LockFileName),
				FileMode.OpenOrCreate,
				FileAccess.ReadWrite,
				FileShare.None);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			if (!pending)
			{
				return PendingResetOutcome.NothingPending;
			}

			if (FindBegun(paths, ReadDocument(markerPath)) is not null)
			{
				throw new IOException("A reset was interrupted and the data directory cannot be locked to finish it",
					e);
			}

			Log.Error(e, "A reset is pending but the data directory cannot be locked; skipping it");

			return PendingResetOutcome.Locked;
		}

		await using (lockFile)
		{
			if (!pending)
			{
				SweepAside(paths);

				return PendingResetOutcome.NothingPending;
			}

			return await Apply(paths, markerPath, createKekStore, removeMcpToken);
		}
	}

	// Throws when the marker cannot be deleted: it would wipe a working installation on a later start.
	public static bool DiscardUnlessLocked(IMacroDeckPaths paths, KeyRingProtectionMode mode)
	{
		var markerPath = MarkerPath(paths);
		if (mode == KeyRingProtectionMode.Locked || !File.Exists(markerPath))
		{
			return false;
		}

		File.Delete(markerPath);
		Log.Warning("The key ring is not locked, so the pending reset was discarded");

		return true;
	}

	private static async Task<PendingResetOutcome> Apply(
		IMacroDeckPaths paths,
		string markerPath,
		Func<IKekStore> createKekStore,
		Func<Guid, Task> removeMcpToken)
	{
		var document = ReadDocument(markerPath);
		var begun = FindBegun(paths, document);
		if (document is null && begun is null)
		{
			Log.Error("The pending reset cannot be read; the installation is left untouched");
			File.Delete(markerPath);

			return PendingResetOutcome.Failed;
		}

		var aside = begun ?? AsidePath(paths, document!.ResetId);
		try
		{
			Directory.CreateDirectory(aside);
			foreach (var entry in OwnedEntries)
			{
				await MoveAside(paths, aside, entry);
			}
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			Log.Error(e, "The reset could not move the data aside; restoring it");
			RollBack(paths, aside);
			TryDelete(markerPath);
			TryDeleteDirectory(aside);

			return PendingResetOutcome.Failed;
		}

		await MoveOptionalEntries(paths, aside);

		if (document is not null)
		{
			await DeleteKeystoreEntry(document, createKekStore);
			await RemoveMcpTokens(document, removeMcpToken);
		}

		// Must throw: a marker that survives would wipe the new installation on the next start.
		File.Delete(markerPath);
		TryDeleteDirectory(aside);
		paths.EnsureDirectoriesExist();
		Log.Warning("The installation was reset");

		return PendingResetOutcome.Applied;
	}

	private static async Task MoveAside(IMacroDeckPaths paths, string aside, string entry)
	{
		var source = Path.Combine(paths.DataRootDirectory, entry);
		var target = Path.Combine(aside, entry);

		// Both exist after an interrupted run: the data already moved, only empty folders came back.
		if (!Exists(source) || Exists(target))
		{
			return;
		}

		Directory.CreateDirectory(Path.GetDirectoryName(target)!);
		for (var attempt = 1;; attempt++)
		{
			try
			{
				Move(source, target);

				return;
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException && attempt < MoveAttempts)
			{
				await Task.Delay(_moveRetryDelay);
			}
		}
	}

	private static async Task MoveOptionalEntries(IMacroDeckPaths paths, string aside)
	{
		foreach (var entry in OptionalEntries)
		{
			try
			{
				await MoveAside(paths, aside, entry);
			}
			catch (Exception e) when (e is IOException or UnauthorizedAccessException)
			{
				Log.Warning(e, "The reset left {Entry} in place", entry);
			}
		}
	}

	private static void RollBack(IMacroDeckPaths paths, string aside)
	{
		foreach (var entry in OwnedEntries)
		{
			var moved = Path.Combine(aside, entry);
			if (!Exists(moved))
			{
				continue;
			}

			var original = Path.Combine(paths.DataRootDirectory, entry);
			if (Directory.Exists(original)
				&& !Directory.EnumerateFiles(original, "*", SearchOption.AllDirectories).Any())
			{
				Directory.Delete(original, true);
			}

			Move(moved, original);
		}
	}

	private static async Task DeleteKeystoreEntry(PendingResetDocument document, Func<IKekStore> createKekStore)
	{
		var identity = new KekStoreIdentity(document.KeystoreService, document.KeystoreAccount);
		try
		{
			// A locked keychain or wallet can hold this call on a password prompt.
			var deleted = await Task.Run(() =>
				{
					var store = createKekStore();

					return (Current: store.Delete(identity), Staged: store.Delete(identity.ForStagedRestore()));
				})
				.WaitAsync(_keystoreDeadline);
			if (deleted.Current == KekStoreStatus.Unavailable || deleted.Staged == KekStoreStatus.Unavailable)
			{
				Log.Warning("The system keystore did not delete the key of the reset installation");
			}
		}
		catch (Exception e)
		{
			Log.Warning(e, "The key of the reset installation could not be deleted from the system keystore");
		}
	}

	private static async Task RemoveMcpTokens(PendingResetDocument document, Func<Guid, Task> removeMcpToken)
	{
		try
		{
			await Task.WhenAll(document.McpTokenIds.Select(removeMcpToken)).WaitAsync(_keystoreDeadline);
		}
		catch (Exception e)
		{
			Log.Warning(e, "Not every MCP token of the reset installation could be deleted from the system keystore");
		}
	}

	private static PendingResetDocument? ReadDocument(string markerPath)
	{
		try
		{
			var document = JsonSerializer.Deserialize<PendingResetDocument>(File.ReadAllBytes(markerPath),
				PersistenceJsonOptions.Default);

			return document is null || document.ResetId == Guid.Empty ? null : document;
		}
		catch (Exception e) when (e is JsonException or IOException or UnauthorizedAccessException)
		{
			Log.Error(e, "Could not read the pending reset");

			return null;
		}
	}

	private static string? FindBegun(IMacroDeckPaths paths, PendingResetDocument? document)
	{
		if (document is null)
		{
			return AsideDirectories(paths).FirstOrDefault();
		}

		var aside = AsidePath(paths, document.ResetId);

		return Directory.Exists(aside) ? aside : null;
	}

	private static string AsidePath(IMacroDeckPaths paths, Guid resetId)
	{
		return Path.Combine(paths.DataRootDirectory, AsidePrefix + resetId.ToString("N"));
	}

	private static string[] AsideDirectories(IMacroDeckPaths paths)
	{
		return Directory.Exists(paths.DataRootDirectory)
			? Directory.GetDirectories(paths.DataRootDirectory, AsidePrefix + "*")
			: [];
	}

	private static void SweepAside(IMacroDeckPaths paths)
	{
		foreach (var directory in AsideDirectories(paths))
		{
			TryDeleteDirectory(directory);
		}
	}

	private static bool Exists(string path)
	{
		return File.Exists(path) || Directory.Exists(path);
	}

	private static void Move(string source, string target)
	{
		if (Directory.Exists(source))
		{
			Directory.Move(source, target);
		}
		else
		{
			File.Move(source, target);
		}
	}

	private static void TryDelete(string path)
	{
		try
		{
			File.Delete(path);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			Log.Error(e, "Could not delete {Path}", path);
		}
	}

	private static void TryDeleteDirectory(string directory)
	{
		try
		{
			ClearReadOnly(directory);
			Directory.Delete(directory, true);
		}
		catch (Exception e) when (e is IOException or UnauthorizedAccessException)
		{
			Log.Warning(e, "Could not delete {Directory}; the next start tries again", directory);
		}
	}

	private static void ClearReadOnly(string directory)
	{
		var options = new EnumerationOptions
		{
			RecurseSubdirectories = true,
			AttributesToSkip = FileAttributes.ReparsePoint
		};
		foreach (var file in new DirectoryInfo(directory).EnumerateFiles("*", options))
		{
			if (file.IsReadOnly)
			{
				file.IsReadOnly = false;
			}
		}
	}
}
