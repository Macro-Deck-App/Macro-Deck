using MacroDeck.Localization;
using MacroDeck.Ui.Components;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Deployments;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubDeploymentsView
{
	private const int ShortSha = 7;

	public static UiElement Body(GitHubWidgetViewContext context, GitHubDeploymentsOptions options)
	{
		ArgumentNullException.ThrowIfNull(context);
		ArgumentNullException.ThrowIfNull(options);

		var state = context.State;

		IReadOnlyList<GitHubLine> Lines()
		{
			return GitHubDeploymentsView.Lines(state.Value, options.Accent);
		}

		UiElement List(string key, int maximum, bool times)
		{
			return GitHubWidgetLines.List(key, Lines, maximum, () => Strings.Empty(), context.Commands.Open, times);
		}

		return GitHubWidgetLines.Gate(() => state.Value.Results.Count == 0,
			() => Common.NoRepository(),
			() => GitHubWidgetParts.Tiered("deployments",
				() => Newest(context, options.Accent),
				new GitHubTier("large", 1.5, 2.5, () => List("large", 7, true)),
				new GitHubTier("tall", null, 1.5, () => List("tall", 4, false)),
				new GitHubTier("wide", 1.5, null, () => List("wide", 2, true))));
	}

	public static IReadOnlyList<GitHubDeployment> Environments(GitHubList<GitHubDeployment>? deployments)
	{
		return deployments is null
			? []
			:
			[
				.. deployments.GroupBy(deployment => deployment.Environment, StringComparer.Ordinal)
					.Select(group => group.OrderByDescending(Updated).ThenByDescending(item => item.Id).First())
					.OrderByDescending(Updated)
			];
	}

	public static Uri OpenUrl(GitHubDeployment deployment, GitHubEndpoints endpoints, string repository)
	{
		ArgumentNullException.ThrowIfNull(deployment);
		ArgumentNullException.ThrowIfNull(endpoints);

		return deployment.LatestStatus?.Url is { } url && Uri.TryCreate(url, UriKind.Absolute, out var parsed)
			? parsed
			: endpoints.Path(repository + "/deployments");
	}

	public static string Color(string? state, string success)
	{
		return state switch
		{
			"success" => success,
			"failure" or "error" => GitHubWidgetStyle.Closed,
			"in_progress" or "queued" or "pending" => GitHubWidgetStyle.Pending,
			_ => GitHubWidgetStyle.Neutral
		};
	}

	public static LocalizedText StateName(string? state)
	{
		return state switch
		{
			"success" => Strings.State.Success(),
			"failure" => Strings.State.Failure(),
			"error" => Strings.State.Error(),
			"inactive" => Strings.State.Inactive(),
			"in_progress" => Strings.State.InProgress(),
			"queued" => Strings.State.Queued(),
			"pending" => Strings.State.Pending(),
			_ => Strings.State.Unknown()
		};
	}

	private static IReadOnlyList<GitHubLine> Lines(GitHubWidgetState state, string accent)
	{
		var result = state.First;
		if (result?.Demand.Params.Repository is not { } repository)
		{
			return [];
		}

		return
		[
			.. Environments(result.Result?.Data as GitHubList<GitHubDeployment>)
				.Select(deployment => new GitHubLine(deployment.Environment,
					Strings.Row(deployment.Environment, StateName(deployment.LatestStatus?.State)),
					LocalizedText.FromLiteral(Detail(deployment)),
					Updated(deployment),
					Color(deployment.LatestStatus?.State, accent),
					OpenUrl(deployment, state.Endpoints, repository)))
		];
	}

	private static string? Detail(GitHubDeployment deployment)
	{
		var sha = deployment.Sha is { Length: > ShortSha } full ? full[..ShortSha] : deployment.Sha;
		string?[] parts = [deployment.Ref, sha, deployment.Creator];
		var shown = parts.OfType<string>().Where(part => part.Length > 0).ToList();
		return shown.Count == 0 ? null : string.Join(" · ", shown);
	}

	private static DateTimeOffset Updated(GitHubDeployment deployment)
	{
		return deployment.LatestStatus?.CreatedAt ?? deployment.CreatedAt ?? DateTimeOffset.MinValue;
	}

	private static UiStack Newest(GitHubWidgetViewContext context, string accent)
	{
		var state = context.State;

		GitHubDeployment? Find()
		{
			var environments = Environments(state.Value.First?.Result?.Data as GitHubList<GitHubDeployment>);
			return environments.Count > 0 ? environments[0] : null;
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
					_ => Find() is { } deployment
						&& state.Value.First?.Demand.Params.Repository is { } repository
							? context.Commands.Open(OpenUrl(deployment, state.Value.Endpoints, repository))
							: UiEventOutcome.Accepted)
			],
			Children =
			[
				new UiTextRun
				{
					Key = "value",
					Text = UiText.Optional(() => Find() is { } deployment
						? StateName(deployment.LatestStatus?.State)
						: Strings.Empty()),
					Size = GitHubWidgetStyle.TitleText,
					MinSize = GitHubWidgetStyle.Text,
					Weight = UiComponentTextWeights.Bold,
					Color = UiValue.From(() => Color(Find()?.LatestStatus?.State, accent)),
					Align = UiComponentAlignments.Center,
					MaxLines = 2
				},
				new UiTextRun
				{
					Key = "label",
					Text = UiText.From(() => Find()?.Environment),
					Size = GitHubWidgetStyle.SmallText,
					Role = UiComponentTextRoles.Muted,
					Align = UiComponentAlignments.Center,
					MaxLines = 1
				}
			]
		};
	}
}
