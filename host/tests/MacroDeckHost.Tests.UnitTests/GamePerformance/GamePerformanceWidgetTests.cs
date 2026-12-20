using System.Globalization;
using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Integrations.GamePerformance.State;
using MacroDeckHost.Integrations.GamePerformance.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.GamePerformance;

[TestFixture]
internal sealed class GamePerformanceWidgetTests
{
	private GamePerformanceHub _hub = null!;
	private GamePerformanceUiProvider _provider = null!;
	private CultureInfo _culture = null!;

	[SetUp]
	public void SetUp()
	{
		_culture = CultureInfo.CurrentCulture;
		CultureInfo.CurrentCulture = new CultureInfo("en-US");
		_hub = new GamePerformanceHub();
		_provider = new GamePerformanceUiProvider(_hub);
	}

	[TearDown]
	public void TearDown()
	{
		CultureInfo.CurrentCulture = _culture;
	}

	[Test]
	public async Task Without_a_game_the_widget_says_so()
	{
		await using var session = await OpenAsync(new { });

		Assert.That(CalendarTree.Texts(session.BuildTree().Root), Does.Contain("No game detected"));
	}

	[Test]
	public async Task The_widget_shows_the_chosen_metrics_of_the_running_game()
	{
		await using var session = await OpenAsync(new { metrics = new[] { "fps", "low1Percent", "vram" } });

		_hub.Update(Running());
		var texts = CalendarTree.Texts(session.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(texts, Does.Contain("shooter"));
			Assert.That(texts, Does.Contain("144 FPS"));
			Assert.That(texts, Does.Contain("98 FPS"));
			Assert.That(texts, Does.Contain("6.5 GB"));
			Assert.That(texts, Has.None.EqualTo("31%"), "CPU was not chosen");
		});
	}

	[Test]
	public async Task The_frame_rate_is_not_labelled_with_its_own_unit()
	{
		await using var session = await OpenAsync(new { metrics = new[] { "fps", "cpu" } });

		_hub.Update(Running());
		var texts = CalendarTree.Texts(session.BuildTree().Root);

		Assert.Multiple(() =>
		{
			Assert.That(texts, Has.Exactly(1).EqualTo("FPS"), "only the FPS graph caption");
			Assert.That(texts, Does.Contain("Current"));
		});
	}

	[Test]
	public async Task The_graphs_cover_the_chosen_history()
	{
		await using var session = await OpenAsync(new { historySeconds = 30 });

		_hub.Update(Running());
		double?[] samples = [.. Enumerable.Range(0, 120).Select(second => (double?)(60 + second % 10))];
		_hub.SetHistory(samples, samples);
		var charts = Charts(session);

		Assert.Multiple(() =>
		{
			Assert.That(charts, Is.Not.Empty);
			Assert.That(charts.Select(points => points.Length), Has.All.EqualTo(30));
			Assert.That(charts.SelectMany(points => points).Max(), Is.EqualTo(1));
		});
	}

	[Test]
	public async Task Every_graph_reaches_the_widget_edges()
	{
		await using var session = await OpenAsync(new { });

		_hub.Update(Running());
		double?[] samples = [.. Enumerable.Range(0, 120).Select(second => (double?)(60 + second % 10))];
		_hub.SetHistory(samples, samples);
		var charts = ChartsWithInset(session.BuildTree().Root, false).ToList();

		Assert.Multiple(() =>
		{
			Assert.That(charts, Has.Count.GreaterThanOrEqualTo(3), "compact graph and both extended graphs");
			Assert.That(charts, Has.None.True, "a graph inside a padded container stops short of the edges");
		});
	}

	[Test]
	public async Task The_preview_shows_sample_values()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(session.BuildTree().Root), Does.Contain("142 FPS"));
			Assert.That(Charts(session), Is.Not.Empty);
		});
	}

	private async Task<IUiSession> OpenAsync(object data, bool sample = false)
	{
		return (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.WidgetSurface(GamePerformanceWidgetType.QualifiedId, data, sample),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}

	private static List<double[]> Charts(IUiSession session)
	{
		return
		[
			.. CalendarTree.Flatten(session.BuildTree().Root)
				.Where(node => node.Type == UiComponents.Chart)
				.Select(node => node.Properties.TryGetValue(UiComponentProperties.Points, out var points)
					? points.Deserialize<double[]>()!
					: [])
		];
	}

	private static IEnumerable<bool> ChartsWithInset(UiNode node, bool inset)
	{
		var padded = inset || node.Properties.ContainsKey(UiComponentProperties.Padding);
		if (node.Type == UiComponents.Chart)
		{
			return [padded];
		}

		return node.Children.SelectMany(child => ChartsWithInset(child, padded));
	}

	private static GamePerformanceSnapshot Running()
	{
		return new GamePerformanceSnapshot
		{
			IsRunning = true,
			ProcessId = 100,
			GameName = "shooter",
			Fps = 144,
			Low1PercentFps = 98,
			CpuPercent = 31,
			VramBytes = 6979321856
		};
	}
}
