using MacroDeck.Sdk.Actions;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenLatestRelease;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenLatestReleaseAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			Repository(),
			ActionParameter.Toggle(PrereleasesParameter,
				Params.IncludePrereleases(),
				Params.IncludePrereleasesDescription())
		])
{
	public const string ActionId = "open-latest-release";

	public const string PrereleasesParameter = "includePrereleases";

	public const int ReleaseLimit = 10;

	protected override async Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		var repository = run.Repository();
		if (!GitHubActionValues.Flag(run.Value(PrereleasesParameter)))
		{
			return await OpenAsync(GitHubActionUrls.LatestRelease(run.Endpoints, repository), run.CancellationToken);
		}

		var releases = await run.Client().GetReleasesAsync(repository, ReleaseLimit, run.CancellationToken);
		var latest = releases.Data.FirstOrDefault(release => !release.Draft);
		var url = latest?.Url is { } link && Uri.TryCreate(link, UriKind.Absolute, out var parsed)
			? parsed
			: GitHubActionUrls.Releases(run.Endpoints, repository);
		return await OpenAsync(url, run.CancellationToken);
	}
}
