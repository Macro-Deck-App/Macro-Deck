using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.GitHub.Protocol;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenRepository;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenRepositoryAction(IGitHubActionTarget target)
	: GitHubAction(ActionId, ActionStrings.Name(), ActionStrings.Description(), target, [Repository()])
{
	public const string ActionId = "open-repository";

	protected override Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		return OpenAsync(GitHubUrls.Repository(run.Endpoints, run.Repository()), run.CancellationToken);
	}
}
