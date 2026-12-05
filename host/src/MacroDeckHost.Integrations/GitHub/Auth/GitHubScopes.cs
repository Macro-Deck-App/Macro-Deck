using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Auth;

internal sealed record GitHubScopeOptions(
	bool PrivateRepositories,
	bool WriteActions,
	bool SecurityAlerts,
	bool Projects);

internal static class GitHubScopes
{
	public const string Repo = "repo";

	public const string PublicRepo = "public_repo";

	public const string ReadUser = "read:user";

	public const string ReadOrg = "read:org";

	public const string Notifications = "notifications";

	public const string SecurityEvents = "security_events";

	public const string ReadProject = "read:project";

	public const string Project = "project";

	public const string Workflow = "workflow";

	public const string Unknown = "unknown";

	// Classic OAuth scopes imply their narrower children, so a granted parent satisfies a child check.
	private static readonly Dictionary<string, string[]> _implied = new(StringComparer.Ordinal)
	{
		[Repo] = [PublicRepo, "repo:status", "repo_deployment", "repo:invite", SecurityEvents],
		[Project] = [ReadProject],
		["admin:org"] = ["write:org", ReadOrg],
		["write:org"] = [ReadOrg],
		["user"] = [ReadUser, "user:email", "user:follow"],
		["write:packages"] = ["read:packages"],
		["admin:repo_hook"] = ["write:repo_hook", "read:repo_hook"],
		["write:repo_hook"] = ["read:repo_hook"],
		["admin:public_key"] = ["write:public_key", "read:public_key"],
		["write:public_key"] = ["read:public_key"],
		["admin:gpg_key"] = ["write:gpg_key", "read:gpg_key"],
		["write:gpg_key"] = ["read:gpg_key"]
	};

	public static IReadOnlyList<string> For(GitHubScopeOptions options)
	{
		ArgumentNullException.ThrowIfNull(options);

		var scopes = new List<string> { ReadUser, ReadOrg, Notifications };
		var repo = options.PrivateRepositories || options.WriteActions;
		if (repo)
		{
			scopes.Add(Repo);
		}

		if (options.SecurityAlerts && !repo)
		{
			scopes.Add(SecurityEvents);
		}

		if (options.Projects)
		{
			scopes.Add(ReadProject);
		}

		return scopes;
	}

	public static string Join(IEnumerable<string> scopes)
	{
		return string.Join(' ', scopes);
	}

	public static bool Covers(IEnumerable<string> granted, string required)
	{
		ArgumentNullException.ThrowIfNull(granted);
		ArgumentNullException.ThrowIfNull(required);

		var pending = new Stack<string>(granted);
		var seen = new HashSet<string>(StringComparer.Ordinal);
		while (pending.Count > 0)
		{
			var scope = pending.Pop();
			if (!seen.Add(scope))
			{
				continue;
			}

			if (string.Equals(scope, required, StringComparison.Ordinal))
			{
				return true;
			}

			foreach (var child in _implied.GetValueOrDefault(scope) ?? [])
			{
				pending.Push(child);
			}
		}

		return false;
	}

	public static string? RequiredFor(GitHubDemandKind kind)
	{
		return kind switch
		{
			GitHubDemandKind.Notifications => Notifications,
			GitHubDemandKind.DependabotAlerts
				or GitHubDemandKind.CodeScanningAlerts
				or GitHubDemandKind.SecretScanningAlerts => SecurityEvents,
			GitHubDemandKind.ProjectItems => ReadProject,
			_ => null
		};
	}
}

internal sealed record GitHubGrantedScopes(bool Known, GitHubList<string> Scopes)
{
	public static readonly GitHubGrantedScopes Unknown = new(false, GitHubList<string>.Empty);

	public static GitHubGrantedScopes Of(IEnumerable<string> scopes)
	{
		return new GitHubGrantedScopes(true,
			GitHubList.From(scopes.Select(scope => scope.Trim()).Where(scope => scope.Length > 0).Distinct()));
	}

	public static GitHubGrantedScopes Parse(string? stored)
	{
		if (stored is null || string.Equals(stored.Trim(), GitHubScopes.Unknown, StringComparison.Ordinal))
		{
			return Unknown;
		}

		return Of(stored.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries));
	}

	public bool Covers(string required)
	{
		return !Known || GitHubScopes.Covers(Scopes, required);
	}

	public string Serialize()
	{
		return Known ? GitHubScopes.Join(Scopes) : GitHubScopes.Unknown;
	}
}
