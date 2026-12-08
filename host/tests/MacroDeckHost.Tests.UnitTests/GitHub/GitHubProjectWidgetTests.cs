using System.Globalization;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Nodes;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubProjectWidgetTests
{
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000033";

	private static readonly string _widgetType = GitHubWidgetKeys.Qualified(GitHubProjectWidget.Id);

	private GitHubHub _hub = null!;
	private GitHubUiProvider _provider = null!;

	[SetUp]
	public void SetUp()
	{
		_hub = new GitHubHub();
		var resources = new BuiltInUiResources(GitHubIntegration.IntegrationId,
			new UiResourceStore(),
			typeof(GitHubIntegration));
		_provider = new GitHubUiProvider(_hub,
			() => resources,
			_ => null,
			(_, _) =>
			{
			});
	}

	[Test]
	public async Task The_widget_reads_the_items_of_the_chosen_project_of_the_chosen_owner()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new { account = WorkId, owner = "@octo-org", number = 5 });
		var demand = _hub.DemandsFor(WorkId).Single();

		Assert.Multiple(() =>
		{
			Assert.That(demand.Kind, Is.EqualTo(GitHubDemandKind.ProjectItems));
			Assert.That(demand.Params.Owner, Is.EqualTo("octo-org"));
			Assert.That(demand.Params.Number, Is.EqualTo(5));
		});
	}

	[Test]
	public async Task Items_are_counted_per_status_and_the_done_share_is_the_progress()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, number = 1 });

		Publish(Item(1, "Design", "Todo"),
			Item(2, "Build", "In Progress"),
			Item(3, "Review", "in progress"),
			Item(4, "Ship", "Done"),
			Item(5, "Triage", null));
		var root = Root(session);
		var groups = CalendarTree.Get(root, "tall");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "value")),
				Is.EqualTo("20%"));
			Assert.That(Count(groups, "Todo"), Is.EqualTo("1"));
			Assert.That(Count(groups, "In Progress"), Is.EqualTo("2"));
			Assert.That(Count(groups, "Done"), Is.EqualTo("1"));
			Assert.That(Count(groups, "No status"), Is.EqualTo("1"));
		});
	}

	[Test]
	public async Task A_status_count_keeps_its_whole_figure_when_the_row_is_narrow()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, number = 1 });

		Publish(Item(1, "Design", "Todo"));
		var groups = CalendarTree.Get(Root(session), "tall");

		Assert.That(CountNode(groups, "Todo").Properties.ContainsKey(UiComponentProperties.MinSize), Is.True);
	}

	[Test]
	public async Task A_project_larger_than_what_was_read_shows_its_counts_and_progress_as_lower_bounds()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, number = 1 });

		PublishOf(4, Item(1, "Design", "Todo"), Item(2, "Ship", "Done"));
		var root = Root(session);
		var groups = CalendarTree.Get(root, "tall");

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "value")),
				Is.EqualTo("25%"));
			Assert.That(Count(groups, "Todo"), Is.EqualTo("1+"));
			Assert.That(Count(groups, "Done"), Is.EqualTo("1+"));
		});
	}

	[Test]
	public async Task Large_lists_the_items_of_the_chosen_status()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, number = 1, status = "In Progress" });

		Publish(Item(1, "Design", "Todo"), Item(2, "Build", "In Progress"), Item(4, "Ship", "Done"));
		var large = CalendarTree.Get(Root(session), "large");
		var items = CalendarTree.Texts(CalendarTree.Get(large, "items"));

		Assert.Multiple(() =>
		{
			Assert.That(Fills(CalendarTree.Get(large, "items")), Is.True);
			Assert.That(Fills(CalendarTree.Get(large, "groups")), Is.False);
			Assert.That(items, Does.Contain("Build"));
			Assert.That(items, Does.Contain("#2"));
			Assert.That(items, Does.Not.Contain("Design"));
			Assert.That(items, Does.Not.Contain("Ship"));
		});
	}

	[Test]
	public async Task An_empty_project_shows_no_progress_and_an_empty_list()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, number = 1 });

		Publish();
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Text(CalendarTree.Get(CalendarTree.Get(root, "small"), "value")),
				Is.EqualTo("0%"));
			Assert.That(CalendarTree.Texts(CalendarTree.Get(root, "large")), Does.Contain("No items in this status."));
		});
	}

	[Test]
	public async Task A_token_without_the_project_scope_shows_the_missing_permission()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(new { account = WorkId, number = 1 });

		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult { Failure = new GitHubFailure(GitHubFailureKind.MissingPermission) });
		var root = Root(session);

		Assert.Multiple(() =>
		{
			Assert.That(CalendarTree.Texts(root),
				Does.Contain(
					"The token does not have permission for this. Allow the missing access in the integration settings."));
			Assert.That(CalendarTree.Find(root, "small"), Is.Null);
		});
	}

	[Test]
	public async Task Without_a_project_number_the_widget_asks_for_one()
	{
		_hub.Replace([Connected()]);

		await using var session = await OpenAsync(new { account = WorkId });

		Assert.Multiple(() =>
		{
			Assert.That(_hub.DemandsFor(WorkId), Is.Empty);
			Assert.That(CalendarTree.Texts(Root(session)),
				Does.Contain("Choose a project number in the widget settings."));
		});
	}

	[Test]
	public async Task The_sample_renders_without_any_account()
	{
		await using var session = await OpenAsync(new { }, true);

		Assert.That(CalendarTree.Texts(Root(session)), Does.Contain("40%"));
	}

	private static string? Count(UiNode groups, string status)
	{
		return CalendarTree.Text(CountNode(groups, status));
	}

	private static UiNode CountNode(UiNode groups, string status)
	{
		var row = CalendarTree.Flatten(groups)
			.Single(node => node.Children.Any(child => CalendarTree.Text(child) == status)
				&& node.Children.Any(child => child.Id.EndsWith(".count", StringComparison.Ordinal)));
		return CalendarTree.Get(row, "count");
	}

	private static GitHubProjectItem Item(long number, string title, string? status)
	{
		var text = number.ToString(CultureInfo.InvariantCulture);
		return new GitHubProjectItem
		{
			Id = "PVTI_" + text,
			Title = title,
			Type = "ISSUE",
			Status = status,
			Number = number,
			Repository = "octocat/hello-world",
			Url = "https://github.com/octocat/hello-world/issues/" + text
		};
	}

	private static GitHubAccountSnapshot Connected()
	{
		return new GitHubAccountSnapshot
		{
			EntryId = WorkId,
			Title = "Work",
			VariableKey = "work",
			Endpoints = GitHubEndpoints.GitHubCom,
			Login = "octocat",
			Connection = GitHubConnection.Connected
		};
	}

	private void Publish(params GitHubProjectItem[] items)
	{
		PublishOf(items.Length, items);
	}

	private void PublishOf(long total, params GitHubProjectItem[] items)
	{
		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult
			{
				Data = new GitHubProject("Roadmap",
					"https://github.com/orgs/octo-org/projects/1",
					total,
					GitHubList.From(items))
			});
	}

	private static bool Fills(UiNode node)
	{
		return node.Properties.TryGetValue(UiComponentProperties.Fill, out var fill) && fill.GetBoolean();
	}

	private static UiNode Root(IUiSession session)
	{
		return session.BuildTree().Root;
	}

	private async Task<IUiSession> OpenAsync(object data, bool sample = false)
	{
		return (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.WidgetSurface(_widgetType, data, sample),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}
}
