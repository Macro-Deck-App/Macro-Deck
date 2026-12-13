using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeckHost.Application.Keyboard;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Tests.UnitTests.Adb;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class HostStatePusherKeyboardLayoutTests
{
	private const string PluginId = "com.example.hotkeys";
	private const uint KeysymY = 0x79;
	private const uint KeysymZ = 0x7A;

	private PluginSessionRegistry _registry = null!;
	private FakePluginConnection _connection = null!;
	private FakeLayoutSource _layout = null!;
	private HostStatePusher _pusher = null!;

	[SetUp]
	public async Task SetUp()
	{
		_registry = new PluginSessionRegistry(TimeProvider.System, Serilog.Core.Logger.None);
		_connection = new FakePluginConnection();
		_layout = new FakeLayoutSource();
		_pusher = CreatePusher(_layout);

		await _registry.Create(new PluginSessionRecord
		{
			SessionId = "session-1",
			PluginId = PluginId,
			DisplayName = "Hotkeys",
			Origin = PluginSessionOrigin.Managed,
			NegotiatedVersion = 1,
			Capabilities = new Dictionary<string, CapabilityNegotiationResult>(StringComparer.Ordinal),
			DeclaredCapabilities = [],
			State = PluginSessionState.Awaiting,
			CreatedAt = TimeProvider.System.GetUtcNow()
		});
		_registry.TryAttach("session-1", _connection, null);
	}

	[TearDown]
	public void TearDown()
	{
		_pusher.Dispose();
	}

	[Test]
	public async Task Registration_pushes_the_active_layout()
	{
		_layout.Current = new Dictionary<int, uint> { [21] = KeysymZ, [44] = KeysymY };

		await _pusher.PushAllAsync(PluginId);

		var push = LayoutPushes().Single();
		Assert.Multiple(() =>
		{
			Assert.That(push.Revision, Is.GreaterThan(0));
			Assert.That(push.LinuxKeys.Select(key => (key.EvdevCode, key.Keysym)),
				Is.EquivalentTo(new[] { (21, KeysymZ), (44, KeysymY) }));
		});
	}

	[Test]
	public async Task Registration_without_a_known_layout_pushes_an_empty_one()
	{
		await _pusher.PushAllAsync(PluginId);

		Assert.That(LayoutPushes().Single().LinuxKeys, Is.Empty);
	}

	[Test]
	public async Task A_host_that_cannot_read_a_layout_pushes_nothing()
	{
		_pusher.Dispose();
		_pusher = CreatePusher(new FakeLayoutSource { IsSupported = false });

		await _pusher.PushAllAsync(PluginId);

		Assert.That(LayoutPushes(), Is.Empty);
	}

	[Test]
	public async Task A_layout_switch_reaches_a_connected_plugin_with_a_higher_revision()
	{
		_layout.Current = new Dictionary<int, uint> { [21] = KeysymY };
		await _pusher.PushAllAsync(PluginId);

		_layout.Switch(new Dictionary<int, uint> { [21] = KeysymZ });
		await WaitForPushesAsync(2);

		var pushes = LayoutPushes();
		Assert.Multiple(() =>
		{
			Assert.That(pushes[1].Revision, Is.GreaterThan(pushes[0].Revision));
			Assert.That(pushes[1].LinuxKeys.Single().Keysym, Is.EqualTo(KeysymZ));
		});
	}

	[Test]
	public async Task After_overlapping_switches_the_highest_revision_carries_the_last_layout()
	{
		await _pusher.PushAllAsync(PluginId);

		for (var index = 0; index < 20; index++)
		{
			_layout.Switch(new Dictionary<int, uint> { [21] = index % 2 == 0 ? KeysymY : KeysymZ });
		}

		_layout.Switch(new Dictionary<int, uint> { [21] = 0x61 });
		await WaitForPushesAsync(22);

		var latest = LayoutPushes().MaxBy(push => push.Revision)!;
		Assert.That(latest.LinuxKeys.Single().Keysym, Is.EqualTo(0x61u));
	}

	[Test]
	public async Task Losing_the_layout_pushes_an_empty_one()
	{
		_layout.Current = new Dictionary<int, uint> { [21] = KeysymZ };
		await _pusher.PushAllAsync(PluginId);

		_layout.Switch(null);
		await WaitForPushesAsync(2);

		Assert.That(LayoutPushes()[1].LinuxKeys, Is.Empty);
	}

	private HostStatePusher CreatePusher(IActiveKeyboardLayoutSource layout)
	{
		return new HostStatePusher(_registry,
			new FakeDeckNavigator(),
			new FakeScriptApi(),
			new FakeWidgetApi(),
			new StubEventBindingTracker(),
			new MacroDeckHost.Application.Deck.DeckClientTracker(Serilog.Core.Logger.None),
			new FakeAdbManager(),
			new FixedAdbAccessPolicy(PluginAdbAccess.NotEnabled),
			Serilog.Core.Logger.None,
			keyboardLayout: layout);
	}

	private async Task WaitForPushesAsync(int count)
	{
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (DateTime.UtcNow < deadline && LayoutPushes().Count < count)
		{
			await Task.Delay(10);
		}
	}

	private List<KeyboardLayoutStateDto> LayoutPushes()
	{
		return _connection.Sent.ToList()
			.Where(envelope => envelope.Type == MessageTypes.HostState)
			.Select(envelope => envelope.Payload!.Value.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!)
			.Where(payload => payload.Api == HostApis.KeyboardLayout)
			.Select(payload => payload.Data!.Value.Deserialize<KeyboardLayoutStateDto>(PluginProtocolJson.Options)!)
			.ToList();
	}

	private sealed class FakeLayoutSource : IActiveKeyboardLayoutSource
	{
		public bool IsSupported { get; init; } = true;

		public IReadOnlyDictionary<int, uint>? Current { get; set; }

		public event Action? Changed;

		public void Switch(IReadOnlyDictionary<int, uint>? layout)
		{
			Current = layout;
			Changed?.Invoke();
		}
	}
}
