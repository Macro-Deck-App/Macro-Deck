using System.Text;
using System.Text.Json;
using MacroDeckHost.Integrations.GitHub.Protocol;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed record GitHubIssuesOptions
{
	public const string ModeKey = "mode";

	public const string RepositoriesKey = "repositories";

	public const string OrganizationKey = "organization";

	public const string AssigneeKey = "assignee";

	public const string AuthorKey = "author";

	public const string LabelsKey = "labels";

	public const string MilestoneKey = "milestone";

	public const string SortKey = "sort";

	public const string FieldsKey = "fields";

	public const string CounterMode = "counter";

	public const string ListMode = "list";

	public const string CombinedMode = "combined";

	public const string NewestSort = "newest";

	public const string OldestSort = "oldest";

	public const string UpdatedSort = "updated";

	public const string CommentsSort = "comments";

	public const string NumberField = "number";

	public const string RepositoryField = "repository";

	public const string LabelsField = "labels";

	public const string AssigneeField = "assignee";

	public const string Me = "@me";

	public const int Limit = 20;

	public static readonly IReadOnlyList<string> Modes = [CounterMode, ListMode, CombinedMode];

	public static readonly IReadOnlyList<string> Sorts = [NewestSort, OldestSort, UpdatedSort, CommentsSort];

	public static readonly IReadOnlyList<string> Fields = [NumberField, RepositoryField, LabelsField, AssigneeField];

	public static readonly IReadOnlyList<string> DefaultFields = [NumberField, RepositoryField];

	public string Mode { get; init; } = CombinedMode;

	public IReadOnlyList<string> Repositories { get; init; } = [];

	public string? Organization { get; init; }

	public string? Assignee { get; init; }

	public string? Author { get; init; }

	public IReadOnlyList<string> Labels { get; init; } = [];

	public string? Milestone { get; init; }

	public string Sort { get; init; } = NewestSort;

	public IReadOnlyList<string> VisibleFields { get; init; } = DefaultFields;

	public string Accent { get; init; } = GitHubWidgetStyle.Open;

	public string? Title { get; init; }

	public static GitHubIssuesOptions Parse(JsonElement data)
	{
		var fields = GitHubWidgetData.List(data, FieldsKey);
		var hasFields = data.ValueKind == JsonValueKind.Object && data.TryGetProperty(FieldsKey, out _);

		return new GitHubIssuesOptions
		{
			Mode = GitHubWidgetData.Choice(data, ModeKey, Modes, CombinedMode),
			Repositories =
			[
				.. GitHubWidgetData.List(data, RepositoriesKey)
					.Select(GitHubUrls.NormalizeRepository)
					.OfType<string>()
					.Distinct(StringComparer.OrdinalIgnoreCase)
			],
			Organization = GitHubWidgetData.String(data, OrganizationKey),
			Assignee = GitHubWidgetData.String(data, AssigneeKey),
			Author = GitHubWidgetData.String(data, AuthorKey),
			Labels = GitHubWidgetData.List(data, LabelsKey),
			Milestone = GitHubWidgetData.String(data, MilestoneKey),
			Sort = GitHubWidgetData.Choice(data, SortKey, Sorts, NewestSort),
			VisibleFields = hasFields
				? [.. fields.Where(field => Fields.Contains(field, StringComparer.Ordinal))]
				: DefaultFields,
			Accent = GitHubWidgetData.Color(data, GitHubWidgetKeys.AccentColorKey, GitHubWidgetStyle.Open),
			Title = GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey)
		};
	}

	public bool Shows(string field)
	{
		return VisibleFields.Contains(field, StringComparer.Ordinal);
	}

	public string Query(string? login)
	{
		var query = new StringBuilder("is:issue is:open archived:false");
		foreach (var repository in Repositories)
		{
			query.Append(" repo:").Append(repository);
		}

		Append(query, "org", Organization, login);
		var assignee = Assignee;
		if (Repositories.Count == 0 && Organization is null && Assignee is null && Author is null)
		{
			assignee = Me;
		}

		Append(query, "assignee", assignee, login);
		Append(query, "author", Author, login);
		foreach (var label in Labels)
		{
			Append(query, "label", label, login);
		}

		Append(query, "milestone", Milestone, login);
		query.Append(" sort:")
			.Append(Sort switch
			{
				OldestSort => "created-asc",
				UpdatedSort => "updated-desc",
				CommentsSort => "comments-desc",
				_ => "created-desc"
			});
		return query.ToString();
	}

	private static void Append(StringBuilder query, string qualifier, string? value, string? login)
	{
		if (value is null)
		{
			return;
		}

		var resolved = string.Equals(value, Me, StringComparison.OrdinalIgnoreCase)
			? login ?? Me
			: value.TrimStart('@');
		query.Append(' ').Append(qualifier).Append(':').Append(Quote(resolved));
	}

	private static string Quote(string value)
	{
		var cleaned = value.Replace("\"", string.Empty, StringComparison.Ordinal);
		return cleaned.Any(char.IsWhiteSpace) ? "\"" + cleaned + "\"" : cleaned;
	}
}
