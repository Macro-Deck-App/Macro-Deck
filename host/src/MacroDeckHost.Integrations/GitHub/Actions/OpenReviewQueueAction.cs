using MacroDeck.Sdk.Actions;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenReviewQueue;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenReviewQueueAction(IGitHubActionTarget target)
	: GitHubAction(ActionId, ActionStrings.Name(), ActionStrings.Description(), target, [])
{
	public const string ActionId = "open-review-queue";

	protected override Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		return OpenAsync(GitHubActionUrls.ReviewQueue(run.Endpoints), run.CancellationToken);
	}
}
