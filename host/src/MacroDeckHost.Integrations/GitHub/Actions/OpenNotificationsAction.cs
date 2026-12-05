using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.GitHub.Protocol;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenNotifications;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenNotificationsAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[Repository(false)])
{
	public const string ActionId = "open-notifications";

	protected override Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		string? repository = null;
		if (run.Text(RepositoryParameter) is { } text)
		{
			repository = GitHubUrls.NormalizeRepository(text) ?? throw Invalid(ActionErrors.EnterRepository());
		}

		return OpenAsync(GitHubActionUrls.Notifications(run.Endpoints, repository), run.CancellationToken);
	}
}
