using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Localization;
using MacroDeckHost.Widgets.Configuration;

namespace MacroDeckHost.Widgets.Slider;

internal static class SliderWidgetSetupView
{
	public static UiElement Build(JsonElement data, SliderTitleSuggestion titles)
	{
		ArgumentNullException.ThrowIfNull(titles);

		var valueVariable = new UiState<string>(WidgetConfigJson.ReadString(data, "valueVariable") ?? string.Empty);
		var label = new UiState<string>(WidgetConfigJson.ReadString(data, "label") ?? string.Empty);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiProse { Key = "intro", Text = AppStrings.Widgets.Slider.SetupIntro() },
					new UiVariablePickerInput
					{
						Key = "valueVariable",
						Label = AppStrings.Widgets.Slider.ValueVariable(),
						Placeholder = AppStrings.Widgets.Slider.SelectVariablePlaceholder(),
						Binding = Bind.Custom(() => valueVariable.Value,
							value =>
							{
								valueVariable.Value = value;
								titles.Picked(value, label);
							}),
						VariableTypes = UiValue.Of<IReadOnlyList<string>>(["numeric"]),
						WritableOnly = true
					},
					new UiStringInput
					{
						Key = "label",
						Label = AppStrings.Widgets.Editor.Label(),
						Binding = Bind.Custom(() => label.Value, value => titles.Typed(value, label))
					}
				]
			}
		};
	}
}
