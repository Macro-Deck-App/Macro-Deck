using System.Collections.Concurrent;
using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Deck;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Logging;
using MacroDeckHost.Application.Paths;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Infrastructure.Persistence;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using Mediator;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Hosting;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[NonParallelizable]
public class HostStatePushTests
{
	private IHost _host = null!;
	private string _dataDir = null!;
	private string? _previousDataDir;
	private RecordingPluginConnection _connection = null!;

	[OneTimeSetUp]
	public async Task OneTimeSetUp()
	{
		_dataDir = Path.Combine(Path.GetTempPath(), "macro-deck-tests", Guid.NewGuid().ToString("N"));
		_previousDataDir = Environment.GetEnvironmentVariable("MACRODECK_DATA_DIR");
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _dataDir);

		DatabaseMigrationHelper.MigrateDatabase(new MacroDeckPaths());

		_host = await new HostBuilder()
			.ConfigureWebHost(builder =>
			{
				builder.UseTestServer();
				builder.UseStartup<Startup>();
				builder.ConfigureTestServices(services =>
				{
					services.RemoveAll<IHostedService>();
					services.AddSingleton(Log.Logger);
					services.AddSingleton<ILogLevelState>(new LogLevelState(LogEntryLevel.Information));
					services.RemoveAll<StartupReadiness>();
					services.AddSingleton(CompletedStartupReadiness());
				});
			})
			.StartAsync();

		var registry = _host.Services.GetRequiredService<IPluginSessionRegistry>();
		await registry.Create(new PluginSessionRecord
		{
			SessionId = "session-1",
			PluginId = "com.example.state",
			DisplayName = "State Plugin",
			Origin = PluginSessionOrigin.Managed,
			NegotiatedVersion = ProtocolVersions.Current,
			Capabilities = new Dictionary<string, CapabilityNegotiationResult>(),
			DeclaredCapabilities = [],
			CreatedAt = DateTimeOffset.UtcNow
		});

