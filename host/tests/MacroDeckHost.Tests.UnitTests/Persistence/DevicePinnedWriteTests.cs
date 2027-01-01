using MacroDeckHost.Application.Auth;
using MacroDeckHost.Application.Devices;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Infrastructure.Persistence.Repositories;
using MacroDeckHost.Tests.UnitTests.Auth;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Tests.UnitTests.Triggers;
using Microsoft.Data.Sqlite;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Persistence;

[TestFixture]
[NonParallelizable]
public class DevicePinnedWriteTests
{
	private string _dataDir = null!;
	private string? _previousDataDir;
	private MacroDeckPaths _paths = null!;

	[SetUp]
	public void SetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		_paths = new MacroDeckPaths();
		_paths.EnsureDirectoriesExist();
		DatabaseMigrationHelper.MigrateDatabase(_paths);
	}

	[TearDown]
	public void TearDown()
	{
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		SqliteConnection.ClearAllPools();

		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[Test]
	public async Task Pinning_from_a_long_lived_scope_keeps_edits_made_elsewhere_meanwhile()
	{
		var id = Guid.NewGuid();
		await using (var seed = new DatabaseContext(Log.Logger, _paths))
		{
			seed.Devices.Add(new DeviceEntity
			{
				Id = id,
				SecretHash = string.Empty,
				Name = "Old name",
				ClientType = DeviceClientType.WebClient,
				StartupProfileId = "profile-old"
			});
			await seed.SaveChangesAsync();
		}

		await using var contextA = new DatabaseContext(Log.Logger, _paths);
		var repositoryA = new DeviceRepository(contextA);
		Assert.That(await repositoryA.GetById(id), Is.Not.Null);

		await using (var contextB = new DatabaseContext(Log.Logger, _paths))
		{
			var repositoryB = new DeviceRepository(contextB);
			var device = (await repositoryB.GetById(id))!;
			device.Name = "New name";
			device.StartupProfileId = "profile-new";
			await repositoryB.Update(device);
		}

		var result = await ServiceOver(repositoryA).SetPinned(id, true);

		await using var check = new DatabaseContext(Log.Logger, _paths);
		var stored = (await new DeviceRepository(check).GetById(id))!;
		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(result.Data!.Pinned, Is.True);
			Assert.That(stored.Pinned, Is.True);
			Assert.That(stored.Name, Is.EqualTo("New name"));
			Assert.That(stored.StartupProfileId, Is.EqualTo("profile-new"));
		});
	}

	[Test]
	public async Task A_later_full_save_in_the_same_scope_keeps_the_pin()
	{
		var id = Guid.NewGuid();
		await using (var seed = new DatabaseContext(Log.Logger, _paths))
		{
			seed.Devices.Add(new DeviceEntity
			{
				Id = id, SecretHash = string.Empty, Name = "Deck", ClientType = DeviceClientType.WebClient
			});
			await seed.SaveChangesAsync();
		}

		await using var contextA = new DatabaseContext(Log.Logger, _paths);
		var repositoryA = new DeviceRepository(contextA);
		var tracked = (await repositoryA.GetById(id))!;
		await ServiceOver(repositoryA).SetPinned(id, true);

		tracked.Name = "Renamed";
		await repositoryA.Update(tracked);

		await using var check = new DatabaseContext(Log.Logger, _paths);
		var stored = (await new DeviceRepository(check).GetById(id))!;
		Assert.Multiple(() =>
		{
			Assert.That(stored.Pinned, Is.True);
			Assert.That(stored.Name, Is.EqualTo("Renamed"));
		});
	}

	[Test]
	public async Task Pinning_a_missing_device_reports_that_no_row_matched()
	{
		await using var context = new DatabaseContext(Log.Logger, _paths);

		var matched = await new DeviceRepository(context).SetPinned(Guid.NewGuid(), true);

		Assert.That(matched, Is.False);
	}

	private static DeviceService ServiceOver(DeviceRepository repository)
	{
		var time = new ManualTimeProvider();
		var readiness = new StartupReadiness();
		readiness.MarkCachesReady();
		readiness.MarkVariablesReady();
		return new DeviceService(repository,
			new InMemoryRefreshTokenRepository(),
			new DeviceConnectionTracker(new RecordingEventBus(),
				time,
				new MacroDeckHost.Application.Deck.DeckClientTracker(Serilog.Core.Logger.None)),
			new RecordingUiTransport(),
			new RecordingMediator(),
			time,
			new FakeProfileRegistry(),
			new FakeDeviceDeckNavigator(),
			readiness,
			new ProviderDevicePresenceTracker(),
			new FakeIntegrationRegistry(),
			TestScreenSaverProviders.Registry(),
			new DeviceSessionGuard(),
			new AccessTokenCutoff());
	}
}
