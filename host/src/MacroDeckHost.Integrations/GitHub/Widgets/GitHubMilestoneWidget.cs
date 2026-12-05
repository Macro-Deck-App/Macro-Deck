using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Milestone;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubMilestoneWidget(TimeProvider time) : IGitHubWidgetDefinition
{
	public const string Id = "github-milestone";

	private static readonly string[] _nullableString = ["string", "null"];

	public GitHubMilestoneWidget()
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
		return GitHubMilestoneOptions.Parse(data).Demand is { } demand ? [demand] : [];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = Effective(GitHubMilestoneOptions.Parse(context.Data), context.State.Value);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title ?? Selected(state.Value, options)?.Title ?? (UiText)Strings.Name(),
			() => Selected(state.Value, options)?.Url is { } url && Uri.TryCreate(url, UriKind.Absolute, out var parsed)
				? parsed
				: options.Repository is { } repository
					? state.Value.Endpoints.Path(repository + "/milestones")
					: null,
			() => GitHubMilestoneView.Body(context, options, time));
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
						GitHubMilestoneOptions.RepositoryKey,
						Strings.Config.Repository(),
						Strings.Config.RepositoryDescription(),
						"octocat/hello-world"),
					Text(data,
						GitHubMilestoneOptions.MilestoneKey,
						Strings.Config.Milestone(),
						Strings.Config.MilestoneDescription(),
						"v2.0"),
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Merged),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = Effective(GitHubMilestoneOptions.Parse(data), null);

		GitHubMilestone[] milestones =
		[
			new()
			{
				Number = 4,
				Title = options.Milestone ?? "v2.0",
				OpenIssues = 6,
				ClosedIssues = 18,
				DueOn = time.GetUtcNow().AddDays(9),
				Url = "https://github.com/octocat/hello-world/milestone/4"
			}
		];
		return GitHubWidgetState.Sample((options.Demand!, GitHubList.From(milestones)));
	}

	private static GitHubMilestoneOptions Effective(GitHubMilestoneOptions options, GitHubWidgetState? state)
	{
		return options.Demand is not null || state is { Results.Count: 0 }
			? options
			: options with { Repository = "octocat/hello-world" };
	}

	private static GitHubMilestone? Selected(GitHubWidgetState state, GitHubMilestoneOptions options)
	{
		return options.Demand is { } demand ? options.Select(state.Data<GitHubList<GitHubMilestone>>(demand)) : null;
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
			[GitHubMilestoneOptions.RepositoryKey] = string.Empty,
			[GitHubMilestoneOptions.MilestoneKey] = string.Empty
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
				[GitHubMilestoneOptions.RepositoryKey] = new { type = "string" },
				[GitHubMilestoneOptions.MilestoneKey] = new { type = "string" },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
