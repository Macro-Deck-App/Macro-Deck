namespace MacroDeckHost.Integrations.GitHub.Auth;

internal enum GitHubTokenKind
{
	OAuth,
	Classic,
	FineGrained
}

internal static class GitHubTokenKinds
{
	public const string OAuthValue = "oauth";

	public const string ClassicValue = "classic";

	public const string FineGrainedValue = "fine-grained";

	public static GitHubTokenKind Detect(string token)
	{
		ArgumentNullException.ThrowIfNull(token);

		if (token.StartsWith("github_pat_", StringComparison.Ordinal))
		{
			return GitHubTokenKind.FineGrained;
		}

		return token.StartsWith("gho_", StringComparison.Ordinal) || token.StartsWith("ghu_", StringComparison.Ordinal)
			? GitHubTokenKind.OAuth
			: GitHubTokenKind.Classic;
	}

	public static string Serialize(GitHubTokenKind kind)
	{
		return kind switch
		{
			GitHubTokenKind.OAuth => OAuthValue,
			GitHubTokenKind.FineGrained => FineGrainedValue,
			_ => ClassicValue
		};
	}

	public static GitHubTokenKind Parse(string? stored)
	{
		return stored switch
		{
			OAuthValue => GitHubTokenKind.OAuth,
			FineGrainedValue => GitHubTokenKind.FineGrained,
			_ => GitHubTokenKind.Classic
		};
	}
}
