using System.Text.Json;
using System.Text.Json.Nodes;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Icons.Ownership;
using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Widgets;

namespace MacroDeckHost.Mcp.Tools;

public sealed class McpAssetItems
{
	private readonly IIconPackCache _icons;
	private readonly IIconPackOwnerRegistry _owners;
	private readonly IThemeCatalog _themes;
	private readonly IAppPreferenceService _preferences;
	private readonly McpTextResolver _text;

	public McpAssetItems(
		IIconPackCache icons,
		IIconPackOwnerRegistry owners,
		IThemeCatalog themes,
		IAppPreferenceService preferences,
		McpTextResolver text)
	{
		_icons = icons;
		_owners = owners;
		_themes = themes;
		_preferences = preferences;
		_text = text;
	}

	public IReadOnlyList<McpIconPackItem> IconPacks()
	{
		return _icons.GetAllPacks().Select(PackItem).ToList();
	}

	public (IReadOnlyList<McpIconItem> Items, int Total) Icons(string? packId, string? search, int offset, int limit)
	{
		var term = search?.Trim();
		var matches = _icons.GetAllPacks()
			.Where(pack => packId is null || Guid.TryParse(packId, out var id) && pack.Id == id)
			.SelectMany(pack => _icons.GetIconsByPackId(pack.Id)
				.Where(icon => icon.AppearanceOfId is null
					&& (string.IsNullOrEmpty(term) || icon.Name.Contains(term, StringComparison.OrdinalIgnoreCase)))
				.OrderBy(icon => icon.Name, StringComparer.OrdinalIgnoreCase)
				.ThenBy(icon => icon.Id)
				.Select(icon => (Pack: pack, Icon: icon)))
			.ToList();
		return (matches.Skip(offset).Take(limit).Select(match => IconItem(match.Pack, match.Icon)).ToList(),
			matches.Count);
	}

	public McpIconPackItem? IconPack(string id)
	{
		return Guid.TryParse(id, out var packId) && _icons.GetPackById(packId) is { } pack ? PackItem(pack) : null;
	}

	public McpIconItem? Icon(string id)
	{
		return Guid.TryParse(id, out var iconId)
			&& _icons.GetIconById(iconId) is { AppearanceOfId: null } icon
			&& _icons.GetPackById(icon.PackId) is { } pack
				? IconItem(pack, icon)
				: null;
	}

	public async Task<IReadOnlyList<McpThemeItem>> Themes()
	{
		var active = await ActiveTheme();
		var items = new List<McpThemeItem>();
		foreach (var entry in _themes.List())
		{
			items.Add(await ThemeItem(entry.Theme, entry.BuiltIn, entry.StorePackageId, active));
		}

		return items;
	}

	public async Task<McpThemeItem?> Theme(string id)
	{
		if (_themes.Source(id) is not { } source)
		{
			return null;
		}

		var resolved = BuiltInThemes.Resolve(source.Document);
		var item = await ThemeItem(resolved, source.BuiltIn, source.StorePackageId, await ActiveTheme());
		return item with { Document = DocumentOf(source.Document), Resolved = resolved };
	}

	// Without what the host decides, so a client can hand the document back as it is.
	private static JsonElement DocumentOf(ThemeDocument document)
	{
		var json = (JsonObject)JsonNode.Parse(ThemeDocumentWriter.Write(document))!;
		json.Remove("id");
		json.Remove("schemaVersion");
		return JsonSerializer.SerializeToElement(json);
	}

	private async Task<McpThemeItem> ThemeItem(
		ResolvedTheme theme,
		bool builtIn,
		string? storePackageId,
		string active)
	{
		return new McpThemeItem(theme.Id,
			theme.Name,
			theme.Author,
			theme.Version,
			builtIn ? await _text.Resolve(BuiltInThemes.Description(theme.Id)) : theme.Description,
			builtIn,
			theme.Id == active,
			storePackageId);
	}

	private async Task<string> ActiveTheme()
	{
		return (await _preferences.GetAppearance()).Theme?.Id ?? BuiltInThemes.MacroDeck3;
	}

	private McpIconPackItem PackItem(IconPackEntity pack)
	{
		return new McpIconPackItem(pack.Id.ToString(),
			pack.Name,
			pack.Description,
			pack.Author,
			pack.Version,
			McpIconChanges.IsReadOnly(_owners, pack),
			pack.IsDefault,
			_icons.GetIconsByPackId(pack.Id).Count(icon => icon.AppearanceOfId is null));
	}

	private McpIconItem IconItem(IconPackEntity pack, IconEntity icon)
	{
		return new McpIconItem(icon.Id.ToString(),
			pack.Id.ToString(),
			icon.Name,
			McpIconChanges.IsReadOnly(_owners, pack),
			icon.ProcessingState.ToString().ToLowerInvariant(),
			icon.ProcessingError,
			icon.IsAnimated,
			icon.Width,
			icon.Height,
			new McpIconReference(WidgetIconReference.IconPackType, icon.Id.ToString()));
	}
}
