using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeck.Sdk.Themes;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Tests.UnitTests.Adb;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class HostStatePusherThemeTests
{
	private const string PluginId = "com.example.clock";

	private PluginSessionRegistry _registry = null!;
	private FakePluginConnection _connection = null!;
	private FakeThemeApi _theme = null!;
	private HostStatePusher _pusher = null!;

	[SetUp]
	public async Task SetUp()
	{
		_registry = new PluginSessionRegistry(TimeProvider.System, Serilog.Core.Logger.None);
		_connection = new FakePluginConnection();
		_theme = new FakeThemeApi { Current = Theme("first") };
		_pusher = new HostStatePusher(_registry,
			new FakeDeckNavigator(),
			new FakeScriptApi(),
			new FakeWidgetApi(),
			new StubEventBindingTracker(),
			new MacroDeckHost.Application.Deck.DeckClientTracker(Serilog.Core.Logger.None),
			new FakeAdbManager(),
			new FixedAdbAccessPolicy(PluginAdbAccess.NotEnabled),
			Serilog.Core.Logger.None,
			theme: _theme);

		await _registry.Create(new PluginSessionRecord
		{
			SessionId = "session-1",
			PluginId = PluginId,
			DisplayName = "Clock",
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
	public async Task Registration_pushes_the_theme_in_use()
	{
		await _pusher.PushAllAsync(PluginId);

		var push = ThemePushes().Single();
		Assert.Multiple(() =>
		{
			Assert.That(push.Id, Is.EqualTo("first"));
			Assert.That(push.Revision, Is.GreaterThan(0));
			Assert.That(push.Dark![ThemeColorNames.BackgroundPrimary], Is.EqualTo("#101010"));
			Assert.That(push.Light, Is.Null);
		});
	}

	[Test]
	public async Task After_overlapping_changes_the_highest_revision_carries_the_last_theme()
	{
		await _pusher.PushAllAsync(PluginId);

		for (var index = 0; index < 20; index++)
		{
			_theme.Change(Theme($"theme-{index}"));
		}

		_theme.Change(Theme("last"));
		await WaitForPushesAsync(22);

		Assert.That(ThemePushes().MaxBy(push => push.Revision)!.Id, Is.EqualTo("last"));
	}

	[Test]
	public void A_disposed_pusher_no_longer_listens_to_the_theme()
	{
		_pusher.Dispose();

		Assert.That(_theme.SubscriberCount, Is.Zero);
	}

	private static ThemeInfo Theme(string id)
	{
		return new ThemeInfo
		{
			Id = id,
			Name = id,
			AccentColor = "#ff0000",
			Dark = new ThemePalette
			{
				Colors = new Dictionary<string, string> { [ThemeColorNames.BackgroundPrimary] = "#101010" }
			}
		};
	}

	private async Task WaitForPushesAsync(int count)
	{
		var deadline = DateTime.UtcNow.AddSeconds(5);
		while (DateTime.UtcNow < deadline && ThemePushes().Count < count)
		{
			await Task.Delay(10);
		}
	}

	private List<ThemeStateDto> ThemePushes()
	{
		return _connection.Sent.ToList()
			.Where(envelope => envelope.Type == MessageTypes.HostState)
			.Select(envelope => envelope.Payload!.Value.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!)
			.Where(payload => payload.Api == HostApis.Theme)
			.Select(payload => payload.Data!.Value.Deserialize<ThemeStateDto>(PluginProtocolJson.Options)!)
			.ToList();
	}
}
