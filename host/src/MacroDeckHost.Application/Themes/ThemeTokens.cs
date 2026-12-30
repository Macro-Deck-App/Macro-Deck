namespace MacroDeckHost.Application.Themes;

public readonly record struct ThemeMetricRange(double Minimum, double Maximum, bool WholeNumber = false)
{
	public bool Contains(double value)
	{
		return value >= Minimum && value <= Maximum && (!WholeNumber || Math.Floor(value) == value);
	}
}

public static class ThemeTokens
{
	public const string AccentDefault = "default";
	public const string AccentHover = "hover";
	public const string AccentMuted = "muted";
	public const string AccentOn = "on";

	private static readonly ThemeMetricRange _radius = new(0, 64);
	private static readonly ThemeMetricRange _space = new(0, 64);
	private static readonly ThemeMetricRange _text = new(8, 48);
	private static readonly ThemeMetricRange _weight = new(100, 900, true);
	private static readonly ThemeMetricRange _lineHeight = new(1, 3);

	public static IReadOnlySet<string> Colors { get; } = new HashSet<string>(StringComparer.Ordinal)
	{
		"background.primary",
		"background.secondary",
		"background.tertiary",
		"background.elevated",
		"background.hover",
		"background.navigation",
		"background.control",
		"background.header",
		"background.footer",
		"background.panel",
		"background.tile",
		"border.default",
		"border.light",
		"border.overlay",
		"border.panel",
		"text.primary",
		"text.secondary",
		"text.muted",
		"text.navigation",
		"text.footer",
		"danger.default",
		"danger.hover",
		"danger.muted",
		"success.default",
		"success.muted",
		"warning.default",
		"warning.muted",
		"warning.on",
		"type.string.background",
		"type.string.foreground",
		"type.numeric.background",
		"type.numeric.foreground",
		"type.boolean.background",
		"type.boolean.foreground",
		"type.resource.background",
		"type.resource.foreground",
		"type.system.background",
		"type.system.foreground",
		"type.integration.background",
		"type.integration.foreground",
		"type.widget.background",
		"type.widget.foreground",
		"chip.variable.background",
		"chip.variable.border",
		"chip.variable.foreground",
		"chip.event.background",
		"chip.event.border",
		"chip.event.foreground",
		"scrim"
	};

	public static IReadOnlyDictionary<string, string> Derived { get; } =
		new Dictionary<string, string>(StringComparer.Ordinal)
		{
			["background.navigation"] = "background.secondary",
			["background.header"] = "background.secondary",
			["background.footer"] = "background.secondary",
			["background.panel"] = "background.secondary",
			["background.tile"] = "background.secondary",
			["background.control"] = "background.primary",
			["border.panel"] = "border.default",
			["text.navigation"] = "text.secondary",
			["text.footer"] = "text.muted"
		};

	public static IReadOnlySet<string> Elevations { get; } = new HashSet<string>(StringComparer.Ordinal)
	{
		"small",
		"medium",
		"large",
		"overlay",
		"popover",
		"dialog"
	};

	public static IReadOnlySet<string> Accent { get; } = new HashSet<string>(StringComparer.Ordinal)
	{
		AccentDefault,
		AccentHover,
		AccentMuted,
		AccentOn
	};

	public static IReadOnlyDictionary<string, ThemeMetricRange> Metrics { get; } =
		new Dictionary<string, ThemeMetricRange>(StringComparer.Ordinal)
		{
			["radius.small"] = _radius,
			["radius.medium"] = _radius,
			["radius.large"] = _radius,
			["radius.extraLarge"] = _radius,
			["space.1"] = _space,
			["space.2"] = _space,
			["space.3"] = _space,
			["space.4"] = _space,
			["space.5"] = _space,
			["space.6"] = _space,
			["space.8"] = _space,
			["text.extraSmall"] = _text,
			["text.small"] = _text,
			["text.base"] = _text,
			["text.medium"] = _text,
			["text.large"] = _text,
			["text.extraLarge"] = _text,
			["weight.medium"] = _weight,
			["weight.semibold"] = _weight,
			["weight.bold"] = _weight,
			["lineHeight.tight"] = _lineHeight,
			["lineHeight.normal"] = _lineHeight,
			["control.height"] = new(20, 80),
			["control.compactHeight"] = new(16, 60),
			["navigation.itemHeight"] = new(24, 96),
			["navigation.iconSize"] = new(12, 48),
			["navigation.collapsedWidth"] = new(40, 120),
			["footer.height"] = new(16, 64)
		};
}
