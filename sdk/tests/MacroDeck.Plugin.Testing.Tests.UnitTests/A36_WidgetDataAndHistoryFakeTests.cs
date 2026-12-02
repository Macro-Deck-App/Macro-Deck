using System.Text.Json;
using MacroDeck.Plugin.Hosting;
using MacroDeck.Plugin.Testing.Fakes;
using MacroDeck.Plugin.Testing.Tests.UnitTests.Support;
using MacroDeck.Sdk.Widgets;

namespace MacroDeck.Plugin.Testing.Tests.UnitTests;

[TestFixture]
public class A36WidgetDataAndHistoryFakeTests
{
	private static readonly string[] _bothWidgets = ["widget-1", "widget-2"];

	private static readonly string[] _secondWidget = ["widget-2"];

	[Test]
	public async Task Only_a_seeded_widget_has_data()
	{
		var api = new FakeWidgetApi();
		using var document = JsonDocument.Parse("""{"allowModeration":false}""");
		api.SeedData(new WidgetDataSnapshot("widget-1", "com.example::chat", document.RootElement.Clone()));

		var seeded = await api.GetWidgetDataAsync("widget-1");
		var other = await api.GetWidgetDataAsync("widget-2");

		Assert.Multiple(() =>
		{
			Assert.That(seeded?.Data.GetProperty("allowModeration").GetBoolean(), Is.False);
			Assert.That(other, Is.Null);
		});
	}

	[Test]
	public async Task A_seeded_move_is_announced_and_read_back_with_its_placement()
	{
		var api = new FakeWidgetApi();
		using var document = JsonDocument.Parse("{}");
		var changes = 0;
		api.WidgetsChanged += (_, _) => changes++;
		var placement = new WidgetGridPlacement
		{
			ProfileId = "p1",
			FolderId = "f1",
			Column = 2,
			Row = 0,
			ColumnSpan = 1,
			RowSpan = 1,
			FolderColumns = 5,
			FolderRows = 3
		};

		api.SeedData(new WidgetDataSnapshot("widget-1", "com.example::board", document.RootElement.Clone())
		{
			Placement = placement
		});
		api.RaiseWidgetsChanged();
		var read = await api.GetWidgetDataAsync("widget-1");

		Assert.Multiple(() =>
		{
			Assert.That(changes, Is.EqualTo(1));
			Assert.That(read?.Placement, Is.EqualTo(placement));
		});
	}

	[Test]
	public async Task The_owned_list_holds_the_seeded_widgets_and_loses_a_removed_one()
	{
		var api = new FakeWidgetApi();
		using var document = JsonDocument.Parse("{}");
		api.SeedData(new WidgetDataSnapshot("widget-1", "com.example::board", document.RootElement.Clone()));
		api.SeedData(new WidgetDataSnapshot("widget-2", "com.example::board", document.RootElement.Clone()));

		var before = await api.GetOwnedWidgetsAsync();
		api.RemoveData("widget-1");
		var after = await api.GetOwnedWidgetsAsync();

		Assert.Multiple(() =>
		{
			Assert.That(before?.Widgets.Select(widget => widget.WidgetId),
				Is.EquivalentTo(_bothWidgets));
			Assert.That(after?.Widgets.Select(widget => widget.WidgetId), Is.EqualTo(_secondWidget));
			Assert.That(after?.IsTruncated, Is.False);
		});
	}

	[Test]
	public async Task A_write_replaces_a_seeded_widgets_data_and_an_unseeded_widget_is_not_found()
	{
		var api = new FakeWidgetApi();
		using var seeded = JsonDocument.Parse("""{"count":1}""");
		using var written = JsonDocument.Parse("""{"count":2}""");
		api.SeedData(new WidgetDataSnapshot("widget-1", "com.example::counter", seeded.RootElement.Clone()));

		var own = await api.SetWidgetDataAsync("widget-1", written.RootElement);
		var unknown = await api.SetWidgetDataAsync("widget-2", written.RootElement);
		var read = await api.GetWidgetDataAsync("widget-1");

		Assert.Multiple(() =>
		{
			Assert.That(own.Success, Is.True);
			Assert.That(unknown.Error, Is.EqualTo(WidgetDataWriteError.NotFound));
			Assert.That(read?.WidgetTypeId, Is.EqualTo("com.example::counter"));
			Assert.That(read?.Data.GetProperty("count").GetInt32(), Is.EqualTo(2));
		});
	}

	[Test]
	public async Task A_refused_write_over_the_wire_reaches_the_plugin_as_the_same_refusal()
	{
		var integration = new TestIntegration("test.a36");
		await using var host = await MacroDeckTestHost.StartAsync();
		await using var plugin = await host.HostAsync(MacroDeckPlugin.CreatePlugin()
			.RegisterIntegration(_ => integration));
		await host.WaitForSessionAsync();
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (integration.Context is null && DateTime.UtcNow < deadline)
		{
			await Task.Delay(10);
		}

		Assert.That(integration.Context, Is.Not.Null, "the integration was never initialized");

		using var array = JsonDocument.Parse("[1]");
		using var data = JsonDocument.Parse("""{"count":1}""");

		var widgets = integration.Context!.Widgets;
		var unknown = await widgets.SetWidgetDataAsync("widget-1", data.RootElement);
		var invalid = await widgets.SetWidgetDataAsync("widget-1", array.RootElement);

		Assert.Multiple(() =>
		{
			Assert.That(unknown.Error, Is.EqualTo(WidgetDataWriteError.NotFound));
			Assert.That(invalid.Error, Is.EqualTo(WidgetDataWriteError.InvalidData));
		});
	}

	[Test]
	public async Task A_history_window_follows_the_recorded_samples_up_to_its_capacity()
	{
		var api = new FakeVariableApi();
		await using var window = await api.OpenHistoryAsync("viewer_count", 2);
		var changes = 0;
		window.Changed += (_, _) => changes++;

		api.RecordSample("viewer_count", 1);
		api.RecordSample("viewer_count", 2);
		api.RecordSample("viewer_count", 3);
		api.RecordSample("follower_count", 9);

		Assert.Multiple(() =>
		{
			Assert.That(window.Values, Is.EqualTo(new double?[] { 2, 3 }));
			Assert.That(changes, Is.EqualTo(3));
			Assert.That(api.OpenHistoryWindows, Is.EqualTo(1));
		});
	}

	[Test]
	public async Task Disposing_a_window_releases_it()
	{
		var api = new FakeVariableApi();
		var window = await api.OpenHistoryAsync("viewer_count", 10);

		await window.DisposeAsync();

		Assert.That(api.OpenHistoryWindows, Is.Zero);
	}
}
