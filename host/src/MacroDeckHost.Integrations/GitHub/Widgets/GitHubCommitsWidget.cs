using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Commits;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubCommitsWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-commits";

	private const string SampleRepository = "octocat/hello-world";

	private static readonly string[] _nullableString = ["string", "null"];

	private static readonly int[] _sampleWeeks = [4, 9, 6, 12, 3, 8, 15, 11, 7, 14, 10, 13];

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
		var options = GitHubCommitsOptions.Parse(data);
		return options.Repository is { } repository ? options.Demands(repository) : [];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubCommitsOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => state.Value.First?.Demand.Params.Repository is { } repository
				? options.Page(state.Value.Endpoints, repository)
				: null,
			() => GitHubCommitsView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubCommitsConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubCommitsOptions.Parse(data);
		var repository = options.Repository ?? SampleRepository;
		var now = GitHubWidgetTime.Now;
		GitHubCommit[] commits =
		[
			Commit("8f3c2a1d9e", WidgetText.Resolve(Strings.Sample.FirstMessage(), culture), now.AddHours(-2)),
			Commit("4b7e91c03a", WidgetText.Resolve(Strings.Sample.SecondMessage(), culture), now.AddHours(-20)),
			Commit("c19a5f62b8", WidgetText.Resolve(Strings.Sample.ThirdMessage(), culture), now.AddDays(-2))
		];
		var demands = options.Demands(repository);
		var activity = new GitHubCommitActivity(false,
			GitHubList.From(_sampleWeeks.Select((total, index) => new GitHubWeeklyCommits(
				DateOnly.FromDateTime(now.UtcDateTime).AddDays(7 * (index - _sampleWeeks.Length)),
				total,
				GitHubList<int>.Empty))));
		return options.Daily
			? GitHubWidgetState.Sample((demands[0], GitHubList.From(commits)))
			: GitHubWidgetState.Sample((demands[0], GitHubList.From(commits)), (demands[1], activity));
	}

	private static GitHubCommit Commit(string sha, string message, DateTimeOffset date)
	{
		return new GitHubCommit
		{
			Sha = sha,
			Message = message,
			Author = GitHubWidgetState.SampleAccount.Login,
			Url = "https://github.com/" + SampleRepository + "/commit/" + sha,
			Date = date
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubCommitsOptions.RepositoryKey] = string.Empty,
			[GitHubCommitsOptions.BranchKey] = string.Empty,
			[GitHubCommitsOptions.RangeKey] = GitHubCommitsOptions.QuarterRange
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
				[GitHubCommitsOptions.RepositoryKey] = new { type = "string" },
				[GitHubCommitsOptions.BranchKey] = new { type = "string" },
				[GitHubCommitsOptions.RangeKey] = new { type = "string", @enum = GitHubCommitsOptions.Ranges },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
