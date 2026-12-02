using System.Text.Json;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Plugin.Protocol.Versioning;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Plugins.Capabilities.Callbacks;
using MacroDeckHost.Tests.UnitTests.Adb;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
public class HostStatePusherWidgetFitTests
{
	private const string PluginId = "com.example.board";

	private PluginSessionRegistry _registry = null!;
	private FakePluginConnection _connection = null!;
	private FakeWidgetApi _widgets = null!;
	private HostStatePusher _pusher = null!;

	[SetUp]
	public async Task SetUp()
	{
		_registry = new PluginSessionRegistry(TimeProvider.System, Serilog.Core.Logger.None);
		_connection = new FakePluginConnection();
		_widgets = new FakeWidgetApi();
		_pusher = new HostStatePusher(_registry,
			new FakeDeckNavigator(),
			new FakeScriptApi(),
			_widgets,
			new StubEventBindingTracker(),
			new MacroDeckHost.Application.Deck.DeckClientTracker(Serilog.Core.Logger.None),
			new FakeAdbManager(),
			new FixedAdbAccessPolicy(PluginAdbAccess.Available),
			Serilog.Core.Logger.None);

		await _registry.Create(new PluginSessionRecord
		{
			SessionId = "session-1",
			PluginId = PluginId,
			DisplayName = "Board",
			Origin = PluginSessionOrigin.Managed,
			NegotiatedVersion = 2,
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
	public async Task Deleting_a_widget_of_the_plugins_type_on_a_deck_too_large_for_one_message_still_reaches_it()
	{
		_widgets.Widgets.AddRange(Widgets("ActionButton", 4000));
		var own = Widgets(PluginId + "::tile", 3);
		_widgets.Widgets.AddRange(own);
		_widgets.Widgets.Remove(own[1]);

		await _pusher.Handle(new WidgetDeletedNotification(Guid.Parse(own[1].Id), Guid.NewGuid()),
			CancellationToken.None);

		var bytes = ProtocolEnvelopeWriter.WriteToUtf8Bytes(LastWidgetsPush());
		var received = ProtocolEnvelopeReader.Read(bytes);
		var listed = ListedIds(received.Envelope!);
		Assert.Multiple(() =>
		{
			Assert.That(bytes.Length, Is.LessThanOrEqualTo(ProtocolLimits.MaxMessageBytes));
			Assert.That(received.Succeeded, Is.True);
			Assert.That(listed, Does.Contain(own[0].Id).And.Contain(own[2].Id));
			Assert.That(listed, Does.Not.Contain(own[1].Id));
			Assert.That(listed.Count, Is.LessThan(_widgets.Widgets.Count));
		});
	}

	[Test]
	public async Task A_deck_that_fits_is_pushed_whole_and_in_order()
	{
		_widgets.Widgets.AddRange(Widgets("ActionButton", 20));
		_widgets.Widgets.Insert(5, Widgets(PluginId + "::tile", 1)[0]);

		await _pusher.Handle(new WidgetDeletedNotification(Guid.NewGuid(), Guid.NewGuid()), CancellationToken.None);

		Assert.That(ListedIds(LastWidgetsPush()), Is.EqualTo(_widgets.Widgets.Select(widget => widget.Id)));
	}

	[Test]
	public void A_cut_list_keeps_the_plugins_own_widgets_before_any_other()
	{
		var others = Widgets("other.plugin::tile", 50);
		var own = Widgets(PluginId + "::tile", 5);
		IReadOnlyList<WidgetTargetInfo> deck = [.. others, .. own];
		var limit = ProtocolEnvelopeWriter.WriteToUtf8Bytes(Envelope(WidgetStateWireCompatibility.ToWirePayload(
				[.. own, .. others.Take(10)],
				2)))
			.Length;

		var envelope = WidgetPushFit.Build(PluginId, deck, 2, Envelope, out var dropped, limit);

		Assert.Multiple(() =>
		{
			Assert.That(ProtocolEnvelopeWriter.WriteToUtf8Bytes(envelope).Length, Is.LessThanOrEqualTo(limit));
			Assert.That(ListedIds(envelope).Take(own.Count), Is.EqualTo(own.Select(widget => widget.Id)));
			Assert.That(dropped, Is.GreaterThan(0));
		});
	}

	private static ProtocolEnvelope Envelope(object data)
	{
		return new ProtocolEnvelope
		{
			Type = MessageTypes.HostState,
			Id = Guid.CreateVersion7().ToString(),
			Payload = JsonSerializer.SerializeToElement(new HostStatePayload
				{
					Api = HostApis.Widgets, Data = JsonSerializer.SerializeToElement(data, PluginProtocolJson.Options)
				},
				PluginProtocolJson.Options)
		};
	}

	private static List<WidgetTargetInfo> Widgets(string type, int count)
	{
		return
		[
			.. Enumerable.Range(0, count)
				.Select(index => new WidgetTargetInfo
				{
					Id = Guid.NewGuid().ToString(),
					Label = $"Button {index}",
					Location = "Stream / Home",
					Type = type
				})
		];
	}

	private ProtocolEnvelope LastWidgetsPush()
	{
		return _connection.Sent.ToList()
			.Last(envelope => envelope.Type == MessageTypes.HostState
				&& envelope.Payload!.Value.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!.Api
				== HostApis.Widgets);
	}

	private static List<string> ListedIds(ProtocolEnvelope envelope)
	{
		var payload = envelope.Payload!.Value.Deserialize<HostStatePayload>(PluginProtocolJson.Options)!;
		return
		[
			.. payload.Data!.Value.Deserialize<List<WidgetTargetInfoDtoV2>>(PluginProtocolJson.Options)!
				.Select(widget => widget.Id)
		];
	}
}
