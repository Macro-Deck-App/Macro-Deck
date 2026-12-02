using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Sdk.Devices;
using MacroDeckHost.Application.Devices.Surfaces;
using MacroDeckHost.Application.Ui.Sessions;
using MacroDeckHost.Domain.Widgets;

namespace MacroDeckHost.Tests.UnitTests.Devices.Surfaces;

[TestFixture]
internal sealed class DeviceAnalogSliderTests
{
	private const string SliderId = "slider";
	private const string PluginTileId = "plugin-tile";
	private const string ActionButtonId = "action-button";

	private DeviceSurfaceFixture _fixture = null!;
	private Guid _deviceId;

	[SetUp]
	public async Task SetUp()
	{
		_fixture = new DeviceSurfaceFixture();
		var slider = DeviceSurfaceFixture.Button(SliderId, 0, 0, withFlows: false);
		slider.Type = WidgetTypeIds.Slider;
		var pluginTile = DeviceSurfaceFixture.Button(PluginTileId, 1, 0);
		pluginTile.Type = "com.example.mixer.channel";
		_fixture.Home.Widgets.AddRange([slider, pluginTile, DeviceSurfaceFixture.Button(ActionButtonId, 2, 0)]);
		_deviceId = await _fixture.OpenDeviceAsync();
	}

	[TearDown]
	public void TearDown()
	{
		_fixture.Dispose();
	}

	private static UiRawJson Snapshot(string root)
	{
		return new UiRawJson(
			Encoding.UTF8.GetBytes($$"""{"revision":7,"surface":{"kind":"widget"},"root":{{root}}}"""));
	}

	private void TreeIs(string root)
	{
		_fixture.UiBroker.Tree = Snapshot(root);
	}

	private Task<DeviceInteractionOutcome> MoveAsync(double? position, string widgetId = SliderId)
	{
		return _fixture.Service.SubmitInteractionAsync(_deviceId,
			new DeviceInteraction
			{
				Kind = DeviceInteractionKind.Analog,
				Target = new DeviceInteractionTarget { WidgetId = widgetId },
				Value = position
			});
	}

	private async Task ElapseAsync(int milliseconds)
	{
		for (var elapsed = 0; elapsed < milliseconds; elapsed += 10)
		{
			_fixture.Time.Advance(TimeSpan.FromMilliseconds(10));
			await Task.Delay(5);
		}

		await DeviceSurfaceFixture.DrainAsync();
	}

	private async Task DragEndedAsync(int sessions = 1)
	{
		for (var attempt = 0; attempt < 200 && _fixture.UiBroker.ClosedSessions.Count < sessions; attempt++)
		{
			await ElapseAsync(10);
		}
	}

	private (string Name, double Level)[] Sent =>
	[
		.. _fixture.UiBroker.HostEvents.Select(sent
			=> (sent.Command.Name, JsonDocument.Parse(sent.Command.Data.Utf8).RootElement.GetDouble()))
	];

	private double[] Levels(string name)
	{
		return [.. Sent.Where(sent => sent.Name == name).Select(sent => sent.Level)];
	}

	private static string SliderTree(double level, double? step, bool adjusts = true)
	{
		var events = adjusts ? new JsonArray("adjust", "change") : new JsonArray("change");
		var properties = new JsonObject { ["level"] = level, ["events"] = events };
		if (step is { } value)
		{
			properties["step"] = value;
		}

		return new JsonObject { ["id"] = "track", ["type"] = "ui.slider", ["properties"] = properties }.ToJsonString();
	}

