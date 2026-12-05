using MacroDeckHost.Integrations.Jira.State;

namespace MacroDeckHost.Integrations.Jira.Protocol;

internal sealed class JiraException : Exception
{
	public JiraException(
		JiraFailure failure,
		string message,
		Exception? innerException = null,
		string? detail = null,
		TimeSpan? retryAfter = null)
		: base(message, innerException)
	{
		Failure = failure;
		Detail = detail;
		RetryAfter = retryAfter;
	}

	public JiraFailure Failure { get; }

	public string? Detail { get; }

	public TimeSpan? RetryAfter { get; }
}
