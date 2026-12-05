using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Releases;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubReleasesWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-releases";

	private static readonly string[] _sampleRepositories = ["octocat/hello-world", "octocat/spoon-knife"];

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
		return GitHubReleasesOptions.Parse(data).Demands();
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubReleasesOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => state.Value.Results.Count == 1
				&& state.Value.Results[0].Demand.Params.Repository is { } repository
					? state.Value.Endpoints.Path(repository + "/releases")
					: null,
			() => GitHubReleasesView.Body(context, options),
			true);
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubReleasesConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubReleasesOptions.Parse(data);
		var now = GitHubWidgetTime.Now;
		var repositories = options.Repositories.Count > 0 ? options.Repositories : _sampleRepositories;
		return GitHubWidgetState.Sample([
			.. repositories.Select((repository, index) =>
			{
				var release = Release(index + 1,
					repository,
					index == 0 ? "v2.4.0" : "v1.9.2",
					now.AddDays(-(index * 9) - 2));
				var demand = options.Demand(repository);
				return (demand, demand.Kind == GitHubDemandKind.Releases
					? GitHubList.From([release])
					: (object)new GitHubLatestRelease(release));
			})
		]);
	}

	private static GitHubRelease Release(long id, string repository, string tag, DateTimeOffset published)
	{
		return new GitHubRelease
		{
			Id = id,
			TagName = tag,
			Url = "https://github.com/" + repository + "/releases/tag/" + tag,
			Author = GitHubWidgetState.SampleAccount.Login,
			PublishedAt = published,
			Assets = [new GitHubReleaseAsset("app.zip", tag.Length * 412, 1024, null)]
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubReleasesOptions.RepositoriesKey] = string.Empty,
			[GitHubReleasesOptions.PrereleasesKey] = false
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
				[GitHubReleasesOptions.RepositoriesKey] = new { type = "string" },
				[GitHubReleasesOptions.PrereleasesKey] = new { type = "boolean" },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
