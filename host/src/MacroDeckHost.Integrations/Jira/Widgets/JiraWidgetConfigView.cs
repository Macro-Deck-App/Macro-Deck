using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.Jira;

namespace MacroDeckHost.Integrations.Jira.Widgets;

internal static class JiraWidgetConfigView
{
	public const string ExampleJql = "project = PROJ AND statusCategory != Done";

	public static UiElement Build(JsonElement data, IReadOnlyList<JiraSnapshot> instances)
	{
		ArgumentNullException.ThrowIfNull(instances);

		var options = JiraWidgetSettings.Parse(data);
		var instance = new UiState<string>(options.InstanceId ?? string.Empty);
		var displayName = new UiState<string>(options.DisplayName ?? string.Empty);
		var view = new UiState<string>(options.View);
		var query = new UiState<string>(options.Query ?? string.Empty);
		var jql = new UiState<string>(options.Jql ?? string.Empty);
		var issueKey = new UiState<string>(options.IssueKey ?? string.Empty);
		var board = new UiState<string>(options.Board ?? string.Empty);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "heading", Text = Strings.Name() },
					new UiChoiceInput
					{
						Key = JiraWidgetType.InstanceKey,
						Label = Strings.Config.Instance(),
						Description = Strings.Config.InstanceDescription(),
						Placeholder = Strings.Config.FirstInstance(),
						Binding = Bind.To(instance),
						SupportsReset = true,
						DefaultValue = string.Empty,
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							.. instances.Select(candidate => UiOption.Of(candidate.EntryId, candidate.Title))
						])
					},
					new UiStringInput
					{
						Key = JiraWidgetType.DisplayNameKey,
						Label = Strings.Config.DisplayName(),
						Placeholder = Strings.Config.DisplayNamePlaceholder(),
						Binding = Bind.To(displayName)
					},
					new UiChoiceInput
					{
						Key = JiraWidgetType.ViewKey,
						Label = Strings.Config.View(),
						Description = Strings.Config.ViewDescription(),
						Binding = Bind.To(view),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							UiOption.Of(JiraWidgetType.AssignedView, Strings.Config.ViewAssigned()),
							UiOption.Of(JiraWidgetType.QueryView, Strings.Config.ViewQuery()),
							UiOption.Of(JiraWidgetType.SprintView, Strings.Config.ViewSprint()),
							UiOption.Of(JiraWidgetType.IssueView, Strings.Config.ViewIssue())
						])
					},
					new UiChoiceInput
					{
						Key = JiraWidgetType.QueryKey,
						Label = Strings.Config.Query(),
						Description = Strings.Config.QueryDescription(),
						Placeholder = Strings.Config.FirstQuery(),
						Binding = Bind.To(query),
						SupportsReset = true,
						DefaultValue = string.Empty,
						Options = UiValue.From<IReadOnlyList<UiOption>>(() =>
						[
							.. (Selected(instances, instance.Value)?.Queries ?? [])
							.Select(saved => UiOption.Of(saved.Name, saved.Name))
						]),
						VisibleWhen = When(JiraWidgetType.QueryView, view)
					},
					new UiStringInput
					{
						Key = JiraWidgetType.JqlKey,
						Label = Strings.Config.Jql(),
						Description = Strings.Config.JqlDescription(),
						Placeholder = ExampleJql,
						Binding = Bind.To(jql),
						VisibleWhen = When(JiraWidgetType.QueryView, view)
					},
					new UiStringInput
					{
						Key = JiraWidgetType.IssueKeyKey,
						Label = Strings.Config.IssueKey(),
						Placeholder = JiraWatchSettings.ExampleIssueKey,
						Binding = Bind.To(issueKey),
						VisibleWhen = When(JiraWidgetType.IssueView, view)
					},
					new UiChoiceInput
					{
						Key = JiraWidgetType.BoardKey,
						Label = Strings.Config.Board(),
						Description = Strings.Config.BoardDescription(),
						Placeholder = Strings.Config.FirstBoard(),
						Binding = Bind.To(board),
						SupportsReset = true,
						DefaultValue = string.Empty,
						Options = UiValue.From<IReadOnlyList<UiOption>>(() =>
						[
							.. (Selected(instances, instance.Value)?.Boards ?? [])
							.Select(configured
								=> UiOption.Of(JiraWatchSettings.BoardValue(configured.Id), configured.Name))
						]),
						VisibleWhen = When(JiraWidgetType.SprintView, view)
					},
					UiWidgetAppearance.Section(data,
						UiWidgetAppearanceFields.Border
						| UiWidgetAppearanceFields.BackgroundColor
						| UiWidgetAppearanceFields.TransparentBackground)
				]
			}
		};
	}

	private static JiraSnapshot? Selected(IReadOnlyList<JiraSnapshot> instances, string id)
	{
		return id.Length > 0
			? instances.FirstOrDefault(candidate => string.Equals(candidate.EntryId, id, StringComparison.Ordinal))
			: instances.Count > 0
				? instances[0]
				: null;
	}

	private static UiVisibleWhen When(string value, UiState<string> view)
	{
		return new UiVisibleWhen
		{
			ParameterName = JiraWidgetType.ViewKey,
			Values = [value],
			SiblingValue = () => view.Value
		};
	}
}
