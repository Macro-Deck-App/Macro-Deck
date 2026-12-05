using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.BranchStatus;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubBranchStatusWidget(TimeProvider time) : IGitHubWidgetDefinition
{
	public const string Id = "github-branch-status";

	private static readonly string[] _nullableString = ["string", "null"];

	public GitHubBranchStatusWidget()
		: this(TimeProvider.System)
	{
	}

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
		return GitHubBranchStatusOptions.Parse(data).Demands();
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = Effective(GitHubBranchStatusOptions.Parse(context.Data), context.State.Value);
		return GitHubWidgetFrame.Build(context,
			() => options.Title ?? options.Branch ?? (UiText)Strings.Name(),
			() => context.State.Value.Data<GitHubComparison>(options.Compare)?.Url is { } url
				&& Uri.TryCreate(url, UriKind.Absolute, out var parsed)
					? parsed
					: options.CompareUrl(context.State.Value.Endpoints),
			() => GitHubBranchStatusView.Body(context, options, time));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "heading", Text = Strings.Name() },
					GitHubWidgetConfig.Account(data, accounts),
					GitHubWidgetConfig.Title(data),
					Text(data,
						GitHubBranchStatusOptions.RepositoryKey,
						Strings.Config.Repository(),
						Strings.Config.RepositoryDescription(),
						"octocat/hello-world"),
					Text(data,
						GitHubBranchStatusOptions.BranchKey,
						Strings.Config.Branch(),
						Strings.Config.BranchDescription(),
						"feature/login"),
					Text(data,
						GitHubBranchStatusOptions.BaseKey,
						Strings.Config.Base(),
						Strings.Config.BaseDescription(),
						"main"),
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Open),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = Effective(GitHubBranchStatusOptions.Parse(data), null);
		var now = time.GetUtcNow();
		GitHubCommit[] commits =
		[
			new()
			{
				Sha = "7fd1a60b01f91b314f59955a4e4d4e80d8edf11d",
				Message = WidgetText.Resolve(Strings.Sample.CommitMessage(), culture),
				Author = GitHubWidgetState.SampleAccount.Login,
				Date = now.AddHours(-2)
			}
		];
		GitHubCheckRun[] runs = [new(1, "build", "completed", "success", null)];
		return GitHubWidgetState.Sample((options.Compare, new GitHubComparison("diverged", 3, 1, 3, null)),
			(options.Commits, GitHubList.From(commits)),
			(options.Statuses, new GitHubCombinedStatus("pending", 0, GitHubList<GitHubCommitStatus>.Empty)),
			(options.CheckRuns, new GitHubCheckRuns(1, GitHubList.From(runs))));
	}

	private static GitHubBranchStatusOptions Effective(GitHubBranchStatusOptions options, GitHubWidgetState? state)
	{
		return options.IsComplete || state is { Results.Count: 0 }
			? options
			: options with { Repository = "octocat/hello-world", Branch = "feature/login" };
	}

	private static UiStringInput Text(
		JsonElement data,
		string key,
		UiText label,
		UiText description,
		string placeholder)
	{
		var value = new UiState<string>(GitHubWidgetData.String(data, key) ?? string.Empty);

		return new UiStringInput
		{
			Key = key,
			Label = label,
			Description = description,
			Placeholder = placeholder,
			Binding = Bind.To(value)
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubBranchStatusOptions.RepositoryKey] = string.Empty,
			[GitHubBranchStatusOptions.BranchKey] = string.Empty,
			[GitHubBranchStatusOptions.BaseKey] = string.Empty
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
				[GitHubBranchStatusOptions.RepositoryKey] = new { type = "string" },
				[GitHubBranchStatusOptions.BranchKey] = new { type = "string" },
				[GitHubBranchStatusOptions.BaseKey] = new { type = "string" },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
