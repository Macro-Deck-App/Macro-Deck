using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Protocol;

internal sealed class GitHubException : Exception
{
	public GitHubException(
		GitHubFailureKind kind,
		string message,
		Exception? innerException = null,
		string? detail = null,
		GitHubRateBucket? bucket = null,
		TimeSpan? retryAfter = null)
		: base(message, innerException)
	{
		Kind = kind;
		Detail = detail;
		Bucket = bucket;
		RetryAfter = retryAfter;
	}

	public GitHubFailureKind Kind { get; }

	public string? Detail { get; }

	public GitHubRateBucket? Bucket { get; }

	public TimeSpan? RetryAfter { get; }

	public GitHubFailure ToFailure()
	{
		return new GitHubFailure(Kind, Bucket);
	}
}
