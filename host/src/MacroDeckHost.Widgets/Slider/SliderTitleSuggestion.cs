using MacroDeck.Localization;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.Variables;

namespace MacroDeckHost.Widgets.Slider;

internal sealed class SliderTitleSuggestion
{
	private readonly VariableRegistry _variables;
	private readonly Guid? _widgetId;
	private readonly Func<LocalizedText, string?> _resolve;
	private string? _suggested;

	public SliderTitleSuggestion(VariableRegistry variables, Guid? widgetId, Func<LocalizedText, string?>? resolve)
	{
		_variables = variables;
		_widgetId = widgetId;
		_resolve = resolve ?? (_ => null);
	}

	public void Picked(string? variableName, UiState<string> label)
	{
		if (string.IsNullOrEmpty(variableName))
		{
			return;
		}

		var current = label.Peek();

		if (current.Length > 0 && !string.Equals(current, _suggested, StringComparison.Ordinal))
		{
			return;
		}

		_suggested = TitleOf(variableName);
		label.Value = _suggested;
	}

	public void Typed(string value, UiState<string> label)
	{
		_suggested = null;
		label.Value = value;
	}

	private string TitleOf(string variableName)
	{
		var displayName = SliderDefaultVariable.Find(_variables, _widgetId, variableName)?.Presentation is
			{ } presentation
			? _resolve(presentation.DisplayName)
			: null;

		return string.IsNullOrWhiteSpace(displayName) ? variableName : displayName;
	}
}
