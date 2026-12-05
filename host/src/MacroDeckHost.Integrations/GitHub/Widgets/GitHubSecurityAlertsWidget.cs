using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Options = MacroDeckHost.Integrations.GitHub.Widgets.GitHubSecurityAlertsOptions;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.SecurityAlerts;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubSecurityAlertsWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-security-alerts";

	private const string SampleRepository = "octocat/hello-world";

	private static readonly string[] _nullableString = ["string", "null"];

	public string LocalId => Id;

	public WidgetTypeDescriptor Descriptor()
	{
		return new WidgetTypeDescriptor(Id,
			Strings.Name(),
			Strings.Description(),
			DefaultData(),
			Schema(),
			true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor]
		};
	}

	public IReadOnlyList<GitHubDemand> Demands(JsonElement data, GitHubAccountSnapshot? account)
	{
		return Options.Parse(data).Demands();
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = Options.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => options.Repositories.Count == 1
				? state.Value.Endpoints.Path(options.Repositories[0] + "/security")
				: null,
			() => GitHubSecurityAlertsView.Body(context, options),
			true);
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubSecurityAlertsConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = Options.Parse(data) is { Repositories.Count: > 0 } parsed
			? parsed
			: Options.Parse(data) with { Repositories = [SampleRepository] };
		var now = GitHubWidgetTime.Now;
		var repository = options.Repositories[0];
		GitHubSecurityAlert[] dependabot =
		[
			Alert(41, "dependabot", "critical", Strings.Sample.FirstSummary(), "lodash", now.AddHours(-6), culture),
			Alert(38, "dependabot", "medium", Strings.Sample.SecondSummary(), "axios", now.AddDays(-3), culture)
		];
		GitHubSecurityAlert[] codeScanning =
		[
			Alert(12, "code-scanning", "high", Strings.Sample.ThirdSummary(), null, now.AddDays(-1), culture)
		];
		return GitHubWidgetState.Sample([
			.. options.Demands()
				.Where(demand => demand.Params.Repository == repository)
				.Select(demand => (demand, (object)GitHubList.From(demand.Kind switch
				{
					GitHubDemandKind.DependabotAlerts => dependabot,
					GitHubDemandKind.CodeScanningAlerts => codeScanning,
					_ => []
				})))
		]);
	}

	private static GitHubSecurityAlert Alert(
		long number,
		string tool,
		string severity,
		LocalizedString summary,
		string? package,
		DateTimeOffset created,
		string? culture)
	{
		return new GitHubSecurityAlert
		{
			Number = number,
			Tool = tool,
			Severity = severity,
			Summary = WidgetText.Resolve(summary, culture),
			Package = package,
			Url = "https://github.com/" + SampleRepository + "/security",
			CreatedAt = created
		};
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[Options.RepositoriesKey] = string.Empty,
			[Options.TypesKey] = Options.Types,
			[Options.SeveritiesKey] = Options.Severities
		});
	}

	private static string Schema()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[GitHubWidgetKeys.AccountKey] = new { type = "string" },
				[GitHubWidgetKeys.TitleKey] = new { type = "string" },
				[Options.RepositoriesKey] = new { type = "string" },
				[Options.TypesKey] = new { type = "array", items = new { type = "string", @enum = Options.Types } },
				[Options.SeveritiesKey] = new
				{
					type = "array", items = new { type = "string", @enum = Options.Severities }
				},
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
