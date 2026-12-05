using System.Collections;
using System.Globalization;
using System.Text;
using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;

namespace MacroDeckHost.Integrations.GitHub.Configuration;

internal sealed record GitHubWatchedWorkflow(string Repository, string Workflow);

internal sealed record GitHubConnectionSettings(GitHubEndpoints Endpoints, string Token)
{
	private bool PrintMembers(StringBuilder builder)
	{
		builder.Append("Endpoints = ").Append(Endpoints.Api);
		return true;
	}
}

internal sealed record GitHubAccountSettings
{
	public static readonly double[] Multipliers = [1, 2, 4];

	public required GitHubConnectionSettings Connection { get; init; }

	public string? Login { get; init; }

	public GitHubGrantedScopes Scopes { get; init; } = GitHubGrantedScopes.Unknown;

	public GitHubTokenKind TokenKind { get; init; } = GitHubTokenKind.Classic;

	public GitHubList<string> Repositories { get; init; } = GitHubList<string>.Empty;

	public GitHubList<GitHubWatchedWorkflow> Workflows { get; init; } = GitHubList<GitHubWatchedWorkflow>.Empty;

	public double RefreshMultiplier { get; init; } = 1;

	public GitHubEndpoints Endpoints => Connection.Endpoints;

	public static GitHubList<string>? ParseRepositories(string? raw, out string? invalid)
	{
		invalid = null;
		var values = ParseList(raw);
		if (values is null)
		{
			return null;
		}

		var repositories = new List<string>();
		foreach (var value in values)
		{
			if (GitHubUrls.NormalizeRepository(value) is { } repository)
			{
				if (!repositories.Contains(repository, StringComparer.OrdinalIgnoreCase))
				{
					repositories.Add(repository);
				}
			}
			else
			{
				invalid ??= value;
			}
		}

		return GitHubList.From(repositories);
	}

	public static GitHubList<GitHubWatchedWorkflow>? ParseWorkflows(string? raw, out string? invalid)
	{
		invalid = null;
		if (string.IsNullOrWhiteSpace(raw))
		{
			return GitHubList<GitHubWatchedWorkflow>.Empty;
		}

		try
		{
			using var document = JsonDocument.Parse(raw);
			if (document.RootElement.ValueKind != JsonValueKind.Array)
			{
				return null;
			}

			var workflows = new List<GitHubWatchedWorkflow>();
			foreach (var item in document.RootElement.EnumerateArray())
			{
				var repository = GitHubJson.String(item, GitHubConfigKeys.WorkflowRepository)?.Trim();
				var workflow = GitHubJson.String(item, GitHubConfigKeys.WorkflowFile)?.Trim();
				if (string.IsNullOrEmpty(repository) && string.IsNullOrEmpty(workflow))
				{
					continue;
				}

				if (GitHubUrls.NormalizeRepository(repository) is not { } normalized || string.IsNullOrEmpty(workflow))
				{
					invalid ??= $"{repository} {workflow}".Trim();
					continue;
				}

				var watched = new GitHubWatchedWorkflow(normalized, workflow);
				if (!workflows.Contains(watched))
				{
					workflows.Add(watched);
				}
			}

			return GitHubList.From(workflows);
		}
		catch (JsonException)
		{
			return null;
		}
	}

	public static string SerializeRepositories(IEnumerable<string> repositories)
	{
		return JsonSerializer.Serialize(repositories.ToArray());
	}

	public static string SerializeWorkflows(IEnumerable<GitHubWatchedWorkflow> workflows)
	{
		return JsonSerializer.Serialize(workflows.Select(workflow => new Dictionary<string, string>
			{
				[GitHubConfigKeys.WorkflowRepository] = workflow.Repository,
				[GitHubConfigKeys.WorkflowFile] = workflow.Workflow
			})
			.ToArray());
	}

	public static double ParseMultiplier(string? raw)
	{
		return double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
			&& Multipliers.Contains(value)
				? value
				: 1;
	}

	public static bool ParseBool(object? value)
	{
		return value switch
		{
			bool flag => flag,
			string text => string.Equals(text.Trim(), "true", StringComparison.OrdinalIgnoreCase),
			JsonElement { ValueKind: JsonValueKind.True } => true,
			_ => false
		};
	}

	public static IReadOnlyList<string>? ParseList(string? raw)
	{
		if (string.IsNullOrWhiteSpace(raw))
		{
			return [];
		}

		var text = raw.Trim();
		if (!text.StartsWith('['))
		{
			return [.. text.Split([',', '\n'], StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)];
		}

		try
		{
			using var document = JsonDocument.Parse(text);
			return
			[
				.. document.RootElement.EnumerateArray()
					.Select(item => item.ValueKind == JsonValueKind.String ? item.GetString()?.Trim() : null)
					.OfType<string>()
					.Where(item => item.Length > 0)
			];
		}
		catch (JsonException)
		{
			return null;
		}
		catch (InvalidOperationException)
		{
			return null;
		}
	}

	public static string? Text(object? value)
	{
		return value switch
		{
			null => null,
			string text => text,
			JsonElement { ValueKind: JsonValueKind.String } element => element.GetString(),
			JsonElement { ValueKind: JsonValueKind.Null or JsonValueKind.Undefined } => null,
			JsonElement element => element.GetRawText(),
			IFormattable formattable => formattable.ToString(null, CultureInfo.InvariantCulture),
			IEnumerable sequence => JsonSerializer.Serialize(sequence),
			_ => value.ToString()
		};
	}
}
