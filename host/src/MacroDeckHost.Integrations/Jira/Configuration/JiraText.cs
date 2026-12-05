using MacroDeck.Localization;
using MacroDeck.Sdk.Links;
using MacroDeckHost.Integrations.Jira.State;
using Errors = MacroDeckHost.Localization.AppStrings.Integrations.Jira.Errors;

namespace MacroDeckHost.Integrations.Jira.Configuration;

internal static class JiraText
{
	public static LocalizedText Failure(JiraFailure failure, string? detail = null)
	{
		return failure switch
		{
			JiraFailure.Unauthorized => Errors.Unauthorized(),
			JiraFailure.Forbidden => Errors.Forbidden(),
			JiraFailure.NotFound => Errors.NotFound(),
			JiraFailure.RateLimited => Errors.RateLimited(),
			JiraFailure.Timeout => Errors.Timeout(),
			JiraFailure.Incompatible => Errors.Incompatible(),
			JiraFailure.Rejected when !string.IsNullOrWhiteSpace(detail) => Errors.Rejected(detail),
			JiraFailure.Rejected => Errors.RejectedPlain(),
			_ => Errors.Unreachable()
		};
	}

	public static LocalizedText Connection(JiraConnection connection)
	{
		return connection switch
		{
			JiraConnection.Unauthorized => Errors.Unauthorized(),
			JiraConnection.Forbidden => Errors.Forbidden(),
			JiraConnection.RateLimited => Errors.RateLimited(),
			JiraConnection.Timeout => Errors.Timeout(),
			JiraConnection.Incompatible => Errors.Incompatible(),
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
