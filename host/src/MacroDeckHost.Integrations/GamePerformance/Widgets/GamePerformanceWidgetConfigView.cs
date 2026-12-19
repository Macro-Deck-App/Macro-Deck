using System.Globalization;
using System.Text.Json;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance.Widget;

namespace MacroDeckHost.Integrations.GamePerformance.Widgets;

internal static class GamePerformanceWidgetConfigView
{
	public static UiElement Build(JsonElement data)
	{
		var options = GamePerformanceWidgetSettings.Parse(data);
		var metrics = new UiState<IReadOnlyList<string>>(options.Metrics);
		var history = new UiState<string>(options.HistorySeconds.ToString(CultureInfo.InvariantCulture));
		var showGame = new UiState<bool>(options.ShowGame);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading { Key = "heading", Text = Strings.Name() },
					new UiMultiSelectInput
					{
						Key = GamePerformanceWidgetType.MetricsKey,
						Label = Strings.Config.Metrics(),
						Description = Strings.Config.MetricsDescription(),
						Binding = Bind.To(metrics),
						Reorderable = true,
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							.. GamePerformanceMetric.All.Select(metric
								=> UiOption.Of(metric, GamePerformanceViewStateResolver.Label(metric)))
						])
					},
					new UiChoiceInput
					{
						Key = GamePerformanceWidgetType.HistorySecondsKey,
						Label = Strings.Config.History(),
						Description = Strings.Config.HistoryDescription(),
						Binding = Bind.To(history),
						Options = UiValue.Of<IReadOnlyList<UiOption>>([
							.. GamePerformanceWidgetType.HistorySecondsOptions.Select(seconds
								=> UiOption.Of(seconds.ToString(CultureInfo.InvariantCulture),
									Strings.Config.HistorySeconds(seconds)))
						])
					},
					new UiBooleanInput
					{
						Key = GamePerformanceWidgetType.ShowGameKey,
						Label = Strings.Config.ShowGame(),
						Binding = Bind.To(showGame)
					},
					UiWidgetAppearance.Section(data,
						UiWidgetAppearanceFields.Border
						| UiWidgetAppearanceFields.BackgroundColor
						| UiWidgetAppearanceFields.TransparentBackground)
				]
			}
		};
	}
}
