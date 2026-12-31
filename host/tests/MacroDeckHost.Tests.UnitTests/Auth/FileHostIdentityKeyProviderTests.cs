using System.Security.Cryptography;
using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Notifications;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Infrastructure.Auth;
using MacroDeckHost.Infrastructure.Notifications;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Serilog;
using Serilog.Core;
using Serilog.Events;

namespace MacroDeckHost.Tests.UnitTests.Auth;

[TestFixture]
public class FileHostIdentityKeyProviderTests
{
	private TestPaths _paths = null!;
	private EphemeralDataProtectionProvider _protection = null!;
	private InMemoryPreferences _preferences = null!;
	private UserNotificationStore _notifications = null!;
	private ManualTimeProvider _time = null!;
	private ErrorCountingSink _log = null!;

	private string KeyPath => Path.Combine(_paths.KeysDirectory, FileHostIdentityKeyProvider.KeyFileName);

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_paths.EnsureDirectoriesExist();
		_protection = new EphemeralDataProtectionProvider();
		_preferences = new InMemoryPreferences();
		_notifications = new UserNotificationStore();
		_time = new ManualTimeProvider();
		_log = new ErrorCountingSink();
	}

	[TearDown]
	public void TearDown()
	{
		if (File.Exists(KeyPath) && !OperatingSystem.IsWindows())
		{
			File.SetUnixFileMode(KeyPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
		}

		_paths.Cleanup();
	}

	[Test]
	public async Task The_same_key_comes_back_after_a_restart()
	{
		var first = await NewProvider().GetPublicKey();
		var second = await NewProvider().GetPublicKey();

		Assert.Multiple(() =>
		{
			Assert.That(second, Is.EqualTo(first));
			Assert.That(first, Has.Length.EqualTo(65));
			Assert.That(first[0], Is.EqualTo(0x04));
		});
	}

	[Test]
	public async Task The_first_key_on_an_existing_host_is_created_silently_and_recorded()
	{
		await NewProvider().Sign("message"u8.ToArray());

		await Eventually(() => _preferences.Has("identity.issued"));
		Assert.That(_notifications.Snapshot(), Is.Empty, "devices paired before the upgrade are unpinned");
	}

	[Test]
	public async Task A_key_recreated_after_one_was_issued_tells_the_user_to_pair_again()
	{
		await NewProvider().Sign("message"u8.ToArray());
		await Eventually(() => _preferences.Has("identity.issued"));
		File.Delete(KeyPath);

		await NewProvider().Sign("message"u8.ToArray());

		await Eventually(() => _notifications.Snapshot().Count == 1);
		Assert.That(_notifications.Snapshot().Single().Kind, Is.EqualTo(UserNotificationKind.Security));
	}

	[Test]
	public async Task An_unprotectable_key_is_renewed_and_the_old_file_is_kept_aside()
	{
		await File.WriteAllBytesAsync(KeyPath, [1, 2, 3]);

		var publicKey = await NewProvider().GetPublicKey();
		var reloaded = await NewProvider().GetPublicKey();
		await Eventually(() => _notifications.Snapshot().Count == 1);

		var aside = Directory.GetFiles(_paths.KeysDirectory, "host-identity.key.unreadable-*");
		Assert.Multiple(() =>
		{
			Assert.That(aside, Has.Length.EqualTo(1));
			Assert.That(File.ReadAllBytes(aside[0]), Is.EqualTo(new byte[] { 1, 2, 3 }));
			Assert.That(reloaded, Is.EqualTo(publicKey));
			Assert.That(_notifications.Snapshot().Single().Kind, Is.EqualTo(UserNotificationKind.Security));
		});
	}

	[Test]
	public async Task A_renewal_while_the_database_is_locked_is_available_at_once_and_still_announced()
	{
		await File.WriteAllBytesAsync(KeyPath, [1, 2, 3]);
		_preferences.FailingWrites = int.MaxValue;

		var publicKey = await NewProvider().GetPublicKey();

		await Eventually(() => _notifications.Snapshot().Count == 1);
		Assert.Multiple(() =>
		{
			Assert.That(publicKey, Has.Length.EqualTo(65), "no retry interval without a key");
			Assert.That(_notifications.Snapshot().Single().Kind, Is.EqualTo(UserNotificationKind.Security));
			Assert.That(_log.Errors, Is.Zero);
		});
	}

	[Test]
	public async Task A_flag_write_that_hits_a_locked_database_once_is_retried()
	{
		await File.WriteAllBytesAsync(KeyPath, [1, 2, 3]);
		_preferences.FailingWrites = 1;

		await NewProvider().GetPublicKey();

		await Eventually(() => _preferences.Has("identity.issued"));
		Assert.That(_notifications.Snapshot(), Has.Count.EqualTo(1));
	}

	[Test]
	public async Task A_first_key_whose_flag_cannot_be_read_is_announced_rather_than_silent()
	{
		_preferences.FailingReads = int.MaxValue;

		var publicKey = await NewProvider().GetPublicKey();

		Assert.That(publicKey, Has.Length.EqualTo(65));
		await Eventually(() => _notifications.Snapshot().Count == 1);
	}

	[Test]
	public async Task A_host_shutting_down_stops_the_bookkeeping_without_a_database_warning()
	{
		var services = NewServices();
		var provider = NewProvider(services);
		await services.DisposeAsync();

		var publicKey = await provider.GetPublicKey();

		await Eventually(() => _log.Debugs >= 1);
		Assert.Multiple(() =>
		{
			Assert.That(publicKey, Has.Length.EqualTo(65));
			Assert.That(_log.Warnings, Is.Zero);
			Assert.That(_preferences.Has("identity.issued"), Is.False);
			Assert.That(_notifications.Snapshot(), Is.Empty);
		});
	}

	// A stopped host deletes or moves its data directory: bookkeeping still running would write into it.
	[Test]
	public async Task Disposing_waits_for_the_bookkeeping_and_nothing_is_written_afterwards()
	{
		var gate = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_preferences.ReadGate = gate.Task;
		var provider = NewProvider();
		await provider.GetPublicKey();
		await _preferences.ReadEntered.Task.WaitAsync(TimeSpan.FromSeconds(10));

		var disposed = Task.Run(provider.Dispose);
		await Task.WhenAny(disposed, Task.Delay(TimeSpan.FromMilliseconds(200)));
		Assert.That(disposed.IsCompleted, Is.False, "the flag read is still in flight");

		gate.SetResult();
		await disposed;

		Assert.That(_preferences.Has("identity.issued"), Is.False);
	}

	[Test]
	public async Task A_key_the_unreachable_key_isolation_service_cannot_open_is_kept_and_loads_once_it_is_back()
	{
		var original = await NewProvider().GetPublicKey();
		var reachable = false;
		var provider = NewProvider(createKey: () => reachable ? ECDsa.Create() : new UnreachableEcdsa());

		await Assert.ThrowsAsync<HostIdentityUnavailableException>(async () => await provider.GetPublicKey());
		Assert.Multiple(() =>
		{
			Assert.That(File.Exists(KeyPath), Is.True);
			Assert.That(Directory.GetFiles(_paths.KeysDirectory, "*.unreadable-*"), Is.Empty);
		});

		reachable = true;
		_time.Advance(FileHostIdentityKeyProvider.RetryInterval);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await provider.GetPublicKey(), Is.EqualTo(original));
			Assert.That(_notifications.Snapshot(), Is.Empty);
		});
	}

	[Test]
	public async Task A_key_on_another_curve_is_treated_as_unreadable()
	{
		using var p384 = ECDsa.Create(ECCurve.NamedCurves.nistP384);
		var protector = _protection.CreateProtector("MacroDeck.Auth.HostIdentityKey");
		await File.WriteAllBytesAsync(KeyPath, protector.Protect(p384.ExportPkcs8PrivateKey()));

		var publicKey = await NewProvider().GetPublicKey();

		Assert.Multiple(() =>
		{
			Assert.That(publicKey, Has.Length.EqualTo(65));
			Assert.That(Directory.GetFiles(_paths.KeysDirectory, "host-identity.key.unreadable-*"),
				Has.Length.EqualTo(1));
		});
	}

	[Test]
	public async Task An_access_error_is_never_renewed_retried_at_most_every_interval_and_logged_once()
	{
		if (OperatingSystem.IsWindows())
		{
			Assert.Ignore("Unix file modes simulate the access error.");
			return;
		}

		var original = await NewProvider().GetPublicKey();
		File.SetUnixFileMode(KeyPath, UnixFileMode.None);
		var provider = NewProvider();

		await Assert.ThrowsAsync<HostIdentityUnavailableException>(async () => await provider.GetPublicKey());
		_time.Advance(FileHostIdentityKeyProvider.RetryInterval);
		await Assert.ThrowsAsync<HostIdentityUnavailableException>(async () => await provider.GetPublicKey());

		File.SetUnixFileMode(KeyPath, UnixFileMode.UserRead | UnixFileMode.UserWrite);
		await Assert.ThrowsAsync<HostIdentityUnavailableException>(async () => await provider.GetPublicKey(),
			"no new attempt before the interval has passed");

		Assert.Multiple(() =>
		{
			Assert.That(Directory.GetFiles(_paths.KeysDirectory, "*.unreadable-*"), Is.Empty);
			Assert.That(_notifications.Snapshot(), Is.Empty);
			Assert.That(_log.Errors, Is.EqualTo(1));
		});

		_time.Advance(FileHostIdentityKeyProvider.RetryInterval);
		Assert.That(await provider.GetPublicKey(), Is.EqualTo(original));
	}

	[Test]
	public async Task Providers_creating_the_key_at_the_same_time_end_up_with_the_one_on_disk()
	{
		var providers = Enumerable.Range(0, 8).Select(_ => NewProvider()).ToList();

		await Task.WhenAll(providers.Select(provider => Task.Run(async () =>
		{
			try
			{
				await provider.GetPublicKey();
			}
			catch (HostIdentityUnavailableException)
			{
			}
		})));
		_time.Advance(FileHostIdentityKeyProvider.RetryInterval);

		var keys = new List<byte[]>();
		foreach (var provider in providers)
		{
			keys.Add(await provider.GetPublicKey());
		}

		var onDisk = await NewProvider().GetPublicKey();
		Assert.That(keys, Has.All.EqualTo(onDisk), "a key that appeared meanwhile is loaded, never replaced");
	}

	[Test]
	public async Task A_held_lock_makes_an_existing_key_unavailable_until_released_and_then_loads_it()
	{
		var original = await NewProvider().GetPublicKey();
		var provider = NewProvider();

		await using (HoldLock())
		{
			await Assert.ThrowsAsync<HostIdentityUnavailableException>(async () => await provider.GetPublicKey());
		}

		_time.Advance(FileHostIdentityKeyProvider.RetryInterval);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(await provider.GetPublicKey(), Is.EqualTo(original));
			Assert.That(Directory.GetFiles(_paths.KeysDirectory, "*.tmp"), Is.Empty);
			Assert.That(_notifications.Snapshot(), Is.Empty);
		});
	}

	[Test]
	public async Task A_held_lock_keeps_a_missing_key_from_being_created_until_released()
	{
		var provider = NewProvider();

		await using (HoldLock())
		{
			await Assert.ThrowsAsync<HostIdentityUnavailableException>(async () => await provider.GetPublicKey());
			Assert.That(File.Exists(KeyPath), Is.False);
		}

		_time.Advance(FileHostIdentityKeyProvider.RetryInterval);
		var created = await provider.GetPublicKey();

		Assert.That(await NewProvider().GetPublicKey(), Is.EqualTo(created));
	}

	private FileStream HoldLock()
	{
		return new FileStream($"{KeyPath}.lock", FileMode.OpenOrCreate, FileAccess.ReadWrite, FileShare.None);
	}

	[Test]
	public async Task A_signature_verifies_with_the_published_point()
	{
		var provider = NewProvider();
		var point = await provider.GetPublicKey();

		var signature = await provider.Sign("message"u8.ToArray());

		using var verifier = ECDsa.Create(new ECParameters
		{
			Curve = ECCurve.NamedCurves.nistP256,
			Q = new ECPoint { X = point[1..33], Y = point[33..] }
		});
		Assert.That(verifier.VerifyData("message"u8,
				signature,
				HashAlgorithmName.SHA256,
				DSASignatureFormat.Rfc3279DerSequence),
			Is.True);
	}

	private ServiceProvider NewServices()
	{
		return new ServiceCollection()
			.AddSingleton<IAppPreferenceRepository>(_preferences)
			.AddSingleton(TestLocalization.Preferences)
			.BuildServiceProvider();
	}

	private FileHostIdentityKeyProvider NewProvider(ServiceProvider? services = null, Func<ECDsa>? createKey = null)
	{
		return new FileHostIdentityKeyProvider(_protection,
			_paths,
			(services ?? NewServices()).GetRequiredService<IServiceScopeFactory>(),
			_notifications,
			TestLocalization.Resolver,
			_time,
			new LoggerConfiguration().MinimumLevel.Debug().WriteTo.Sink(_log).CreateLogger(),
			createKey ?? ECDsa.Create);
	}

	// Background bookkeeping waits on the fake clock, so each round advances it past any retry delay.
	private async Task Eventually(Func<bool> condition)
	{
		for (var round = 0; !condition(); round++)
		{
			if (round == 500)
			{
				Assert.Fail("The condition was not met.");
			}

			var scheduled = _time.ScheduledCount;
			await Task.WhenAny(_time.WaitForScheduleAsync(scheduled), Task.Delay(10));
			_time.Advance(TimeSpan.FromSeconds(2));
		}
	}

	private sealed class InMemoryPreferences : IAppPreferenceRepository
	{
		public Dictionary<string, string> Values { get; } = [];

		public int FailingReads { get; set; }

		public int FailingWrites { get; set; }

		public Task ReadGate { get; set; } = Task.CompletedTask;

		public TaskCompletionSource ReadEntered { get; } = new(TaskCreationOptions.RunContinuationsAsynchronously);

		public bool Has(string key)
		{
			lock (Values)
			{
				return Values.ContainsKey(key);
			}
		}

		public async Task<AppPreferenceEntity?> GetByKey(string key)
		{
			ReadEntered.TrySetResult();
			await ReadGate;

			lock (Values)
			{
				if (FailingReads > 0)
				{
					FailingReads--;
					throw Locked();
				}

				return Values.TryGetValue(key, out var value)
					? new AppPreferenceEntity { Key = key, Value = value }
					: null;
			}
		}

		public Task SetValue(string key, string value)
		{
			lock (Values)
			{
				if (FailingWrites > 0)
				{
					FailingWrites--;
					throw Locked();
				}

				Values[key] = value;
			}

			return Task.CompletedTask;
		}
	}

	private static DbUpdateException Locked()
	{
		return new DbUpdateException("An error occurred while saving the entity changes.",
			new InvalidOperationException("SQLite Error 5: 'database is locked'."));
	}

	private sealed class ErrorCountingSink : ILogEventSink
	{
		private int _errors;
		private int _warnings;
		private int _debugs;

		public int Errors => Volatile.Read(ref _errors);

		public int Warnings => Volatile.Read(ref _warnings);

		public int Debugs => Volatile.Read(ref _debugs);

		public void Emit(LogEvent logEvent)
		{
			switch (logEvent.Level)
			{
				case LogEventLevel.Error:
					Interlocked.Increment(ref _errors);
					break;
				case LogEventLevel.Warning:
					Interlocked.Increment(ref _warnings);
					break;
				case LogEventLevel.Debug:
					Interlocked.Increment(ref _debugs);
					break;
			}
		}
	}

	private sealed class UnreachableEcdsa : ECDsa
	{
		public override void ImportPkcs8PrivateKey(ReadOnlySpan<byte> source, out int bytesRead)
		{
			throw new CryptographicException("no endpoints") { HResult = unchecked((int)0x800706D9) };
		}

		public override byte[] SignHash(byte[] hash)
		{
			throw new NotSupportedException();
		}

		public override bool VerifyHash(byte[] hash, byte[] signature)
		{
			throw new NotSupportedException();
		}
	}
}
