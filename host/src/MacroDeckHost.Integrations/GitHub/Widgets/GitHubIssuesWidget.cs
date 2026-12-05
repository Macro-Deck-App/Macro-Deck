using System.Globalization;
using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubIssuesWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-issues";

	private static readonly string[] _nullableString = ["string", "null"];

	public string LocalId => Id;

	public static GitHubDemand Demand(GitHubIssuesOptions options, string? login)
	{
		ArgumentNullException.ThrowIfNull(options);

		return GitHubDemand.Search(options.Query(login), GitHubIssuesOptions.Limit);
	}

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
		return [Demand(GitHubIssuesOptions.Parse(data), account?.Login)];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubIssuesOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => state.Value.Account is { } account
				? GitHubUrls.Search(account.Endpoints, options.Query(account.Login))
				: null,
			() => GitHubIssuesView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubIssuesConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubIssuesOptions.Parse(data);
		var account = GitHubWidgetState.SampleAccount;
		GitHubIssueItem[] items =
		[
			Item(1347,
				WidgetText.Resolve(Strings.Sample.FirstTitle(), culture),
				"octocat/hello-world",
				new GitHubLabel("bug", "d73a4a")),
			Item(1339,
				WidgetText.Resolve(Strings.Sample.SecondTitle(), culture),
				"octocat/hello-world",
				new GitHubLabel("enhancement", "a2eeef")),
			Item(512,
				WidgetText.Resolve(Strings.Sample.ThirdTitle(), culture),
				"octocat/spoon-knife",
				new GitHubLabel("documentation", "0075ca"))
		];
		return GitHubWidgetState.Sample((Demand(options, account.Login),
			new GitHubIssueSearch(12, GitHubList.From(items))));
	}

	private static GitHubIssueItem Item(long number, string title, string repository, GitHubLabel label)
	{
		var text = number.ToString(CultureInfo.InvariantCulture);
		return new GitHubIssueItem
		{
			Id = repository + "#" + text,
			Number = number,
			Title = title,
			Url = "https://github.com/" + repository + "/issues/" + text,
			Repository = repository,
			Author = GitHubWidgetState.SampleAccount.Login,
			Labels = [label],
			Assignees = [GitHubWidgetState.SampleAccount.Login!]
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubIssuesOptions.ModeKey] = GitHubIssuesOptions.CombinedMode,
			[GitHubIssuesOptions.RepositoriesKey] = string.Empty,
			[GitHubIssuesOptions.OrganizationKey] = string.Empty,
			[GitHubIssuesOptions.AssigneeKey] = string.Empty,
			[GitHubIssuesOptions.AuthorKey] = string.Empty,
			[GitHubIssuesOptions.LabelsKey] = string.Empty,
			[GitHubIssuesOptions.MilestoneKey] = string.Empty,
			[GitHubIssuesOptions.SortKey] = GitHubIssuesOptions.NewestSort,
			[GitHubIssuesOptions.FieldsKey] = GitHubIssuesOptions.DefaultFields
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
				[GitHubIssuesOptions.ModeKey] = new { type = "string", @enum = GitHubIssuesOptions.Modes },
				[GitHubIssuesOptions.RepositoriesKey] = new { type = "string" },
				[GitHubIssuesOptions.OrganizationKey] = new { type = "string" },
				[GitHubIssuesOptions.AssigneeKey] = new { type = "string" },
				[GitHubIssuesOptions.AuthorKey] = new { type = "string" },
				[GitHubIssuesOptions.LabelsKey] = new { type = "string" },
				[GitHubIssuesOptions.MilestoneKey] = new { type = "string" },
				[GitHubIssuesOptions.SortKey] = new { type = "string", @enum = GitHubIssuesOptions.Sorts },
				[GitHubIssuesOptions.FieldsKey] = new
				{
					type = "array", items = new { type = "string", @enum = GitHubIssuesOptions.Fields }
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
