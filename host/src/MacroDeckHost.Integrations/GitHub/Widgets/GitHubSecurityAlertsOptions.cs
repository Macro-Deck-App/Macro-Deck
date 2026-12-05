using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubSecurityAlertsOptions
{
	public const string RepositoriesKey = "repositories";

	public const string TypesKey = "types";

	public const string SeveritiesKey = "severities";

	public const string DependabotType = "dependabot";

	public const string CodeScanningType = "codeScanning";

	public const string SecretScanningType = "secretScanning";

	public const string Critical = "critical";

	public const string High = "high";

	public const string Medium = "medium";

	public const string Low = "low";

	public const string Other = "other";

	public const int Limit = GitHubPageSizes.Alerts;

	public static readonly IReadOnlyList<string> Types = [DependabotType, CodeScanningType, SecretScanningType];

	public static readonly IReadOnlyList<string> Severities = [Critical, High, Medium, Low, Other];

	public IReadOnlyList<string> Repositories { get; init; } = [];

	public IReadOnlyList<string> VisibleTypes { get; init; } = Types;

	public IReadOnlyList<string> VisibleSeverities { get; init; } = Severities;

	public string Accent { get; init; } = GitHubWidgetStyle.Open;

	public string? Title { get; init; }

	public static GitHubSecurityAlertsOptions Parse(JsonElement data)
	{
		return new GitHubSecurityAlertsOptions
		{
			Repositories =
			[
				.. GitHubWidgetData.List(data, RepositoriesKey)
					.Select(GitHubUrls.NormalizeRepository)
					.OfType<string>()
					.Distinct(StringComparer.OrdinalIgnoreCase)
			],
			VisibleTypes = Selection(data, TypesKey, Types),
			VisibleSeverities = Selection(data, SeveritiesKey, Severities),
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Open),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public IReadOnlyList<GitHubDemand> Demands()
	{
		return
		[
			.. Repositories.SelectMany(repository => VisibleTypes.Select(type
				=> GitHubDemand.ForRepository(Kind(type), repository, Limit)))
		];
	}

	public static GitHubDemandKind Kind(string type)
	{
		return type switch
		{
			CodeScanningType => GitHubDemandKind.CodeScanningAlerts,
			SecretScanningType => GitHubDemandKind.SecretScanningAlerts,
			_ => GitHubDemandKind.DependabotAlerts
		};
	}

	public static string Severity(string? severity)
	{
		return severity?.ToLowerInvariant() switch
		{
			"critical" => Critical,
			"high" or "error" => High,
			"medium" or "moderate" or "warning" => Medium,
			"low" or "note" => Low,
			_ => Other
		};
	}

	public static int Rank(string severity)
	{
		for (var index = 0; index < Severities.Count; index++)
		{
			if (string.Equals(Severities[index], severity, StringComparison.Ordinal))
			{
				return index;
			}
		}

		return Severities.Count;
	}

	public bool Shows(string severity)
	{
		return VisibleSeverities.Contains(severity, StringComparer.Ordinal);
	}

	private static IReadOnlyList<string> Selection(JsonElement data, string key, IReadOnlyList<string> all)
	{
		var present = data.ValueKind == JsonValueKind.Object && data.TryGetProperty(key, out _);
		return present
			? [.. GitHubWidgetData.List(data, key).Where(value => all.Contains(value, StringComparer.Ordinal))]
			: all;
	}
}
