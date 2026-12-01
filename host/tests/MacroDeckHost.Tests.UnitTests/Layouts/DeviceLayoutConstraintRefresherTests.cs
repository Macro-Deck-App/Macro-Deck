using MacroDeck.Sdk.Layouts;
using MacroDeckHost.Application.Layouts;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Profiles;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.Caching;
using MacroDeckHost.Tests.UnitTests.Auth;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Layouts;

public class DeviceLayoutConstraintRefresherTests
{
	private InMemoryDeviceRepository _devices = null!;
	private ProfileCache _profiles = null!;
	private Auth.RecordingUiTransport _transport = null!;
	private DeviceLayoutConstraintTracker _tracker = null!;
	private DeviceLayoutConstraintRefresher _refresher = null!;

	[SetUp]
	public async Task SetUp()
	{
		_devices = new InMemoryDeviceRepository();
		_profiles = new ProfileCache(new InMemoryProfileStore(), new LoggerConfiguration().CreateLogger());
		await _profiles.InitializeCache();
		_transport = new Auth.RecordingUiTransport();
		_tracker = TestDeviceLayoutConstraintTracker.Build(_devices);
		_refresher = new DeviceLayoutConstraintRefresher(_tracker, _profiles, _transport, TestColors.None);
	}

	[TearDown]
	public void TearDown()
	{
		_tracker.Dispose();
		_profiles.Dispose();
	}

	[Test]
	public async Task Assigning_a_device_another_profile_pushes_both_profiles_with_their_current_constraint()
	{
		var copy = await AddProfile("Copy");
		var other = await AddProfile("Other");
		var device = Device("Probe Deck", copy.Id.ToString());
		_devices.Devices.Add(device);
		await _refresher.RefreshAsync();
		_transport.GroupMessages.Clear();

		device.StartupProfileId = other.Id.ToString();
		await _refresher.RefreshAsync();

		var pushed = PushedProfiles();
		await Assert.MultipleAsync(() =>
		{
			Assert.That(pushed.Keys, Is.EquivalentTo(new[] { copy.Id.ToString(), other.Id.ToString() }));
			Assert.That(pushed[copy.Id.ToString()].Layout.Constraint, Is.Null);
			Assert.That(pushed[other.Id.ToString()].Layout.Constraint, Is.Not.Null);
			Assert.That(pushed[other.Id.ToString()].Layout.Constraint!.RowsLocked, Is.True);
			Assert.That(pushed[other.Id.ToString()].Layout.Constraint!.ColumnsLocked, Is.True);
			Assert.That(pushed[other.Id.ToString()].Layout.Constraint!.Rows, Is.EqualTo(3));
			Assert.That(pushed[other.Id.ToString()].Layout.Constraint!.Columns, Is.EqualTo(5));
			Assert.That(pushed[other.Id.ToString()].Layout.Constraint!.DeviceName, Is.EqualTo("Probe Deck"));
			return Task.CompletedTask;
		});
	}

	[Test]
	public async Task A_profile_created_before_a_new_device_claims_it_is_pushed_with_the_constraint()
	{
		var starter = await AddProfile("Probe Deck");
		await _refresher.RefreshAsync();
		Assert.That(_transport.GroupMessages, Is.Empty);

		_devices.Devices.Add(Device("Probe Deck", starter.Id.ToString()));
		await _refresher.RefreshAsync();

		var pushed = PushedProfiles();
		Assert.That(pushed[starter.Id.ToString()].Layout.Constraint?.DeviceName, Is.EqualTo("Probe Deck"));
	}

	[Test]
	public async Task A_refresh_that_changes_no_constraint_pushes_nothing()
	{
		var profile = await AddProfile("Claimed");
		_devices.Devices.Add(Device("Probe Deck", profile.Id.ToString()));
		await _refresher.RefreshAsync();
		_transport.GroupMessages.Clear();

		await _refresher.RefreshAsync();

		Assert.That(_transport.GroupMessages, Is.Empty);
	}

	[Test]
	public async Task A_claimed_id_without_a_stored_profile_is_skipped()
	{
		_devices.Devices.Add(Device("Probe Deck", Guid.NewGuid().ToString()));

		await _refresher.RefreshAsync();

		Assert.That(_transport.GroupMessages, Is.Empty);
	}

	private Dictionary<string, Profile> PushedProfiles()
	{
		Assert.That(_transport.Sent, Is.Empty);
		Assert.That(_transport.GroupMessages.Select(m => m.Group), Is.All.EqualTo(UiAdminGroups.Admin));
		return _transport.GroupMessages
			.Select(m => m.Message)
			.Cast<ProfileUpdatedEvent>()
			.ToDictionary(e => e.Profile.Id, e => e.Profile);
	}

	private async Task<ProfileEntity> AddProfile(string name)
	{
		var profile = new ProfileEntity { Id = Guid.NewGuid(), Name = name };
		await _profiles.AddOrUpdate(profile);
		return profile;
	}

	private static DeviceEntity Device(string name, string startupProfileId)
	{
		var layout = new LayoutDescriptor("fixed",
			"Fixed Grid",
			[
				new LayoutRegion
					{ Id = "grid", Kind = LayoutRegionKinds.Grid, Grid = new LayoutGrid { Rows = 3, Columns = 5 } }
			]);
		return new DeviceEntity
		{
			Id = Guid.NewGuid(),
			SecretHash = string.Empty,
			Name = name,
			ClientType = DeviceClientType.Provider,
			FormFactor = DeviceFormFactor.Unknown,
			StartupProfileId = startupProfileId,
			LayoutReference = "owner::layout",
			LayoutSnapshot = LayoutSnapshotSerializer.Serialize(layout),
			CreatedAt = DateTime.UtcNow,
			LastSeenAt = DateTime.UtcNow
		};
	}
}
