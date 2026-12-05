using System.Globalization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.MarkNotificationsRead;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class MarkNotificationsReadAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			LiteralChoice(ScopeParameter,
				[
					Option(AllScope, Params.MarkAll()),
					Option(RepositoryScope, Params.MarkRepository()),
					Option(ThreadScope, Params.MarkThread())
				],
				Params.MarkScope(),
				AllScope),
			Repository().OnlyWhen(ScopeParameter, RepositoryScope),
			ActionParameter.Text(ThreadParameter, Params.ThreadId(), Params.ThreadIdDescription())
				.OnlyWhen(ScopeParameter, ThreadScope)
		])
{
	public const string ActionId = "mark-notifications-read";

	public const string ScopeParameter = "scope";

	public const string ThreadParameter = "threadId";

	public const string AllScope = "all";

	public const string RepositoryScope = "repository";

	public const string ThreadScope = "thread";

	protected override async Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		if (run.Account?.TokenKind == GitHubTokenKind.FineGrained)
		{
			return ActionResult.Failed(ActionErrorCodes.Unavailable,
				GitHubText.Failure(GitHubFailureKind.FeatureUnavailable));
		}

		switch (run.Text(ScopeParameter))
		{
			case RepositoryScope:
				var repository = run.Repository();
				await run.Client().MarkRepositoryNotificationsReadAsync(repository, run.CancellationToken);
				break;
			case ThreadScope:
				var thread = GitHubActionValues.Id(run.Value(ThreadParameter))
					?? throw Invalid(ActionErrors.EnterThreadId());
				await run.Client()
					.MarkThreadReadAsync(thread.ToString(CultureInfo.InvariantCulture),
						run.CancellationToken);
				break;
			default:
				await run.Client().MarkAllNotificationsReadAsync(run.CancellationToken);
				break;
		}

		Target.RefreshWhere(run.EntryId(), demand => demand.Kind == GitHubDemandKind.Notifications);
		return ActionResult.Success();
	}
}
