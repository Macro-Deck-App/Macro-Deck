using System.Globalization;
using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Actions;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubActionsWidget : IGitHubWidgetDefinition
{
	public const string Id = "github-actions";

	private const string SampleTarget = "octocat/hello-world:ci.yml@main";

	private static readonly string[] _nullableString = ["string", "null"];

	public string LocalId => Id;

	public static Uri? Page(GitHubWidgetState state, GitHubActionsTarget target)
	{
		ArgumentNullException.ThrowIfNull(state);
		ArgumentNullException.ThrowIfNull(target);

		return state.Endpoints.Path(target.Workflow is { } workflow
			? target.Repository + "/actions/workflows/" + Uri.EscapeDataString(workflow)
			: target.Repository + "/actions");
	}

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
		return [.. GitHubActionsOptions.Parse(data).Targets.Select(target => target.Demand())];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var options = GitHubActionsOptions.Parse(context.Data);
		var state = context.State;
		return GitHubWidgetFrame.Build(context,
			() => options.Title is { } title ? (UiText)title : Strings.Name(),
			() => options.Targets.Count > 0 ? Page(state.Value, options.Targets[0]) : null,
			() => GitHubActionsView.Body(context, options));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return GitHubActionsConfigView.Build(data, accounts);
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		var options = GitHubActionsOptions.Parse(data);
		var targets
			= options.Targets.Count > 0 ? options.Targets : [GitHubActionsTarget.Parse(SampleTarget)!];
		var name = WidgetText.Resolve(Strings.Sample.WorkflowName(), culture);
		var start = new DateTimeOffset(2026, 5, 4, 9, 0, 0, TimeSpan.Zero);
		string[] conclusions = ["success", "success", "failure", "success", "cancelled", "success", "success"];
		var runs = conclusions.Select((conclusion, index) => new GitHubWorkflowRun
		{
			Id = 9000 - index,
			Name = name,
			Status = "completed",
			Conclusion = conclusion,
			RunNumber = 420 - index,
			Branch = "main",
			Url = "https://github.com/octocat/hello-world/actions/runs/"
				+ (9000 - index).ToString(CultureInfo.InvariantCulture),
			CreatedAt = start.AddHours(-index),
			RunStartedAt = start.AddHours(-index),
			UpdatedAt = start.AddHours(-index).AddSeconds(154 + index * 17)
		});
		var history = new GitHubWorkflowRuns(conclusions.Length, GitHubList.From(runs));
		return GitHubWidgetState.Sample([.. targets.Select(target => (target.Demand(), (object)history))]);
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[GitHubWidgetKeys.AccountKey] = string.Empty,
			[GitHubWidgetKeys.TitleKey] = string.Empty,
			[GitHubActionsOptions.WorkflowsKey] = string.Empty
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
				[GitHubActionsOptions.WorkflowsKey] = new { type = "string" },
				[GitHubWidgetKeys.AccentColorKey] = new { type = _nullableString },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
