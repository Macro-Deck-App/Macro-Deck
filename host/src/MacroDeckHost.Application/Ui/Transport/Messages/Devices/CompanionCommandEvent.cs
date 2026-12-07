namespace MacroDeckHost.Application.Ui.Transport.Messages.Devices;

public class CompanionCommandEvent
{
	public string Command { get; set; } = string.Empty;

	public int? BrightnessPercent { get; set; }

	public string? Orientation { get; set; }

	public string? RequestId { get; set; }

	public string? ScreenshotMode { get; set; }

	public string? Url { get; set; }

	public string? Text { get; set; }

	public string? Flashlight { get; set; }
}
