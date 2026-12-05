using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Localization;
using Common = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;
using Options = MacroDeckHost.Integrations.GitHub.Widgets.GitHubSecurityAlertsOptions;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.SecurityAlerts;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubSecurityAlertsConfigView
{
	public static UiElement Build(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var options = Options.Parse(data);
		var repositories
			= new UiState<string>(GitHubWidgetData.String(data, Options.RepositoriesKey) ?? string.Empty);
		var types = new UiState<IReadOnlyList<string>>(options.VisibleTypes);
		var severities = new UiState<IReadOnlyList<string>>(options.VisibleSeverities);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "heading", Text = Strings.Name() },
					GitHubWidgetConfig.Account(data, accounts),
					GitHubWidgetConfig.Title(data),
					new UiStringInput
					{
						Key = Options.RepositoriesKey,
						Label = AppStrings.Widgets.GitHub.Issues.Config.Repositories(),
						Description = Common.RepositoriesDescription(),
						Placeholder = "octocat/hello-world, octocat/spoon-knife",
						Binding = Bind.To(repositories)
					},
					new UiMultiSelectInput
					{
						Key = Options.TypesKey,
						Label = Strings.Config.Types(),
						Description = Strings.Config.TypesDescription(),
						Binding = Bind.To(types),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(Options.DependabotType, Strings.Tool.Dependabot()),
							UiOption.Of(Options.CodeScanningType, Strings.Tool.CodeScanning()),
							UiOption.Of(Options.SecretScanningType, Strings.Tool.SecretScanning())
						])
					},
					new UiMultiSelectInput
					{
						Key = Options.SeveritiesKey,
						Label = Strings.Config.Severities(),
						Description = Strings.Config.SeveritiesDescription(),
						Binding = Bind.To(severities),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(Options.Critical, Strings.Severity.Critical()),
							UiOption.Of(Options.High, Strings.Severity.High()),
							UiOption.Of(Options.Medium, Strings.Severity.Medium()),
							UiOption.Of(Options.Low, Strings.Severity.Low()),
							UiOption.Of(Options.Other, Strings.Severity.Other())
						])
					},
					GitHubWidgetConfig.Accent(data, GitHubWidgetStyle.Open),
					GitHubWidgetConfig.Appearance(data)
				]
			}
		};
	}
}
