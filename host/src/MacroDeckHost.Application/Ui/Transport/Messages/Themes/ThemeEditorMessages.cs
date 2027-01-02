using System.Text.Json;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Ui.Transport.Messages.Themes;

public class GetThemeResponse
{
	public bool BuiltIn { get; set; }

	public string? StorePackageId { get; set; }

	public JsonElement Document { get; set; }

	public List<string> IgnoredValues { get; set; } = [];

	public required ResolvedTheme Theme { get; set; }

	public string FontFamily { get; set; } = string.Empty;
}

public class PreviewThemeResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }

	public ResolvedTheme? Theme { get; set; }

	public string FontFamily { get; set; } = string.Empty;

	public List<string> IgnoredValues { get; set; } = [];
}

public class GetThemeTokensResponse
{
	public IReadOnlyCollection<string> Colors { get; } = ThemeTokens.Colors;

	public IReadOnlyCollection<string> Accent { get; } = ThemeTokens.Accent;

	public IReadOnlyCollection<string> Elevations { get; } = ThemeTokens.Elevations;

	public IReadOnlyDictionary<string, ThemeMetricRange> Metrics { get; } = ThemeTokens.Metrics;

	public IReadOnlyDictionary<string, IReadOnlyList<string>> Layout { get; } = ThemeLayoutTraits.All;

	public IReadOnlyDictionary<string, string> DerivedColors { get; } = ThemeTokens.Derived;

	public IReadOnlyCollection<string> Icons { get; } = ThemeIcons.Names;

	public IReadOnlyList<string> ImageSlots { get; } = ThemeImages.Slots;

	public IReadOnlyList<string> ImageFits { get; } = ThemeImages.Fits;
}