	[TestCase(0.42, 0.1, 0.4)]
	[TestCase(0.46, 0.1, 0.5)]
	[TestCase(0.333, null, 0.333)]
	[TestCase(0.95, 0.3, 0.9)]
	[TestCase(1.0, 0.01, 1.0)]
	[TestCase(0.0, 0.25, 0.0)]
	[TestCase(1.7, 0.1, 1.0)]
	[TestCase(-0.3, 0.1, 0.0)]
	public async Task A_position_lands_the_slider_there_on_its_own_step_grid_within_its_track(
		double position,
		double? step,
		double expected)
	{
		TreeIs(SliderTree(0.5, step));

		var outcome = await MoveAsync(position);
		await DragEndedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(DeviceInteractionOutcome.Accepted));
			Assert.That(Levels("adjust"), Is.EqualTo(new[] { expected }).Within(1e-9));
			Assert.That(Levels("change"), Is.EqualTo(new[] { expected }).Within(1e-9));
			Assert.That(_fixture.Triggers.TriggerTypes, Is.Empty);
		});
	}

	[Test]
	public async Task A_drag_adjusts_at_most_every_100_ms_and_commits_its_last_position_once_reports_stop()
	{
		TreeIs(SliderTree(0, 0.1));

		await MoveAsync(0.1);
		await ElapseAsync(50);
		await MoveAsync(0.2);
		await MoveAsync(0.3);
		await ElapseAsync(60);
		await MoveAsync(0.7);
		await ElapseAsync(200);
		var beforeIdle = Levels("change");
		await DragEndedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(beforeIdle, Is.Empty);
			Assert.That(Levels("adjust"), Is.EqualTo(new[] { 0.1, 0.3, 0.7 }).Within(1e-9));
			Assert.That(Levels("change"), Is.EqualTo(new[] { 0.7 }).Within(1e-9));
			Assert.That(Sent[^1].Name, Is.EqualTo("change"));
			Assert.That(_fixture.UiOpener.OpenedWidgetIds, Is.EqualTo(new[] { SliderId }));
			Assert.That(_fixture.UiBroker.ClosedSessions, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task Positions_that_snap_to_the_same_level_adjust_once()
	{
		TreeIs(SliderTree(0, 0.1));

		await MoveAsync(0.41);
		await ElapseAsync(110);
		await MoveAsync(0.44);
		await DragEndedAsync();

		Assert.That(Levels("adjust"), Is.EqualTo(new[] { 0.4 }).Within(1e-9));
	}

	[Test]
	public async Task A_slider_that_does_not_listen_to_adjust_receives_only_the_final_position()
	{
		TreeIs(SliderTree(0, 0.1, false));

		await MoveAsync(0.2);
		await ElapseAsync(120);
		await MoveAsync(0.6);
		await DragEndedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(Sent.Select(sent => sent.Name), Is.EqualTo(new[] { "change" }));
			Assert.That(Levels("change"), Is.EqualTo(new[] { 0.6 }).Within(1e-9));
		});
	}

	[Test]
	public async Task A_position_after_the_commit_starts_a_new_drag()
	{
		TreeIs(SliderTree(0, 0.1));

		await MoveAsync(0.3);
		await DragEndedAsync();
		await MoveAsync(0.8);
		await DragEndedAsync(2);

		Assert.Multiple(() =>
		{
			Assert.That(Levels("change"), Is.EqualTo(new[] { 0.3, 0.8 }).Within(1e-9));
			Assert.That(_fixture.UiOpener.OpenedWidgetIds, Has.Count.EqualTo(2));
		});
	}

	[Test]
	public async Task A_drag_faster_than_the_tree_answers_ends_on_its_newest_position()
	{
		_fixture.UiBroker.PendingTree = new TaskCompletionSource<UiRawJson?>();

		var outcomes = new List<DeviceInteractionOutcome>();
		foreach (var position in new[] { 0.1, 0.2, 0.3, 0.7 })
		{
			outcomes.Add(await MoveAsync(position).WaitAsync(TimeSpan.FromSeconds(5)));
		}

		_fixture.UiBroker.PendingTree.SetResult(Snapshot(SliderTree(0, 0.1)));
		await DragEndedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(outcomes, Has.All.EqualTo(DeviceInteractionOutcome.Accepted));
			Assert.That(Sent[^1].Name, Is.EqualTo("change"));
			Assert.That(Sent[^1].Level, Is.EqualTo(0.7).Within(1e-9));
			Assert.That(Levels("change"), Has.Length.EqualTo(1));
		});
	}

	[Test]
	public async Task A_position_moves_the_slider_a_plugin_tile_claims_the_press_with()
	{
		TreeIs(SliderTree(0.1, 0.05));

		var outcome = await MoveAsync(0.62, PluginTileId);
		await DragEndedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(DeviceInteractionOutcome.Accepted));
			Assert.That(Levels("change"), Is.EqualTo(new[] { 0.6 }).Within(1e-9));
			Assert.That(_fixture.UiOpener.OpenedWidgetIds, Is.EqualTo(new[] { PluginTileId }));
		});
	}

	[Test]
	public async Task A_position_on_a_plugin_tile_whose_press_goes_to_something_other_than_a_slider_changes_nothing()
	{
		TreeIs("""{"id":"mute","type":"ui.button","properties":{"events":["press"]}}""");

		var outcome = await MoveAsync(0.5, PluginTileId);
		await DragEndedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(DeviceInteractionOutcome.Accepted));
			Assert.That(_fixture.UiBroker.HostEvents, Is.Empty);
			Assert.That(_fixture.Triggers.TriggerTypes, Is.Empty);
		});
	}

	[Test]
	public async Task A_drag_the_host_locks_during_commits_nothing()
	{
		TreeIs(SliderTree(0, 0.1));

		await MoveAsync(0.4);
		await ElapseAsync(20);
		_fixture.LockState.IsLocked = true;
		await DragEndedAsync();

		Assert.Multiple(() =>
		{
			Assert.That(Levels("change"), Is.Empty);
			Assert.That(_fixture.UiBroker.ClosedSessions, Has.Count.EqualTo(1));
		});
	}

	[Test]
	public async Task A_drag_whose_device_session_closes_commits_nothing()
	{
		TreeIs(SliderTree(0, 0.1));

		await MoveAsync(0.4);
		await ElapseAsync(20);
		await _fixture.Service.CloseAsync(_deviceId, null);
		await DragEndedAsync();

		Assert.That(Levels("change"), Is.Empty);
	}

	[Test]
	public async Task A_locked_host_refuses_a_position()
	{
		TreeIs(SliderTree(0, 0.1));
		_fixture.LockState.IsLocked = true;

		var outcome = await MoveAsync(0.4);

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.HostLocked)));
			Assert.That(_fixture.UiOpener.OpenedWidgetIds, Is.Empty);
		});
	}

	[Test]
	public async Task A_position_for_a_widget_not_on_the_surface_is_refused()
	{
		var outcome = await MoveAsync(0.4, "gone");

		Assert.That(outcome,
			Is.EqualTo(DeviceInteractionOutcome.Reject(DeviceSurfaceErrorCodes.WidgetNotOnSurface)));
	}

	[TestCase(null)]
	[TestCase(double.NaN)]
	[TestCase(double.PositiveInfinity)]
	public async Task A_report_without_a_usable_position_is_not_supported_as_before(double? position)
	{
		TreeIs(SliderTree(0.5, 0.1));

		var outcome = await MoveAsync(position);
		await DeviceSurfaceFixture.DrainAsync();

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(DeviceInteractionOutcome.NotSupported));
			Assert.That(_fixture.UiOpener.OpenedWidgetIds, Is.Empty);
		});
	}

	[Test]
	public async Task A_position_on_a_built_in_widget_other_than_the_slider_is_not_supported()
	{
		var outcome = await MoveAsync(0.4, ActionButtonId);

		Assert.Multiple(() =>
		{
			Assert.That(outcome, Is.EqualTo(DeviceInteractionOutcome.NotSupported));
			Assert.That(_fixture.Triggers.TriggerTypes, Is.Empty);
		});
	}

	[Test]
	public void Only_the_slider_advertises_a_position()
	{
		var widgets = _fixture.Provider.Latest(_deviceId).Widgets;

		Assert.Multiple(() =>
		{
			Assert.That(widgets.Single(widget => widget.Id == SliderId).SupportedInteractions,
				Does.Contain(DeviceInteractionKind.Analog));
			Assert.That(widgets.Where(widget => widget.Id != SliderId)
					.SelectMany(widget => widget.SupportedInteractions),
				Does.Not.Contain(DeviceInteractionKind.Analog));
		});
	}
}
