using MacroDeck.Localization;
using MacroDeck.Sdk.Links;
using MacroDeckHost.Integrations.GitHub.State;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.GitHub.Errors;

namespace MacroDeckHost.Integrations.GitHub.Configuration;

internal static class GitHubText
{
	public static LocalizedText Failure(GitHubFailureKind kind)
	{
		return kind switch
		{
			GitHubFailureKind.Unauthorized => Errors.Unauthorized(),
			GitHubFailureKind.MissingPermission => Errors.MissingPermission(),
			GitHubFailureKind.NotFound => Errors.NotFound(),
			GitHubFailureKind.FeatureDisabled => Errors.FeatureDisabled(),
			GitHubFailureKind.FeatureUnavailable => Errors.FeatureUnavailable(),
			GitHubFailureKind.RateLimited => Errors.RateLimited(),
			GitHubFailureKind.Timeout => Errors.Timeout(),
			GitHubFailureKind.Invalid => Errors.Invalid(),
			_ => Errors.Unreachable()
		};
	}

	public static LocalizedText Browser(HostBrowserOpenResult result)
	{
		return result switch
		{
			HostBrowserOpenResult.Opened => default,
			HostBrowserOpenResult.Unsupported => Errors.BrowserUnsupported(),
			HostBrowserOpenResult.HostLocked => Errors.BrowserHostLocked(),
			HostBrowserOpenResult.OutsideInteraction => Errors.BrowserOutsideInteraction(),
			_ => Errors.BrowserRefused()
		};
	}
}
