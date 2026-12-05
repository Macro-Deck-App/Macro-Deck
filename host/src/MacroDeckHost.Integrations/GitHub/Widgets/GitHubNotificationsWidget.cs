using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using IssueStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Issues;
using PullRequestStrings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.PullRequests;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Notifications;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubNotificationsWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-notifications";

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
		return [GitHubNotificationsOptions.Parse(data).Demand()];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubNotificationsOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => GitHubNotificationsView.Page(state.Value, options),
			() => GitHubNotificationsView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubNotificationsConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubNotificationsOptions.Parse(data);
		GitHubNotification[] items =
		[
			Item("1",
				WidgetText.Resolve(PullRequestStrings.Sample.FirstTitle(), culture),
				"PullRequest",
				"review_requested",
				"https://github.com/octocat/hello-world/pull/2048"),
			Item("2",
				WidgetText.Resolve(IssueStrings.Sample.FirstTitle(), culture),
				"Issue",
				"mention",
				"https://github.com/octocat/hello-world/issues/1347"),
			Item("3",
				"v3.2.0",
				"Release",
				"subscribed",
				"https://github.com/octocat/hello-world/releases")
		];
		return GitHubWidgetState.Sample((options.Demand(), new GitHubNotifications(GitHubList.From(items))));
	}

	private static GitHubNotification Item(string id, string title, string type, string reason, string url)
	{
		return new GitHubNotification
		{
			Id = id,
			Repository = "octocat/hello-world",
			Title = title,
			SubjectType = type,
			Reason = reason,
			Unread = true,
			Url = url
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubNotificationsOptions.RepositoryKey] = string.Empty,
			[GitHubNotificationsOptions.ReasonsKey] = Array.Empty<string>()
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
				[GitHubNotificationsOptions.RepositoryKey] = new { type = "string" },
				[GitHubNotificationsOptions.ReasonsKey] = new
				{
					type = "array", items = new { type = "string", @enum = GitHubNotificationsOptions.Reasons }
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
