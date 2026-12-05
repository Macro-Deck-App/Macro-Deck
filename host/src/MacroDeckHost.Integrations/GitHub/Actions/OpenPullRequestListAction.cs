using MacroDeck.Sdk.Actions;
using ActionStrings = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.OpenPullRequestList;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal sealed class OpenPullRequestListAction(IGitHubActionTarget target)
	: GitHubAction(ActionId,
		ActionStrings.Name(),
		ActionStrings.Description(),
		target,
		[
			.. GitHubListScope.Parameters(),
			ActionParameter.Text(GitHubListScope.AuthorParameter, Params.Author(), Params.LoginDescription()),
			ActionParameter.Text(ReviewerParameter, Params.Reviewer(), Params.ReviewerDescription()),
			ActionParameter.Text(GitHubListScope.LabelsParameter, Params.Labels(), Params.LabelsDescription()),
			ActionParameter.Choice(DraftParameter,
				[
					Option(AnyDraft, Params.DraftAny()),
					Option(OnlyDrafts, Params.DraftOnly()),
					Option(NoDrafts, Params.DraftExclude())
				],
				Params.Draft(),
				defaultValue: AnyDraft)
		])
{
	public const string ActionId = "open-pull-request-list";

	public const string ReviewerParameter = "reviewer";

	public const string DraftParameter = "draft";

	public const string AnyDraft = "any";

	public const string OnlyDrafts = "draft";

	public const string NoDrafts = "ready";

	protected override Task<ActionResult> RunAsync(GitHubActionRun run)
	{
		var draft = run.Text(DraftParameter) switch
		{
			OnlyDrafts => "true",
			NoDrafts => "false",
			_ => null
		};
		var filter = GitHubListScope.Filter(run,
		[
			("is", "open"),
			("author", GitHubActionValues.Login(run.Value(GitHubListScope.AuthorParameter))),
			("review-requested", GitHubActionValues.Login(run.Value(ReviewerParameter))),
			("draft", draft)
		]);
		return OpenAsync(GitHubActionUrls.PullRequestList(run.Endpoints, filter), run.CancellationToken);
	}
}
