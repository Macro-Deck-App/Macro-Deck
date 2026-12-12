using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Localization;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Config.Options;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Rendering;
using MacroDeckHost.Application.Variables;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Localization;
using MacroDeckHost.Widgets.Configuration;

namespace MacroDeckHost.Widgets.Slider;

/// <summary>
/// Builds a Slider widget's <c>widget-config</c> tree from its stored data - see ADR 0050.
/// </summary>
internal static class SliderWidgetConfigView
{
	public static UiElement Build(
		JsonElement data,
		VariableRegistry variables,
		IIconPackCache icons,
		IFontCatalog fonts,
		Guid? widgetId = null,
		Func<LocalizedText, string?>? resolve = null)
	{
		ArgumentNullException.ThrowIfNull(variables);
		ArgumentNullException.ThrowIfNull(fonts);

		var titles = new SliderTitleSuggestion(variables, widgetId, resolve);

		var label = new UiState<string>(WidgetConfigJson.ReadString(data, "label") ?? string.Empty);
		var showLabel = new UiState<bool>(WidgetConfigJson.ReadBool(data, "showLabel") ?? true);
		var showValue = new UiState<bool>(WidgetConfigJson.ReadBool(data, "showValue") ?? false);
		var textSize = new UiState<double>(WidgetConfigJson.ReadDouble(data, "textSize")
			?? SliderWidgetData.DefaultTextSizePercent);
		var fontFaceId = new UiState<string>(WidgetConfigJson.ReadString(data, "fontFaceId") ?? string.Empty);
		var icon = new UiState<WidgetIconReference?>(ReadIcon(data));
		var iconColor = new UiState<string>(WidgetConfigJson.ReadString(data, "iconColor") ?? string.Empty);
		var orientation = new UiState<string>(WidgetConfigJson.ReadString(data, "orientation") ?? "horizontal");
		var interaction = new UiState<string>(WidgetConfigJson.ReadString(data, "interaction") ?? "absolute");
		var color = new UiState<string>(WidgetConfigJson.ReadString(data, "color") ?? string.Empty);
		var labelColor = new UiState<string>(WidgetConfigJson.ReadString(data, "labelColor") ?? string.Empty);
		var backgroundColor =
			new UiState<string>(WidgetConfigJson.ReadString(data, "backgroundColor") ?? string.Empty);

		var border = WidgetConfigJson.ReadObject(data, "border");
		var borderStyle = new UiState<string>(WidgetConfigJson.ReadString(border, "style") ?? "off");
		var borderColor = new UiState<string>(WidgetConfigJson.ReadString(border, "color") ?? string.Empty);

		var valueVariable = new UiState<string>(WidgetConfigJson.ReadString(data, "valueVariable") ?? string.Empty);
		var customStep = new UiState<bool>(WidgetConfigJson.ReadBool(data, "customStep") ?? false);
		var min = new UiState<double>(WidgetConfigJson.ReadDouble(data, "min") ?? 0);
		var max = new UiState<double>(WidgetConfigJson.ReadDouble(data, "max") ?? 100);
		var step = new UiState<double>(WidgetConfigJson.ReadDouble(data, "step") ?? 1);
		var flows = new UiState<JsonElement>(WidgetConfigJson.ReadFlows(data));
		var thresholdsEnabled = new UiState<bool>(WidgetThresholds.ReadEnabled(data));
		var thresholds = new UiState<UiThresholds>(WidgetThresholds.ReadStored(data)!);

		(double Min, double Max) Range()
		{
			return SliderRange.Resolve(Picked(variables, widgetId, valueVariable.Value), min.Value, max.Value);
		}

		var fillOrigin = new UiState<string>(WidgetConfigJson.ReadString(data, "fillOrigin") ?? "start");
		var fillOriginValue = new UiState<double>(WidgetConfigJson.ReadDouble(data, "fillOriginValue")
			?? (Range().Min + Range().Max) / 2);

		return new UiWidgetConfiguration
		{
			Key = "root",
			Properties = new UiWidgetProperties
			{
				Key = "properties",
				Children =
				[
					new UiHeading
					{
						Key = "binding-heading", Text = AppStrings.Widgets.Editor.Binding()
					},
					new UiVariablePickerInput
					{
						Key = "valueVariable",
						Label = AppStrings.Widgets.Slider.ValueVariable(),
						Placeholder = AppStrings.Widgets.Slider.SelectVariablePlaceholder(),
						Description = AppStrings.Widgets.Slider.DefaultVariableDescription(),
						Binding = Bind.Custom(() => valueVariable.Value,
							value =>
							{
								valueVariable.Value = value;
								titles.Picked(value, label);
							}),
						VariableTypes = UiValue.Of<IReadOnlyList<string>>(["numeric"]),
						WritableOnly = true
					},
					new UiWhen
					{
						Key = "customStepDeclared",
						Condition = () => Picked(variables, widgetId, valueVariable.Value)?.Step is not null,
						Content = () => new UiBooleanInput
						{
							Key = "customStep",
							Label = AppStrings.Widgets.Slider.CustomStep(),
							Description = AppStrings.Widgets.Slider.CustomStepDescription(),
							// Switching on starts from the variable's own grid, so a fine-grained variable cannot collapse.
							Binding = Bind.Custom(() => customStep.Value,
								value =>
								{
									if (value
										&& !customStep.Peek()
										&& Picked(variables, widgetId, valueVariable.Peek())?.Step is { } declared
										&& double.IsFinite(declared))
									{
										step.Value = declared;
									}

									customStep.Value = value;
								})
						}
					},
					// One row, the way the original binding form laid the three bounds out: each is a
					// short number and a column apiece would push the region three rows taller.
					new UiConfigStack
					{
						Key = "range",
						Direction = "horizontal",
						Children =
						[
							WhenNotDeclared("min",
								variables,
								widgetId,
								valueVariable,
								entity => entity.Min,
								() => new UiNumberInput
								{
									Key = "min",
									Label = AppStrings.Widgets.Slider.Minimum(),
									Binding = Bind.To(min)
								}),
							WhenNotDeclared("max",
								variables,
								widgetId,
								valueVariable,
								entity => entity.Max,
								() => new UiNumberInput
								{
									Key = "max",
									Label = AppStrings.Widgets.Slider.Maximum(),
									Binding = Bind.To(max)
								}),
							WhenNotDeclared("step",
								variables,
								widgetId,
								valueVariable,
								entity => entity.Step,
								() => new UiNumberInput
								{
									Key = "step",
									Label = AppStrings.Widgets.Slider.Step(),
									Binding = Bind.To(step)
								},
								() => customStep.Value)
						]
					},
					new UiHeading
					{
						Key = "appearance-heading", Text = AppStrings.Widgets.Editor.Appearance()
					},
					new UiTabs
					{
						Key = "appearance",
						Children =
						[
							new UiTab
							{
								Key = "display-tab",
								Label = AppStrings.Widgets.Editor.Display(),
								Children =
								[
									new UiChoiceInput
									{
										Key = "orientation",
										Label = AppStrings.Widgets.Slider.Orientation(),
										Binding = Bind.To(orientation),
										Options = UiValue.Of<IReadOnlyList<UiOption>>([
											UiOption.Of("horizontal", AppStrings.Widgets.Slider.Horizontal()),
											UiOption.Of("vertical", AppStrings.Widgets.Slider.Vertical())
										])
									},
									new UiChoiceInput
									{
										Key = "interaction",
										Label = AppStrings.Widgets.Slider.InteractionMode(),
										Description = AppStrings.Widgets.Slider.InteractionModeDescription(),
										Binding = Bind.To(interaction),
										Options = UiValue.Of<IReadOnlyList<UiOption>>([
											UiOption.Of("absolute", AppStrings.Widgets.Slider.InteractionAbsolute()),
											UiOption.Of("relative", AppStrings.Widgets.Slider.InteractionRelative())
										])
									},
									new UiChoiceInput
									{
										Key = "fillOrigin",
										Label = AppStrings.Widgets.Slider.FillOrigin(),
										Description = AppStrings.Widgets.Slider.FillOriginDescription(),
										Binding = Bind.To(fillOrigin),
										Options = UiValue.Of<IReadOnlyList<UiOption>>([
											UiOption.Of("start", AppStrings.Widgets.Slider.FillOriginStart()),
											UiOption.Of("center", AppStrings.Widgets.Slider.FillOriginCenter()),
											UiOption.Of("value", AppStrings.Widgets.Slider.FillOriginValue())
										])
									},
									new UiNumberInput
									{
										Key = "fillOriginValue",
										Label = AppStrings.Widgets.Slider.FillOriginValueLabel(),
										Binding = Bind.To(fillOriginValue),
										Min = UiValue.From(() => Range().Min),
										Max = UiValue.From(() => Range().Max),
										VisibleWhen = new UiVisibleWhen
											{ ParameterName = "fillOrigin", Values = ["value"] }
									},
									// Colours reset to unset, not a literal hex: a blank value follows the theme,
									// so clearing never pins today's accent into the widget.
									new UiColorInput
									{
										Key = "color",
										AllowVariables = true,
										Label = AppStrings.Widgets.Slider.SliderColor(),
										Binding = Bind.To(color),
										SupportsReset = true,
										DefaultValue = string.Empty
									},
									new UiBooleanInput
									{
										Key = WidgetThresholds.EnabledKey,
										Label = AppStrings.Widgets.Editor.ColorThresholds(),
										Description = AppStrings.Widgets.Slider.ColorThresholdsDescription(),
										Binding = Bind.To(thresholdsEnabled)
									},
									new UiThresholdsInput
									{
										Key = WidgetThresholds.ValueKey,
										AllowVariables = true,
										Label = AppStrings.Widgets.Editor.ColorThresholds(),
										HideLabel = true,
										Binding = Bind.To(thresholds),
										Min = UiValue.From(() => Range().Min),
										Max = UiValue.From(() => Range().Max),
										Unit = UiText.Optional(()
											=> Unit(Picked(variables, widgetId, valueVariable.Value))),
										DefaultValue = UiValue.From(()
											=> WidgetThresholds.Defaults(Range().Min, Range().Max)),
										SupportsReset = true,
										VisibleWhen = new UiVisibleWhen
											{ ParameterName = WidgetThresholds.EnabledKey, Values = ["true"] }
									},
									.. SliderStateColorsField.Build(data, () => icon.Value is not null)
								]
							},
							new UiTab
							{
								Key = "label-tab",
								Label = AppStrings.Widgets.Editor.Label(),
								Children =
								[
									new UiConfigSection
									{
										Key = "text",
										Label = AppStrings.Widgets.Editor.LabelSectionText(),
										MemoryKey = "slider.label.text",
										Children =
										[
											new UiStringInput
											{
												Key = "label",
												Label = AppStrings.Widgets.Editor.Label(),
												Binding = Bind.Custom(() => label.Value,
													value => titles.Typed(value, label))
											},
											new UiBooleanInput
											{
												Key = "showLabel", Label = AppStrings.Widgets.Slider.ShowLabel(),
												Binding = Bind.To(showLabel)
											},
											new UiBooleanInput
											{
												Key = "showValue", Label = AppStrings.Widgets.Slider.ShowValue(),
												Binding = Bind.To(showValue)
											}
										]
									},
									new UiConfigSection
									{
										Key = "typography",
										Label = AppStrings.Widgets.Editor.LabelSectionTypography(),
										MemoryKey = "slider.label.typography",
										Modified = UiValue.From(()
											=> fontFaceId.Value.Length > 0
											|| textSize.Value != SliderWidgetData.DefaultTextSizePercent),
										Events =
										[
											UiEventHandler.On(UiConfigEvents.Reset,
												() =>
												{
													fontFaceId.Value = string.Empty;
													textSize.Value = SliderWidgetData.DefaultTextSizePercent;
												})
										],
										Children = new WidgetTypographyFields(fonts).Build(Bind.To(fontFaceId),
											() => fontFaceId.Value,
											value => fontFaceId.Value = value,
											"textSize",
											Bind.To(textSize),
											SliderWidgetData.MinTextSizePercent,
											SliderWidgetData.MaxTextSizePercent)
									},
									new UiConfigSection
									{
										Key = "look",
										Label = AppStrings.Widgets.Editor.Appearance(),
										MemoryKey = "slider.label.appearance",
										Modified = UiValue.From(() => labelColor.Value.Length > 0),
										Events =
										[
											UiEventHandler.On(UiConfigEvents.Reset,
												() => labelColor.Value = string.Empty)
										],
										Children =
										[
											new UiColorInput
											{
												Key = "labelColor", Label = AppStrings.Widgets.Editor.LabelColor(),
												AllowVariables = true,
												Binding = Bind.To(labelColor),
												SupportsReset = true,
												DefaultValue = string.Empty
											}
										]
									}
								]
							},
							new UiTab
							{
								Key = "background-tab",
								Label = AppStrings.Widgets.Editor.BackgroundTab(),
								Children =
								[
									WidgetConfigFragments.Background(backgroundColor),
									WidgetIconField.Build("icon",
										AppStrings.Widgets.Editor.Icon(),
										() => icon.Value,
										value => icon.Value = value,
										icons),
									new UiWhen
									{
										Key = "icon-color-when",
										Condition = () => icon.Value is not null,
										Content = () => new UiColorInput
										{
											Key = "iconColor",
											AllowVariables = true,
											Label = AppStrings.Widgets.Editor.IconColor(),
											Binding = Bind.To(iconColor),
											SupportsReset = true,
											DefaultValue = string.Empty
										}
									}
								]
							},
							new UiTab
							{
								Key = "border-tab",
								Label = AppStrings.Widgets.Editor.Border(),
								Children = [WidgetConfigFragments.Border(borderStyle, borderColor, false)]
							}
						]
					}
				]
			},
			Editor = new UiWidgetEditor
			{
				Key = "editor",
				Children =
				[
					new UiActionsListEditor
					{
						Key = "flows",
						Binding = Bind.To(flows),
						CanRun = true,
						Triggers = UiValue.Of<IReadOnlyList<string>>([WidgetTriggerTypes.DoublePress])
					}
				]
			}
		};
	}

