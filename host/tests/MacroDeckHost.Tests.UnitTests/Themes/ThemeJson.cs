using System.Text.Json;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Tests.UnitTests.Themes;

internal static class ThemeJson
{
	private static readonly JsonSerializerOptions _options = new(JsonSerializerDefaults.Web);

	public static string Of(ResolvedTheme theme)
	{
		return JsonSerializer.Serialize(theme, _options);
	}
}
