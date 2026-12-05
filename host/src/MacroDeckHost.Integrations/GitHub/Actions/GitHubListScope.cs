using MacroDeck.Sdk.Actions;
using ActionErrors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Errors;
using Params = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Actions.Params;

namespace MacroDeckHost.Integrations.GitHub.Actions;

internal static class GitHubListScope
{
	public const string ScopeParameter = "scope";

	public const string OrganizationParameter = "organization";

	public const string LabelsParameter = "labels";

	public const string AuthorParameter = "author";

	public const string RepositoryScope = "repository";

	public const string OrganizationScope = "organization";

	public static IReadOnlyList<ActionParameter> Parameters()
	{
		return
		[
			GitHubAction.LiteralChoice(ScopeParameter,
				[
					GitHubAction.Option(RepositoryScope, Params.ScopeRepository()),
					GitHubAction.Option(OrganizationScope, Params.ScopeOrganization())
				],
				Params.Scope(),
				RepositoryScope),
			GitHubAction.Repository().OnlyWhen(ScopeParameter, RepositoryScope),
			ActionParameter.Text(OrganizationParameter, Params.Organization(), Params.OrganizationDescription())
				.OnlyWhen(ScopeParameter, OrganizationScope)
		];
	}

	public static GitHubListFilter Filter(
		GitHubActionRun run,
		IEnumerable<(string Qualifier, string? Value)> qualifiers)
	{
		var filter = new GitHubListFilter
		{
			Qualifiers =
			[
				.. qualifiers.Where(pair => pair.Value is not null).Select(pair => (pair.Qualifier, pair.Value!)),
				.. GitHubActionValues.List(run.Value(LabelsParameter)).Select(label => ("label", label))
			]
		};
		if (string.Equals(run.Text(ScopeParameter), OrganizationScope, StringComparison.Ordinal))
		{
			return filter with
			{
				Organization = GitHubActionValues.Owner(run.Value(OrganizationParameter))
				?? throw GitHubAction.Invalid(ActionErrors.EnterOrganization())
			};
		}

		return filter with { Repository = run.Repository() };
	}
}
