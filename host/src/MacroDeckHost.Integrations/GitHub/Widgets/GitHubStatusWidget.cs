using System.Text.Json;
using MacroDeck.Sdk.Widgets;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Status;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubStatusWidget(TimeProvider time) : IGitHubWidgetDefinition
{
	public const string Id = "github-status";

	private static readonly string[] _nullableString = ["string", "null"];

	public GitHubStatusWidget()
		: this(TimeProvider.System)
	{
	}

	public string LocalId => Id;

	public bool UsesAccount => false;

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
		return [GitHubDemand.Status];
	}

	public UiElement BuildView(GitHubWidgetViewContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		var title = GitHubWidgetData.String(context.Data, GitHubWidgetKeys.TitleKey);
		return GitHubWidgetFrame.Build(context,
			() => title ?? (UiText)Strings.Name(),
			() => GitHubStatusClient.StatusPage,
			() => GitHubStatusView.Body(context));
	}

	public UiElement BuildConfigView(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "heading", Text = Strings.Name() },
					GitHubWidgetConfig.Title(data),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}

	public GitHubWidgetState Sample(JsonElement data, string? culture)
	{
		GitHubStatusComponent[] components =
		[
			new("sample-git", "Git Operations", "operational"),
			new("sample-actions", "Actions", "degraded_performance"),
			new("sample-pages", "Pages", "operational")
		];
		GitHubStatusIncident[] incidents =
		[
			new()
			{
				Id = "sample-incident",
				Name = WidgetText.Resolve(Strings.Sample.IncidentName(), culture),
				Status = "investigating",
				Impact = "minor",
				Url = GitHubStatusClient.StatusPage.ToString(),
				UpdatedAt = time.GetUtcNow().AddMinutes(-12)
			}
		];
		return GitHubWidgetState.Sample((GitHubDemand.Status,
			new GitHubStatusSummary
			{
				Indicator = "minor",
				UpdatedAt = time.GetUtcNow(),
				Components = GitHubList.From(components),
				Incidents = GitHubList.From(incidents)
			}));
	}

	private static string DefaultData()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object> { [GitHubWidgetKeys.TitleKey] = string.Empty });
	}

	private static string Schema()
	{
		return JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[GitHubWidgetKeys.TitleKey] = new { type = "string" },
				[GitHubWidgetKeys.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});
	}
}
