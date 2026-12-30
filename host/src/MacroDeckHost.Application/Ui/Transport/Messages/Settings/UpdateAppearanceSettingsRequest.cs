namespace MacroDeckHost.Application.Ui.Transport.Messages.Settings;

public class UpdateAppearanceSettingsRequest
{
	public string? ThemeMode { get; set; }

	public string? AccentColor { get; set; }

	public string? AccentColorSource { get; set; }

	public string? FontFamily { get; set; }

	public string? ThemeId { get; set; }
}
