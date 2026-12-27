using System.Globalization;
using MacroDeckHost.Domain.Enums;

namespace MacroDeckHost.Application.Ui.Resources;

public static class AnimatedWebpSupport
{
	private const string AndroidPrefix = "Android ";
	private const int FirstAndroidRelease = 9;

	// Only the Companion app is judged by its platform: a web reader without WebP asks for format=legacy.
	public static bool IsPlayedBy(DeviceClientType clientType, string? platform)
	{
		if (clientType != DeviceClientType.Native)
		{
			return true;
		}

		if (platform is null)
		{
			return false;
		}

		if (platform.StartsWith(AndroidPrefix, StringComparison.OrdinalIgnoreCase))
		{
			var release = platform[AndroidPrefix.Length..].Split('.')[0];
			return int.TryParse(release, NumberStyles.None, CultureInfo.InvariantCulture, out var major)
				&& major >= FirstAndroidRelease;
		}

		return platform.StartsWith("iOS", StringComparison.OrdinalIgnoreCase)
			|| platform.StartsWith("iPadOS", StringComparison.OrdinalIgnoreCase);
	}
}
