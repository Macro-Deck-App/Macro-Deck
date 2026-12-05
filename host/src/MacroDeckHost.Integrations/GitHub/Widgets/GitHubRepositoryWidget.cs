using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Repository;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubRepositoryWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-repository";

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
		return GitHubRepositoryOptions.Parse(data).Demands();
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubRepositoryOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : options.Repository ?? (UiText)Strings.Name(),
			() => GitHubRepositoryView.Page(state.Value, options),
			() => GitHubRepositoryView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubRepositoryConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubRepositoryOptions.Parse(data);
		var repository = options.Repository ?? SampleRepository;
		var details = new GitHubRepository
		{
			FullName = repository,
			Url = "https://github.com/" + repository,
			Stars = 2481,
			Forks = 316,
			Watchers = 87,
			OpenIssues = 42,
			OpenPullRequests = 9
		};
		var release = new GitHubRelease
		{
			Id = 1,
			TagName = "v3.2.0",
			Url = "https://github.com/" + repository + "/releases/tag/v3.2.0",
			Assets =
			[
				new GitHubReleaseAsset("app-windows.zip", 12840, 0, null),
				new GitHubReleaseAsset("app-macos.dmg", 6120, 0, null)
			]
		};
		return GitHubWidgetState.Sample((GitHubDemand.ForRepository(GitHubDemandKind.Repository, repository), details),
			(GitHubDemand.ForRepository(GitHubDemandKind.LatestRelease, repository), new GitHubLatestRelease(release)));
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubRepositoryOptions.RepositoryKey] = string.Empty,
			[GitHubRepositoryOptions.MetricsKey] = GitHubRepositoryOptions.Metrics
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
				[GitHubRepositoryOptions.RepositoryKey] = new { type = "string" },
				[GitHubRepositoryOptions.MetricsKey] = new
				{
					type = "array", items = new { type = "string", @enum = GitHubRepositoryOptions.Metrics }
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
