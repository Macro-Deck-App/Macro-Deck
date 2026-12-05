using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.GitHub.State;
using Strings = MacroDeckHost.Localization.AppStrings.Widgets.GitHub.Common;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal static class GitHubWidgetConfig
{
	public static UiChoiceInput Account(JsonElement data, IReadOnlyList<GitHubAccountSnapshot> accounts)
	{
		ArgumentNullException.ThrowIfNull(accounts);

		var account = new UiState<string>(GitHubWidgetData.String(data, GitHubWidgetKeys.AccountKey) ?? string.Empty);

		return new UiChoiceInput
		{
			Key = GitHubWidgetKeys.AccountKey,
			Label = Strings.Account(),
			Description = Strings.AccountDescription(),
			Placeholder = Strings.FirstAccount(),
			Binding = Bind.To(account),
			SupportsReset = true,
			DefaultValue = string.Empty,
			Options = UiValue.Of<IReadOnlyList<UiOption>>([
				.. accounts.Select(candidate => UiOption.Of(candidate.EntryId, candidate.Title))
			])
		};
	}

	public static UiStringInput Title(JsonElement data)
	{
		var title = new UiState<string>(GitHubWidgetData.String(data, GitHubWidgetKeys.TitleKey) ?? string.Empty);

		return new UiStringInput
		{
			Key = GitHubWidgetKeys.TitleKey,
			Label = Strings.Title(),
			Placeholder = Strings.TitlePlaceholder(),
			Binding = Bind.To(title)
		};
	}

	public static UiColorInput Accent(JsonElement data, string fallback)
	{
		var accent
			= new UiState<string>(GitHubWidgetData.String(data, GitHubWidgetKeys.AccentColorKey) ?? string.Empty);

		return new UiColorInput
		{
			Key = GitHubWidgetKeys.AccentColorKey,
			Label = Strings.AccentColor(),
			Binding = Bind.To(accent),
			SupportsReset = true,
			DefaultValue = fallback
		};
	}

	public static UiElement Appearance(JsonElement data)
	{
		return UiWidgetAppearance.Section(data,
			UiWidgetAppearanceFields.Border
			| UiWidgetAppearanceFields.BackgroundColor
			| UiWidgetAppearanceFields.TransparentBackground);
	}

	public static UiVisibleWhen When(string parameter, UiState<string> sibling, params string[] values)
	{
		return new UiVisibleWhen { ParameterName = parameter, Values = values, SiblingValue = () => sibling.Value };
	}
}
