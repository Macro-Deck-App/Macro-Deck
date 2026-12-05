using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.ActivityFeed;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubActivityFeedView
{
	private const string BranchPrefix = "refs/heads/";

	private const string TagPrefix = "refs/tags/";

	public static UiElement Body(GitHubWidgetViewContext context, GitHubActivityFeedOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var state = context.State;

		IReadOnlyList<GitHubLine> Lines()
		{
			return GitHubActivityFeedView.Lines(state.Value, options);
		}

		UiElement List(string key, int maximum, bool times)
		{
			return GitHubWidgetLines.List(key, Lines, maximum, () => Strings.Empty(), context.Commands.Open, times);
		}

		return GitHubWidgetLines.Gate(() => state.Value.Results.Count == 0,
			() => Common.NoRepository(),
			() => GitHubWidgetParts.Tiered("feed",
				() => List("small", 1, false),
				new GitHubTier("large", 1.5, 2.5, () => List("large", 8, true)),
				new GitHubTier("tall", null, 1.5, () => List("tall", 4, false)),
				new GitHubTier("wide", 1.5, null, () => List("wide", 2, true))));
	}

	public static IReadOnlyList<GitHubLine> Lines(GitHubWidgetState state, GitHubActivityFeedOptions options)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(options);

		var failures = state.Results
			.Where(result => result.Result is { Failure: not null, HasData: false })
			.Select(result => new GitHubLine("failure-" + result.Demand.Params.Repository,
				GitHubText.Failure(result.Result!.Failure!.Kind),
				LocalizedText.FromLiteral(result.Demand.Params.Repository),
				null,
				GitHubWidgetStyle.Closed,
				null));
		var events = state.Results
			.SelectMany(result => result.Result?.Data as GitHubList<GitHubEvent> ?? GitHubList<GitHubEvent>.Empty)
			.Where(item => options.Shows(GitHubActivityFeedOptions.Category(item.Type)))
			.DistinctBy(item => item.Id)
			.OrderByDescending(item => item.CreatedAt ?? DateTimeOffset.MinValue)
			.Select(item => Line(item, state.Endpoints, options.Accent));
		return [.. failures, .. events];
	}

	public static LocalizedText Sentence(GitHubEvent item)
	{
		ArgumentNullException.ThrowIfNull(item);

		var actor = item.Actor ?? string.Empty;
		var target = Target(item);
		return item.Type switch
		{
			"IssuesEvent" => item.Action switch
			{
				"opened" => Strings.Event.IssueOpened(actor, target),
				"closed" => Strings.Event.IssueClosed(actor, target),
				"reopened" => Strings.Event.IssueReopened(actor, target),
				_ => Strings.Event.IssueUpdated(actor, target)
			},
			"PullRequestEvent" => item.Action switch
			{
				"opened" => Strings.Event.PullRequestOpened(actor, target),
				"closed" => Strings.Event.PullRequestClosed(actor, target),
				"reopened" => Strings.Event.PullRequestReopened(actor, target),
				_ => Strings.Event.PullRequestUpdated(actor, target)
			},
			"PullRequestReviewEvent" => Strings.Event.Reviewed(actor, target),
			"IssueCommentEvent"
				or "CommitCommentEvent"
				or "PullRequestReviewCommentEvent"
				or "DiscussionCommentEvent" => Strings.Event.Commented(actor, target),
			"PushEvent" => Strings.Event.Pushed(actor, target),
			"ReleaseEvent" => Strings.Event.Released(actor, target),
			"CreateEvent" => Strings.Event.Created(actor, target),
			"DeleteEvent" => Strings.Event.Deleted(actor, target),
			"ForkEvent" => Strings.Event.Forked(actor, target),
			"WatchEvent" => Strings.Event.Starred(actor, target),
			_ => Strings.Event.Other(actor, target)
		};
	}

	private static GitHubLine Line(GitHubEvent item, GitHubEndpoints endpoints, string accent)
	{
		return new GitHubLine(item.Id,
			Sentence(item),
			LocalizedText.FromLiteral(Detail(item)),
			item.CreatedAt,
			GitHubActivityFeedOptions.Category(item.Type) switch
			{
				GitHubActivityFeedOptions.IssuesType => GitHubWidgetStyle.Open,
				GitHubActivityFeedOptions.PullRequestsType => GitHubWidgetStyle.Merged,
				GitHubActivityFeedOptions.ReleasesType => GitHubWidgetStyle.Pending,
				GitHubActivityFeedOptions.OtherType => GitHubWidgetStyle.Neutral,
				_ => accent
			},
			Url(item, endpoints));
	}

	private static string Target(GitHubEvent item)
	{
		if (item.Number is { } number)
		{
			return "#" + number.ToString(CultureInfo.InvariantCulture);
		}

		return item.Type switch
		{
			"PushEvent" or "CreateEvent" or "DeleteEvent" when ShortRef(item.Ref) is { } reference => reference,
			"ReleaseEvent" when item.Title is { Length: > 0 } title => title,
			_ => item.Repository ?? string.Empty
		};
	}

	private static string? Detail(GitHubEvent item)
	{
		return item.Number is not null && item.Title is { Length: > 0 } title
			? item.Repository is { } repository ? repository + " · " + title : title
			: item.Repository;
	}

	private static Uri? Url(GitHubEvent item, GitHubEndpoints endpoints)
	{
		if (item.Url is { } url && Uri.TryCreate(url, UriKind.Absolute, out var parsed))
		{
			return parsed;
		}

		if (item.Repository is not { } repository)
		{
			return null;
		}

		if (item.Type != "PushEvent" || ShortRef(item.Ref) is not { } branch)
		{
			return endpoints.Path(repository);
		}

		var path = string.Join('/', branch.Split('/').Select(Uri.EscapeDataString));
		return endpoints.Path(repository + "/commits/" + path);
	}

	private static string? ShortRef(string? reference)
	{
		if (reference is null)
		{
			return null;
		}

		if (reference.StartsWith(BranchPrefix, StringComparison.Ordinal))
		{
			return reference[BranchPrefix.Length..];
		}

		return reference.StartsWith(TagPrefix, StringComparison.Ordinal) ? reference[TagPrefix.Length..] : reference;
	}
}
