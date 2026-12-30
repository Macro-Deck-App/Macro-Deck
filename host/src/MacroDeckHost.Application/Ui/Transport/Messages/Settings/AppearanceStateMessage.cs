using System.Text.Json.Serialization;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Ui.Transport.Messages.Settings;

public abstract class AppearanceStateMessage
{
	public string ThemeMode { get; set; } = string.Empty;

	public string AccentColor { get; set; } = string.Empty;

	public string? AccentColorSource { get; set; }

	public string FontFamily { get; set; } = string.Empty;

	public string FontFamilyOverride { get; set; } = string.Empty;

	public string ThemeId { get; set; } = string.Empty;

	[JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
	public ResolvedTheme? Theme { get; set; }

	public static TMessage From<TMessage>(AppearanceSettings settings)
		where TMessage : AppearanceStateMessage, new()
	{
		return new TMessage
		{
			ThemeMode = settings.ThemeMode,
			AccentColor = settings.AccentColor,
			AccentColorSource = settings.AccentColorSource,
			FontFamily = settings.FontFamily,
			FontFamilyOverride = settings.FontFamilyOverride,
			ThemeId = settings.Theme?.Id ?? BuiltInThemes.MacroDeck3,
			Theme = settings.Theme
		};
	}
}