	/// <summary>
	/// The field is in the tree while no variable is picked, since the default <c>slider_value</c> declares no
	/// range, while the picked variable declares no bound of its own for it, and whenever
	/// <paramref name="overridden" /> holds - the schema's own per-field rule, that <c>min</c>/<c>max</c>/<c>step</c>
	/// are used only where the bound variable declares no such bound itself, unless the widget opts out.
	///
	/// <para>
	/// Structural rather than <see cref="UiVisibleWhen" />, because this is not a question about another
	/// field's rendered value: it is a lookup into variable metadata only the host can do.
	/// <see cref="UiVisibleWhen" /> compares a sibling's value against a declared list, so expressing it that
	/// way would mean emitting a predicate that reads as "visible when valueVariable equals whatever it
	/// currently is" - true by construction, and meaningless to any renderer reading the tree. Omitting the
	/// node says what is actually meant.
	/// </para>
	/// </summary>
	private static UiWhen WhenNotDeclared(
		string key,
		VariableRegistry variables,
		Guid? widgetId,
		UiState<string> valueVariable,
		Func<VariableEntity, double?> ownBound,
		Func<UiElement> content,
		Func<bool>? overridden = null)
	{
		return new UiWhen
		{
			Key = $"{key}Bound",
			Condition = () =>
			{
				if (overridden?.Invoke() == true)
				{
					return true;
				}

				if (string.IsNullOrEmpty(valueVariable.Value))
				{
					return true;
				}

				return Picked(variables, widgetId, valueVariable.Value) is { } entity && ownBound(entity) is null;
			},
			Content = content
		};
	}

	private static UiText Unit(VariableEntity? variable)
	{
		return variable?.Unit is { Length: > 0 } unit
			? VariableValueFormatter.Format(0, null, unit, null).Unit
			: UiText.None();
	}

	private static VariableEntity? Picked(VariableRegistry variables, Guid? widgetId, string name)
	{
		return string.IsNullOrEmpty(name) ? null : SliderDefaultVariable.Find(variables, widgetId, name);
	}

	private static WidgetIconReference? ReadIcon(JsonElement data)
	{
		var icon = data.ValueKind == JsonValueKind.Object
			&& data.TryGetProperty("icon", out var iconElement)
			&& iconElement.ValueKind == JsonValueKind.Object
				? JsonNode.Parse(iconElement.GetRawText())
				: null;

		var legacyIconId = WidgetConfigJson.ReadString(data, "iconId");
		return WidgetIconReference.Read(icon, legacyIconId);
	}
}
