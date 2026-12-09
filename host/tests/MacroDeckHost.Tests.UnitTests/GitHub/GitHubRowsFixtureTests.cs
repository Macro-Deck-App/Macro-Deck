using System.Globalization;
using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Serialization;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubRowsFixtureTests
{
	private const string FixtureName = "conformance-github-rows-tree.json";
	private const string WorkId = "6a4c0d2e-0000-0000-0000-000000000033";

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
	public async Task The_measured_github_rows_are_what_the_github_widgets_build()
	{
		var issue = Rename(await SampleRowAsync(GitHubIssuesWidget.Id,
				node => node.Children.Any(child => child.Id.EndsWith(".leading", StringComparison.Ordinal)
					&& CalendarTree.Text(child) == "#1347")),
			"rows.issue");
		var status = Rename(await SampleRowAsync(GitHubStatusWidget.Id,
				node => node.Id.EndsWith(".overall", StringComparison.Ordinal)),
			"rows.status");
		var counts = Rename(await SampleRowAsync(GitHubSecurityAlertsWidget.Id,
				node => node.Id.EndsWith(".counts", StringComparison.Ordinal)),
			"rows.counts");
		var project = Rename(await ProjectRowAsync(), "rows.project");
		var tree = new UiTree
		{
			Revision = 0,
			Surface = new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
			Root = new UiNode
			{
				Id = "rows",
				Type = issue.Type,
				RequiredComponentVersion = issue.RequiredComponentVersion,
				Properties = new Dictionary<string, JsonElement>(StringComparer.Ordinal)
				{
					[UiComponentProperties.Direction] = JsonSerializer.SerializeToElement("vertical"),
					[UiComponentProperties.Gap] = Element("{\"basis\":0.055,\"maxOfCell\":0.058333333333333334}"),
					[UiComponentProperties.Padding] = Element("{\"basis\":0.1,\"maxOfCell\":0.1}")
				},
				Children = [issue, status, counts, project]
			}
		};
		var path = Path.Combine(FixtureDirectory(), FixtureName);
		var built = UiCanonicalJson.Serialize(tree);

		if (Environment.GetEnvironmentVariable("MACRODECK_UPDATE_GENERATED") == "1")
		{
			await File.WriteAllTextAsync(path, built + "\n");
		}

		Assert.That(built,
			Is.EqualTo((await File.ReadAllTextAsync(path)).Trim()),
			"A GitHub row changed: regenerate "
			+ FixtureName
			+ " with MACRODECK_UPDATE_GENERATED=1 and re-measure it.");
	}

	private async Task<UiNode> SampleRowAsync(string widgetId, Func<UiNode, bool> match)
	{
		await using var session = await OpenAsync(widgetId, new { }, true);

		return CalendarTree.Flatten(session.BuildTree().Root).First(match);
	}

	private async Task<UiNode> ProjectRowAsync()
	{
		_hub.Replace([Connected()]);
		await using var session = await OpenAsync(GitHubProjectWidget.Id, new { account = WorkId, number = 1 }, false);
		var items = Enumerable.Range(1, 500).Select(number => Item(number, "Todo")).ToArray();
		_hub.Publish(WorkId,
			_hub.DemandsFor(WorkId).Single(),
			new GitHubDemandResult
			{
				Data = new GitHubProject("Roadmap",
					"https://github.com/orgs/octo-org/projects/1",
					612,
					GitHubList.From(items))
			});

		return CalendarTree.Flatten(session.BuildTree().Root)
			.First(node => node.Children.Any(child => child.Id.EndsWith(".count", StringComparison.Ordinal)
				&& CalendarTree.Text(child) == "500+"));
	}

	private async Task<IUiSession> OpenAsync(string widgetId, object data, bool sample)
	{
		return (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = CalendarWidgetHarness.WidgetSurface(GitHubWidgetKeys.Qualified(widgetId), data, sample),
				UiModelVersion = 1
			},
			CancellationToken.None))!;
	}

	private static UiNode Rename(UiNode node, string id)
	{
		return Rename(node, node.Id, id);
	}

	private static UiNode Rename(UiNode node, string from, string to)
	{
		var properties = new Dictionary<string, JsonElement>(node.Properties, StringComparer.Ordinal);

		if (CalendarTree.Text(node) is { } text)
		{
			properties[UiComponentProperties.Text] = JsonSerializer.SerializeToElement(text);
		}

		return node with
		{
			Id = to + node.Id[from.Length..],
			Properties = properties,
			Children = [.. node.Children.Select(child => Rename(child, from, to))],
			Fallback = node.Fallback is null ? null : Rename(node.Fallback, from, to)
		};
	}

	private static JsonElement Element(string json)
	{
		using var document = JsonDocument.Parse(json);

		return document.RootElement.Clone();
	}

	private static GitHubProjectItem Item(int number, string status)
	{
		var text = number.ToString(CultureInfo.InvariantCulture);
		return new GitHubProjectItem
		{
			Id = "PVTI_" + text,
			Title = "Item " + text,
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

	private static string FixtureDirectory()
	{
		var directory = new DirectoryInfo(TestContext.CurrentContext.TestDirectory);
		while (directory is not null && !Directory.Exists(Path.Combine(directory.FullName, "ui-model", "fixtures")))
		{
			directory = directory.Parent;
		}

		Assert.That(directory, Is.Not.Null, "the repository root carrying ui-model/fixtures was not found");

		return Path.Combine(directory!.FullName, "ui-model", "fixtures", "component-profile");
	}
}
