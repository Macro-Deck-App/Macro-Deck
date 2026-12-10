using System.Globalization;
using MacroDeckHost.Application.Actions.Options;
using MacroDeckHost.Application.Rendering;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Widgets;

namespace MacroDeckHost.Infrastructure.OptionsSources;

public sealed class FontsOptionsSource : IHostOptionsSource
{
	// The whole answer travels in one UI socket message with a fixed size limit. Mirrored by
	// HOST_FONTS_PAGE_SIZE in the desktop ui-input component.
	private const int MaxOptions = 2000;

	private readonly IFontCatalog _fonts;

	public FontsOptionsSource(IFontCatalog fonts)
	{
		_fonts = fonts;
	}

	public string Id => WidgetOptionsSources.Fonts;

	public Task<DynamicOptionsResult> GetOptionsAsync(string? filter, CancellationToken cancellationToken)
	{
		var query = filter?.Trim() ?? string.Empty;
		var options = _fonts.GetFaces()
			.Where(face => face.RemoteRenderable)
			.Where(face => query.Length == 0
				|| face.Family.Contains(query, StringComparison.OrdinalIgnoreCase)
				|| string.Equals(face.FaceId, query, StringComparison.Ordinal))
			.OrderBy(face => face.Family, StringComparer.OrdinalIgnoreCase)
			.ThenBy(face => face.Weight)
			.ThenBy(face => face.Slant, StringComparer.Ordinal)
			.Take(MaxOptions)
			.Select(face => new ActionParameterOption
			{
				Value = face.FaceId,
				Label = $"{face.Family} {face.StyleName}",
				Metadata = new Dictionary<string, string>
				{
					["family"] = face.Family,
					["weight"] = face.Weight.ToString(CultureInfo.InvariantCulture),
					["slant"] = face.Slant
				}
			})
			.ToList();

		return Task.FromResult(new DynamicOptionsResult
		{
			Options = options,
			AllowsCustomValue = false,
			CacheSeconds = 0
		});
	}
}
