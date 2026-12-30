namespace MacroDeck.Plugin.Protocol.Callbacks;

/// <summary>
/// The <c>host.state</c> data for <see cref="HostApis.Theme" />, the same for every plugin: the theme in use with the
/// user's own accent colour and font applied. Sent on registration and whenever any of it changes. A push whose
/// revision is at or below the last one applied in the same session is stale and ignored. An SDK that predates it
/// ignores the push.
/// </summary>
public sealed record ThemeStateDto
{
	public long Revision { get; init; }

	public string Id { get; init; } = string.Empty;

	public string Name { get; init; } = string.Empty;

	/// <summary>One of <see cref="ThemeStateModes" />; an unknown value reads as <c>system</c>.</summary>
	public string Mode { get; init; } = ThemeStateModes.System;

	/// <summary><c>#rrggbb</c>.</summary>
	public string AccentColor { get; init; } = string.Empty;

	/// <summary>Empty for the default font of Macro Deck.</summary>
	public string FontFamily { get; init; } = string.Empty;

	/// <summary>Colours by name, <c>#rrggbb</c> or <c>#rrggbbaa</c>; absent when the theme has no dark mode.</summary>
	public IReadOnlyDictionary<string, string>? Dark { get; init; }

	/// <summary>Colours by name, <c>#rrggbb</c> or <c>#rrggbbaa</c>; absent when the theme has no light mode.</summary>
	public IReadOnlyDictionary<string, string>? Light { get; init; }

	public IReadOnlyDictionary<string, double> Metrics { get; init; } = new Dictionary<string, double>();

	public IReadOnlyDictionary<string, string> Layout { get; init; } = new Dictionary<string, string>();
}

/// <summary>The values of <see cref="ThemeStateDto.Mode" />.</summary>
public static class ThemeStateModes
{
	public const string System = "system";

	public const string Dark = "dark";

	public const string Light = "light";
}