		_connection = new RecordingPluginConnection();
		Assert.That(registry.TryAttach("session-1", _connection, null), Is.True);
		await _host.Services.GetRequiredService<HostStatePusher>().PushAllAsync("com.example.state");
	}

	[OneTimeTearDown]
	public async Task OneTimeTearDown()
	{
		await _host.StopAsync();
		_host.Dispose();
		Environment.SetEnvironmentVariable("MACRODECK_DATA_DIR", _previousDataDir);
		if (Directory.Exists(_dataDir))
		{
			Directory.Delete(_dataDir, true);
		}
	}

	[SetUp]
	public void SetUp()
	{
		_connection.Clear();
	}

	private static IEnumerable<TestCaseData> StateChanges()
	{
		yield return new TestCaseData(new WidgetDeletedNotification(Guid.NewGuid(), Guid.NewGuid()), HostApis.Widgets)
			.SetName("A widget change pushes the widgets state");
		yield return new TestCaseData(new ScriptDeletedNotification(Guid.NewGuid()), HostApis.Scripts)
			.SetName("A script change pushes the scripts state");
		yield return new TestCaseData(new ProfileDeletedNotification(Guid.NewGuid()), HostApis.Deck)
			.SetName("A deck change pushes the deck state");
		yield return new TestCaseData(new VirtualProfilesAnnouncedNotification("com.example.plugin"), HostApis.Deck)
			.SetName("A virtual profile change pushes the deck state");
	}

	[TestCaseSource(nameof(StateChanges))]
	public async Task A_state_change_pushes_host_state_to_a_connected_plugin(INotification notification, string api)
	{
		await _host.Services.GetRequiredService<IPublisher>().Publish(notification);

		Assert.That(PushedApis(), Does.Contain(api));
	}

	private static IEnumerable<TestCaseData> PlacementChanges()
	{
		var folder = new FolderEntity { Id = Guid.NewGuid(), Name = "Board", Order = 0, ProfileId = Guid.NewGuid() };
		yield return new TestCaseData(new WidgetPositionsUpdatedNotification(folder.Id, [], [])).SetName(
			"A widget move reaches plugins and integrations");
		yield return new TestCaseData(new WidgetsDeletedNotification(folder.Id, [Guid.NewGuid()])).SetName(
			"A widget leaving its folder reaches plugins and integrations");
		yield return new TestCaseData(new FolderUpdatedNotification(folder)).SetName(
			"A folder grid change reaches plugins and integrations");
		yield return new TestCaseData(new FolderDeletedNotification(folder.Id)).SetName(
			"A deleted folder reaches plugins and integrations");
		yield return new TestCaseData(new FoldersReorderedNotification(folder.ProfileId, [folder])).SetName(
			"A moved folder reaches plugins and integrations");
		yield return new TestCaseData(new ProfileUpdatedNotification(new ProfileEntity
			{
				Id = folder.ProfileId, Name = "Stream"
			}))
			.SetName("A profile default grid change reaches plugins and integrations");
		yield return new TestCaseData(new ProfileDeletedNotification(folder.ProfileId)).SetName(
			"A deleted profile reaches plugins and integrations");
	}

	[TestCaseSource(nameof(PlacementChanges))]
	public async Task A_change_that_can_move_a_widget_pushes_widgets_and_raises_WidgetsChanged(
		INotification notification)
	{
		var raised = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var widgets = _host.Services.GetRequiredService<IWidgetApi>();
		EventHandler handler = (_, _) => raised.TrySetResult();
		widgets.WidgetsChanged += handler;
		try
		{
			await _host.Services.GetRequiredService<IPublisher>().Publish(notification);
			await raised.Task.WaitAsync(TimeSpan.FromSeconds(5));
		}
		finally
		{
			widgets.WidgetsChanged -= handler;
		}

		Assert.That(PushedApis(), Does.Contain(HostApis.Widgets));
	}

	[Test]
	public async Task A_change_of_one_api_does_not_push_the_others()
	{
		await _host.Services.GetRequiredService<IPublisher>()
			.Publish(new ScriptDeletedNotification(Guid.NewGuid()));

		Assert.That(PushedApis(), Is.EqualTo(new[] { HostApis.Scripts }));
	}

	[Test]
	public async Task A_client_moving_and_leaving_is_pushed_to_plugins_in_deck_state()
	{
		var clients = _host.Services.GetRequiredService<DeckClientTracker>();

		clients.Publish(clients.Report("push-tab", null, "p1", "f1"));
		var afterReport = await LatestDeckStateAsync(state => FolderOf(state) == "f1");

		clients.Publish(clients.Report("push-tab", null, "p1", "f2"));
		var afterMove = await LatestDeckStateAsync(state => FolderOf(state) == "f2");

		clients.Publish(clients.Remove("push-tab"));
		var afterLeave = await LatestDeckStateAsync(state => FolderOf(state) is null);

		var revisions = DeckStates().Select(state => state.Revision).ToList();
		Assert.Multiple(() =>
		{
			Assert.That(FolderOf(afterReport), Is.EqualTo("f1"));
			Assert.That(FolderOf(afterMove), Is.EqualTo("f2"));
			Assert.That(FolderOf(afterLeave), Is.Null);
			Assert.That(afterMove.Revision, Is.GreaterThan(afterReport.Revision));
			Assert.That(afterLeave.Revision, Is.GreaterThan(afterMove.Revision));
			Assert.That(revisions, Is.Unique);
		});
	}

	[Test]
	public async Task A_device_session_is_pushed_to_plugins_as_one()
	{
		var clients = _host.Services.GetRequiredService<DeckClientTracker>();
		var deviceId = Guid.NewGuid();

		clients.Publish(clients.Report("push-tab", null, "p1", "f1"));
		clients.Publish(clients.Report(DeviceOrigin.For(deviceId), deviceId, "p1", "f1"));
		var state = await LatestDeckStateAsync(pushed => pushed.Clients.Count == 2);

		var pushed = state.Clients.ToDictionary(client => client.ClientId, StringComparer.Ordinal);
		Assert.Multiple(() =>
		{
			Assert.That(pushed["push-tab"].IsDeviceSession, Is.False);
			Assert.That(pushed[DeviceOrigin.For(deviceId)].IsDeviceSession, Is.True);
		});
	}

	private static string? FolderOf(DeckStateDto state)
	{
		return state.Clients.SingleOrDefault(client => client.ClientId == "push-tab")?.FolderId;
	}

	private async Task<DeckStateDto> LatestDeckStateAsync(Func<DeckStateDto, bool> reached)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (true)
		{
			var latest = DeckStates().MaxBy(state => state.Revision);
			if (latest is not null && reached(latest))
			{
				return latest;
			}

			if (DateTime.UtcNow > deadline)
			{
				Assert.Fail("The expected deck state was never pushed.");
			}

			await Task.Delay(20);
		}
	}

	private List<DeckStateDto> DeckStates()
	{
		return _connection.Sent
			.Where(envelope => envelope.Type == MessageTypes.HostState)
			.Select(envelope => envelope.Payload!.Value.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!)
			.Where(payload => payload.Api == HostApis.Deck && payload.Data is not null)
			.Select(payload => payload.Data!.Value.Deserialize<DeckStateDto>(PluginProtocolJson.Options)!)
			.ToList();
	}

	private List<string> PushedApis()
	{
		return _connection.Sent
			.Where(envelope => envelope.Type == MessageTypes.HostState)
			.Select(envelope => envelope.Payload!.Value
				.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!.Api)
			.ToList();
	}

	private static StartupReadiness CompletedStartupReadiness()
	{
		var readiness = new StartupReadiness();
		readiness.MarkCachesReady();
		readiness.MarkVariablesReady();
		return readiness;
	}

	private sealed class RecordingPluginConnection : IPluginConnection
	{
		private readonly ConcurrentQueue<ProtocolEnvelope> _sent = new();

		public string ConnectionId => "test-connection";

		public IReadOnlyList<ProtocolEnvelope> Sent => _sent.ToList();

		public void Clear()
		{
			_sent.Clear();
		}

		public Task Send(ProtocolEnvelope envelope, CancellationToken cancellationToken = default)
		{
			_sent.Enqueue(envelope);
			return Task.CompletedTask;
		}

		public Task Close(int closeCode, string reason, CancellationToken cancellationToken = default)
		{
			return Task.CompletedTask;
		}
	}
}
