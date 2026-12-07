using Microsoft.Extensions.Logging;

namespace MacroDeckHost.Application.Devices;

internal static partial class DeviceLog
{
	[LoggerMessage(EventId = 5710,
		Level = LogLevel.Warning,
		Message = "Ignoring the icon of provider device {DeviceId}: it must be a PNG, WebP or JPEG of at most "
			+ "{MaxBytes} bytes.")]
	public static partial void InvalidIconIgnored(ILogger logger, string deviceId, int maxBytes);
}
