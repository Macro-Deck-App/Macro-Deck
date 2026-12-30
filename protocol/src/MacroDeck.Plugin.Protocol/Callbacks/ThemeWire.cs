using System.Text.Json;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeck.Sdk.Themes;

namespace MacroDeck.Plugin.Protocol.Callbacks;

/// <summary>
/// Converts the SDK's <see cref="ThemeInfo" /> to and from its <c>theme</c> wire shape, so the host and the plugin
/// SDK cannot drift apart.
/// </summary>
public static class ThemeWire
{
	public static ThemeStateDto ToDto(ThemeInfo theme, long revision)
	{
		ArgumentNullException.ThrowIfNull(theme);

		return new ThemeStateDto
		{
			Revision = revision,
			Id = theme.Id,
			Name = theme.Name,
			Mode = theme.Mode switch
			{
				ThemeMode.Dark => ThemeStateModes.Dark,
				ThemeMode.Light => ThemeStateModes.Light,
				_ => ThemeStateModes.System
			},
			AccentColor = theme.AccentColor,
			FontFamily = theme.FontFamily,
			Dark = theme.Dark?.Colors,
			Light = theme.Light?.Colors,
			Metrics = theme.Metrics,
			Layout = theme.Layout
		};
	}

	/// <summary>The theme a push carries, or <c>null</c> when it names none.</summary>
	public static ThemeInfo? ToTheme(ThemeStateDto? dto)
	{
		if (dto is null || string.IsNullOrEmpty(dto.Id))
		{
			return null;
		}

		return new ThemeInfo
		{
			Id = dto.Id,
			Name = dto.Name ?? string.Empty,
			Mode = dto.Mode switch
			{
				ThemeStateModes.Dark => ThemeMode.Dark,
				ThemeStateModes.Light => ThemeMode.Light,
				_ => ThemeMode.System
			},
			AccentColor = dto.AccentColor ?? string.Empty,
			FontFamily = dto.FontFamily ?? string.Empty,
			Dark = ToPalette(dto.Dark),
			Light = ToPalette(dto.Light),
			Metrics = dto.Metrics ?? new Dictionary<string, double>(),
			Layout = dto.Layout ?? new Dictionary<string, string>()
		};
	}

	/// <summary>Whether two themes carry the same values, compared as they cross the wire.</summary>
	public static bool Same(ThemeInfo? first, ThemeInfo? second)
	{
		if (first is null || second is null)
		{
			return ReferenceEquals(first, second);
		}

		return string.Equals(Serialize(first), Serialize(second), StringComparison.Ordinal);
	}

	private static string Serialize(ThemeInfo theme)
	{
		return JsonSerializer.Serialize(ToDto(theme, 0), PluginProtocolJson.Options);
	}

	private static ThemePalette? ToPalette(IReadOnlyDictionary<string, string>? colors)
	{
		return colors is null ? null : new ThemePalette { Colors = colors };
	}
}
