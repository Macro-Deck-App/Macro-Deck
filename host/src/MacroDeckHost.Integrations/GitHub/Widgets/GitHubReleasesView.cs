using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Releases;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubRepositoryRelease(string Repository, GitHubRelease? Release, GitHubFailure? Failure);

internal static class GitHubReleasesView
{
	public static UiElement Body(GitHubWidgetViewContext context, GitHubReleasesOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var state = context.State;

		IReadOnlyList<GitHubLine> Lines()
		{
			return GitHubReleasesView.Lines(Releases(state.Value), state.Value.Endpoints, options.Accent);
		}

		UiElement List(string key, int maximum, bool times)
		{
			return GitHubWidgetLines.List(key, Lines, maximum, () => Strings.Empty(), context.Commands.Open, times);
		}

		return GitHubWidgetLines.Gate(() => state.Value.Results.Count == 0,
			() => Common.NoRepository(),
			() => GitHubWidgetParts.Tiered("releases",
				() => Newest(context, options),
				new GitHubTier("large", 1.5, 2.5, () => List("large", 8, true)),
				new GitHubTier("tall", null, 1.5, () => List("tall", 4, false)),
				new GitHubTier("wide", 1.5, null, () => List("wide", 2, true))));
	}

	public static IReadOnlyList<GitHubRepositoryRelease> Releases(GitHubWidgetState state)
	{
		ArgumentNullException.ThrowIfNull(state);

		return
		[
			.. state.Results
				.Where(result => result.Result is not null && result.Demand.Params.Repository is not null)
				.Select(result => new GitHubRepositoryRelease(result.Demand.Params.Repository!,
					GitHubReleasesOptions.Latest(result.Result!.Data),
					result.Result.HasData ? null : result.Result.Failure))
				.OrderBy(item => item.Failure is null ? 0 : 1)
				.ThenByDescending(item => item.Release?.PublishedAt ?? DateTimeOffset.MinValue)
		];
	}

	public static IReadOnlyList<GitHubLine> Lines(
		IReadOnlyList<GitHubRepositoryRelease> releases,
		GitHubEndpoints endpoints,
		string accent)
	{
		ArgumentNullException.ThrowIfNull(releases);
		ArgumentNullException.ThrowIfNull(endpoints);

		return [.. releases.Select(item => Line(item, endpoints, accent))];
	}

	public static string Version(GitHubRelease release)
	{
		ArgumentNullException.ThrowIfNull(release);

		return release.TagName.Length > 0 ? release.TagName : release.Name ?? string.Empty;
	}

	private static GitHubLine Line(GitHubRepositoryRelease item, GitHubEndpoints endpoints, string accent)
	{
		var page = endpoints.Path(item.Repository + "/releases");
		if (item.Failure is { } failure)
		{
			return new GitHubLine(item.Repository,
				GitHubText.Failure(failure.Kind),
				LocalizedText.FromLiteral(item.Repository),
				null,
				GitHubWidgetStyle.Closed,
				page);
		}

		if (item.Release is not { } release)
		{
			return new GitHubLine(item.Repository,
				Strings.NoRelease(),
				LocalizedText.FromLiteral(item.Repository),
				null,
				GitHubWidgetStyle.Neutral,
				page);
		}

		return new GitHubLine(item.Repository,
			release.Prerelease ? Strings.Prerelease(Version(release)) : LocalizedText.FromLiteral(Version(release)),
			Strings.Detail((int)Math.Min(release.Downloads, int.MaxValue), item.Repository),
			release.PublishedAt,
			release.Prerelease ? GitHubWidgetStyle.Pending : accent,
			Uri.TryCreate(release.Url, UriKind.Absolute, out var url) ? url : page);
	}

	private static UiText Label(GitHubRepositoryRelease? item)
	{
		if (item is null)
		{
			return UiText.None();
		}

		return GitHubWidgetTime.Ago(item.Release?.PublishedAt) is { } ago
			? Strings.Published(item.Repository, ago)
			: item.Repository;
	}

	private static UiStack Newest(GitHubWidgetViewContext context, GitHubReleasesOptions options)
	{
		var state = context.State;

		GitHubRepositoryRelease? Find()
		{
			return Releases(state.Value).FirstOrDefault(item => item.Release is not null);
		}

		return new UiStack
		{
			Key = "small",
			Direction = UiComponentDirections.Vertical,
			Justify = UiComponentJustify.Center,
			Align = UiComponentAlignments.Center,
			Fill = true,
			Events =
			[
				UiEventHandler.On(UiComponentEvents.Press,
					_ => Find() is { } item
						? context.Commands.OpenText(item.Release!.Url)
						: UiEventOutcome.Accepted)
			],
			Children =
			[
				new UiTextRun
				{
					Key = "value",
					Text = UiText.Optional(() => Find()?.Release is { } release
						? Version(release)
						: Strings.NoRelease()),
					Size = GitHubWidgetStyle.CountText,
					MinSize = GitHubWidgetStyle.Text,
					Weight = UiComponentTextWeights.Bold,
					Color = UiValue.From(() => options.Accent),
					Align = UiComponentAlignments.Center,
					MaxLines = 1
				},
				new UiTextRun
				{
					Key = "label",
					Text = UiText.Optional(() => Label(Find())),
					Size = GitHubWidgetStyle.SmallText,
					Role = UiComponentTextRoles.Muted,
					Align = UiComponentAlignments.Center,
					MaxLines = 2
				}
			]
		};
	}
}
