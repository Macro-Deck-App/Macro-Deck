using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.ActivityFeed;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubActivityFeedWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-activity-feed";

	private const string SampleRepository = "octocat/hello-world";

	private static readonly string[] _nullableString = ["string", "null"];

	public string LocalId => Id;

	public WidgetTypeDescriptor Descriptor()
	{
		return new WidgetTypeDescriptor(Id,
			Strings.Name(),
			Strings.Description(),
			DefaultData(),
			Schema(),
			true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor]
		};
	}

	public IReadOnlyList<GitHubDemand> Demands(JsonElement data, GitHubAccountSnapshot? account)
	{
		return GitHubActivityFeedOptions.Parse(data).Demands();
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubActivityFeedOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => state.Value.Results.Count == 1
				&& state.Value.Results[0].Demand.Params.Repository is { } repository
					? GitHubUrls.Repository(state.Value.Endpoints, repository)
					: null,
			() => GitHubActivityFeedView.Body(context, options),
			true);
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubActivityFeedConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubActivityFeedOptions.Parse(data);
		var now = GitHubWidgetTime.Now;
		GitHubEvent[] events =
		[
			new()
			{
				Id = "3",
				Type = "PullRequestEvent",
				Action = "opened",
				Actor = "octocat",
				Repository = SampleRepository,
				Number = 1351,
				Title = WidgetText.Resolve(Strings.Sample.PullRequestTitle(), culture),
				Url = "https://github.com/" + SampleRepository + "/pull/1351",
				CreatedAt = now.AddMinutes(-12)
			},
			new()
			{
				Id = "2",
				Type = "PushEvent",
				Actor = "monalisa",
				Repository = SampleRepository,
				Ref = "refs/heads/main",
				Size = 3,
				CreatedAt = now.AddHours(-3)
			},
			new()
			{
				Id = "1",
				Type = "IssuesEvent",
				Action = "closed",
				Actor = "hubot",
				Repository = SampleRepository,
				Number = 1347,
				Title = WidgetText.Resolve(Strings.Sample.IssueTitle(), culture),
				Url = "https://github.com/" + SampleRepository + "/issues/1347",
				CreatedAt = now.AddDays(-1)
			}
		];
		var demands = options.Demands();
		var demand = demands.Count > 0
			? demands[0]
			: GitHubDemand.ForRepository(GitHubDemandKind.RepositoryEvents,
				SampleRepository,
				GitHubActivityFeedOptions.Limit);
		return GitHubWidgetState.Sample((demand, GitHubList.From(events)));
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubActivityFeedOptions.RepositoriesKey] = string.Empty,
			[GitHubActivityFeedOptions.TypesKey] = GitHubActivityFeedOptions.Types
		});
	}

	private static string Schema()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[GitHubWidgetKeys.AccountKey] = new { type = "string" },
				[GitHubWidgetKeys.TitleKey] = new { type = "string" },
				[GitHubActivityFeedOptions.RepositoriesKey] = new { type = "string" },
				[GitHubActivityFeedOptions.TypesKey] = new
				{
					type = "array", items = new { type = "string", @enum = GitHubActivityFeedOptions.Types }
				},
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
