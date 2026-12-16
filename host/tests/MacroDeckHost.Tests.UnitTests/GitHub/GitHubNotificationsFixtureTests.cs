using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Serialization;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GitHub;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Widgets;
using MacroDeckHost.Tests.UnitTests.Calendar;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.GitHub;

[TestFixture]
internal sealed class GitHubNotificationsFixtureTests
{
	private GitHubUiProvider _provider = null!;

	[SetUp]
	public void SetUp()
	{
		var resources = new BuiltInUiResources(GitHubIntegration.IntegrationId,
			new UiResourceStore(),
			typeof(GitHubIntegration));
		_provider = new GitHubUiProvider(new GitHubHub(),
			() => resources,
			_ => null,
			(_, _) =>
			{
			});
	}

	[TestCase("en", "conformance-github-notifications-tree.json")]
	[TestCase("de", "conformance-github-notifications-de-tree.json")]
	public async Task The_measured_github_notifications_tree_is_what_the_widget_builds(
		string culture,
		string fixtureName)
	{
		var surface = CalendarWidgetHarness.WidgetSurface(GitHubWidgetKeys.Qualified(GitHubNotificationsWidget.Id),
			new { },
			true);
		var attributes = new Dictionary<string, JsonElement>(surface.Attributes, StringComparer.Ordinal)
		{
			[UiWidgetSurfaceAttributes.Culture] = JsonSerializer.SerializeToElement(culture)
		};
		await using var session = (await _provider.CreateSessionAsync(new UiSessionRequest
			{
				Surface = surface with { Attributes = attributes },
				UiModelVersion = 1
			},
			CancellationToken.None))!;
		var tree = new UiTree
		{
			Revision = 0,
			Surface = new UiSurface { Kind = UiSurfaceKinds.Widget, SessionMode = UiSessionModes.Shared },
			Root = Resolved(session.BuildTree().Root, culture)
		};
		var path = Path.Combine(FixtureDirectory(), fixtureName);
		var built = UiCanonicalJson.Serialize(tree);

		if (Environment.GetEnvironmentVariable("MACRODECK_UPDATE_GENERATED") == "1")
		{
			await File.WriteAllTextAsync(path, built + "\n");
		}

		Assert.That(built,
			Is.EqualTo((await File.ReadAllTextAsync(path)).Trim()),
			"The GitHub Notifications widget changed: regenerate "
			+ fixtureName
			+ " with MACRODECK_UPDATE_GENERATED=1 and re-measure it.");
	}

	private static UiNode Resolved(UiNode node, string culture)
	{
		return node with
		{
			Properties = node.Properties.ToDictionary(property => property.Key,
				property => Resolved(property.Value, culture),
				StringComparer.Ordinal),
			Children = [.. node.Children.Select(child => Resolved(child, culture))],
			Fallback = node.Fallback is null ? null : Resolved(node.Fallback, culture)
		};
	}

	private static JsonElement Resolved(JsonElement value, string culture)
	{
		return JsonSerializer.SerializeToElement(Resolved(JsonNode.Parse(value.GetRawText()), culture));
	}

	private static JsonNode? Resolved(JsonNode? value, string culture)
	{
		switch (value)
		{
			case JsonObject localized when localized.ContainsKey("$localized"):
				var text = CalendarTree.Read(JsonSerializer.SerializeToElement(localized));
				return JsonValue.Create(TestLocalization.Resolve(text, culture));
			case JsonObject members:
				var copy = new JsonObject();
				foreach (var (name, member) in members)
				{
					copy[name] = Resolved(member, culture);
				}

				return copy;
			case JsonArray items:
				return new JsonArray([.. items.Select(item => Resolved(item, culture))]);
			default:
				return value?.DeepClone();
		}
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
