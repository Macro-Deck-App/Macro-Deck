using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeck.Ui.Config;
using MacroDeckHost.Application.Actions;
using MacroDeckHost.Domain.Common;
using MacroDeckHost.Domain.Widgets;
using MacroDeckHost.Widgets.Configuration;

namespace MacroDeckHost.Widgets.Slider;

public sealed record SliderWidgetData
{
	public const double DefaultTextSizePercent = 12;

	public const double MinTextSizePercent = 1;

	public const double MaxTextSizePercent = 100;

	public string? Label { get; init; }

	public bool IsVertical { get; init; }

	public bool IsRelative { get; init; }

	public SliderFillOrigin FillOrigin { get; init; }

	public double? FillOriginValue { get; init; }

	public string? Color { get; init; }

	public string? LabelColor { get; init; }

	public string? BackgroundColor { get; init; }

	public string? IconColor { get; init; }

	/// <summary>The optional icon shown inside the slider body. Reads the typed <c>icon</c> shape first
	/// and a legacy bare <c>iconId</c> second, tolerant forever.</summary>
	public WidgetIconReference? Icon { get; init; }

	public bool ShowLabel { get; init; } = true;

	public bool ShowValue { get; init; }

	public double TextSizePercent { get; init; } = DefaultTextSizePercent;

	public string? FontFace { get; init; }

	/// <summary>Name of the variable the slider displays and writes, or <c>null</c> when it is unbound. A
	/// pure function of the stored key - never of whether that variable happens to exist right now -
	/// because the tree's declared event set must not change under a live session.</summary>
	public string? ValueVariable { get; init; }

	/// <summary>Lower bound of the range, used only when the bound variable declares no minimum of its
	/// own. The fallback is per field: a variable declaring a maximum but no minimum takes its maximum
	/// from the variable and its minimum from here, because a numeric user variable has no provider to
	/// declare any bound and an all-or-nothing rule would leave its slider undraggable.</summary>
	public double Min { get; init; }

	/// <summary>Upper bound of the range, used only when the bound variable declares no maximum of its
	/// own. See <see cref="Min" /> for why the fallback is per field.</summary>
	public double Max { get; init; } = 100;

	/// <summary>Grid granularity, used when the bound variable declares no step of its own or when
	/// <see cref="CustomStep" /> is set. See <see cref="Min" /> for why the fallback is per field.</summary>
	public double Step { get; init; } = 1;

	// Opt-in: every stored slider already carries a step that never overrode a declared one.
	public bool CustomStep { get; init; }

	public bool HasDoublePressFlow { get; init; }

	public bool ThresholdsEnabled { get; init; }

	public UiThresholds? Thresholds { get; init; }

	public SliderStateColors? StateColors { get; init; }

	public static SliderWidgetData Parse(JsonElement data)
	{
		if (data.ValueKind != JsonValueKind.Object)
		{
			return new SliderWidgetData();
		}

		return new SliderWidgetData
		{
			Label = Trimmed(ReadString(data, "label")),
			IsVertical = string.Equals(ReadString(data, "orientation"), "vertical", StringComparison.Ordinal),
			IsRelative = string.Equals(ReadString(data, "interaction"), "relative", StringComparison.Ordinal),
			FillOrigin = ReadString(data, "fillOrigin") switch
			{
				"center" => SliderFillOrigin.Center,
				"value" => SliderFillOrigin.Value,
				_ => SliderFillOrigin.Start
			},
			FillOriginValue = ReadDouble(data, "fillOriginValue"),
			Color = WidgetColor.Normalize(ReadString(data, "color")),
			LabelColor = WidgetColor.Normalize(ReadString(data, "labelColor")),
			BackgroundColor = WidgetColor.NormalizeBackground(ReadString(data, "backgroundColor")),
			Icon = ReadIcon(data),
			IconColor = WidgetColor.Normalize(ReadString(data, "iconColor")),
			ShowLabel = ReadBool(data, "showLabel") ?? true,
			ShowValue = ReadBool(data, "showValue") ?? false,
			TextSizePercent = Math.Clamp(ReadDouble(data, "textSize") ?? DefaultTextSizePercent,
				MinTextSizePercent,
				MaxTextSizePercent),
			FontFace = Trimmed(ReadString(data, "fontFaceId")),
			ValueVariable = Trimmed(ReadString(data, "valueVariable")),
			Min = ReadDouble(data, "min") ?? 0,
			Max = ReadDouble(data, "max") ?? 100,
			Step = ReadDouble(data, "step") ?? 1,
			CustomStep = ReadBool(data, "customStep") ?? false,
			HasDoublePressFlow
				= WidgetFlowsJson.HasRunnableFlow(WidgetConfigJson.ReadFlows(data), WidgetTriggerTypes.DoublePress),
			ThresholdsEnabled = WidgetThresholds.ReadEnabled(data),
			Thresholds = WidgetThresholds.ReadStored(data),
			StateColors = SliderStateColors.Read(data)
		};
	}

	private static WidgetIconReference? ReadIcon(JsonElement data)
	{
		var icon = data.TryGetProperty("icon", out var iconElement) && iconElement.ValueKind == JsonValueKind.Object
			? JsonNode.Parse(iconElement.GetRawText())
			: null;

		return WidgetIconReference.Read(icon, Trimmed(ReadString(data, "iconId")));
	}

	private static string? Trimmed(string? value)
	{
		return string.IsNullOrWhiteSpace(value) ? null : value.Trim();
	}

	private static string? ReadString(JsonElement data, string name)
	{
		return data.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
	}

	private static bool? ReadBool(JsonElement data, string name)
	{
		return data.TryGetProperty(name, out var value) && value.ValueKind is JsonValueKind.True or JsonValueKind.False
			? value.GetBoolean()
			: null;
	}

	private static double? ReadDouble(JsonElement data, string name)
	{
		return data.TryGetProperty(name, out var value)
			&& value.ValueKind == JsonValueKind.Number
			&& value.TryGetDouble(out var number)
			&& double.IsFinite(number)
				? number
				: null;
	}
}
