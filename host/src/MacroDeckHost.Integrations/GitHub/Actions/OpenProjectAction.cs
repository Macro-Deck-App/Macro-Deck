using MacroDeck.Sdk.Actions;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenProject;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenProjectAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			ActionParameter.Choice(OwnerTypeParameter,
				[Option(UserOwner, Params.OwnerUser()), Option(OrganizationOwner, Params.OwnerOrganization())],
				Params.OwnerType(),
				defaultValue: UserOwner,
				required: true),
			ActionParameter.Text(OwnerParameter, Params.Owner(), Params.OwnerDescription(), required: true),
			ActionParameter.Number(NumberParameter, Params.ProjectNumber(), min: 1, step: 1, required: true)
		])
{
	public const string ActionId = "open-project";

	public const string OwnerTypeParameter = "ownerType";

	public const string OwnerParameter = "owner";

	public const string NumberParameter = "number";

	public const string UserOwner = "user";

	public const string OrganizationOwner = "organization";

	protected override Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		if (GitHubActionValues.Owner(run.Value(OwnerParameter)) is not { } owner
			|| GitHubActionValues.Id(run.Value(NumberParameter)) is not { } number)
		{
			throw Invalid(ActionErrors.EnterProject());
		}

		var organization = string.Equals(run.Text(OwnerTypeParameter), OrganizationOwner, StringComparison.Ordinal);
		return OpenAsync(GitHubActionUrls.Project(run.Endpoints, organization, owner, number), run.CancellationToken);
	}
}
