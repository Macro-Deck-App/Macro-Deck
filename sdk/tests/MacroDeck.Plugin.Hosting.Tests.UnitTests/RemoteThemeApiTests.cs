using System.Text.Json;
using MacroDeck.Plugin.Hosting.Integrations.HostApis;
using MacroDeck.Plugin.Hosting.Transport;
using MacroDeck.Plugin.Protocol.Callbacks;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Themes;

namespace MacroDeck.Plugin.Hosting.Tests.UnitTests;

[TestFixture]
public class RemoteThemeApiTests
{
	private PluginConnectionState _connection = null!;
	private HostStateCache _cache = null!;
	private RemoteThemeApi _api = null!;

	[SetUp]
	public void SetUp()
	{
		_connection = new PluginConnectionState();
		_cache = new HostStateCache(_connection);
		_api = new RemoteThemeApi(_cache, Serilog.Core.Logger.None);
	}

	[TearDown]
	public void TearDown()
	{
		_api.Dispose();
	}

	[Test]
	public void A_host_that_never_pushes_a_theme_leaves_it_unknown()
	{
		Assert.That(_api.Current, Is.Null);
	}

	[Test]
	public void A_pushed_theme_arrives_with_every_value()
	{
		_cache.Apply(Push(1, State("sunset") with { Mode = "light", FontFamily = "Georgia" }));

		var theme = _api.Current!;
		Assert.Multiple(() =>
		{
			Assert.That(theme.Id, Is.EqualTo("sunset"));
			Assert.That(theme.Mode, Is.EqualTo(ThemeMode.Light));
			Assert.That(theme.FontFamily, Is.EqualTo("Georgia"));
			Assert.That(theme.Light, Is.Null);
			Assert.That(theme.Palette.Color(ThemeColorNames.BackgroundTile), Is.EqualTo("#10101080"));
			Assert.That(theme.Metrics[ThemeMetricNames.RadiusSmall], Is.EqualTo(5));
			Assert.That(theme.Layout[ThemeLayoutNames.Navigation], Is.EqualTo("rail"));
		});
	}

	[Test]
	public async Task A_change_is_raised_once_and_a_repeated_theme_is_not()
	{
		var ids = new List<string>();
		var last = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_api.Changed += (_, args) =>
		{
			ids.Add(args.Theme.Id);
			if (args.Theme.Id == "third")
			{
				last.TrySetResult();
			}
		};

		_cache.Apply(Push(1, State("first")));
		_cache.Apply(Push(2, State("first")));
		_cache.Apply(Push(3, State("second")));
		_cache.Apply(Push(4, State("third")));
		await last.Task.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.That(ids, Is.EqualTo(new[] { "first", "second", "third" }));
	}

	[Test]
	public void An_older_push_arriving_late_is_ignored()
	{
		_cache.Apply(Push(5, State("new")));
		_cache.Apply(Push(4, State("old")));

		Assert.That(_api.Current!.Id, Is.EqualTo("new"));
	}

	[Test]
	public void A_restarted_host_counting_from_one_again_is_believed()
	{
		_cache.Apply(Push(7, State("before")));
		_connection.RaiseConnected(false);
		_cache.Apply(Push(1, State("after")));

		Assert.That(_api.Current!.Id, Is.EqualTo("after"));
	}

	[Test]
	public async Task Handlers_of_a_context_are_released_with_its_lifecycle_and_others_stay()
	{
		var released = false;
		var kept = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		_api.Lifecycle.Changed += (_, _) => released = true;
		_api.Changed += (_, _) => kept.TrySetResult();

		_api.ReleaseLifecycleHandlers();
		_cache.Apply(Push(1, State("first")));
		await kept.Task.WaitAsync(TimeSpan.FromSeconds(5));

		Assert.That(released, Is.False);
	}

	[Test]
	public void A_mode_from_a_newer_host_reads_as_system()
	{
		_cache.Apply(Push(1, State("future") with { Mode = "sepia" }));

		Assert.That(_api.Current!.Mode, Is.EqualTo(ThemeMode.System));
	}

	private static ThemeStateDto State(string id)
	{
		return new ThemeStateDto
		{
			Id = id,
			Name = id,
			AccentColor = "#ff0000",
			Dark = new Dictionary<string, string> { ["background.tile"] = "#10101080" },
			Metrics = new Dictionary<string, double> { ["radius.small"] = 5 },
			Layout = new Dictionary<string, string> { ["navigation"] = "rail" }
		};
	}

	private static ProtocolEnvelope Push(long revision, ThemeStateDto state)
	{
		return new ProtocolEnvelope
		{
			Type = MessageTypes.HostState,
			Id = Guid.NewGuid().ToString(),
			Payload = JsonSerializer.SerializeToElement(new HostStatePayload
				{
					Api = HostApis.Theme,
					Data = JsonSerializer.SerializeToElement(state with { Revision = revision },
						PluginProtocolJson.Options)
				},
				PluginProtocolJson.Options)
		};
	}
}
