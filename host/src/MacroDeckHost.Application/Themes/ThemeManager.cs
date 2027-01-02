using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Themes;
using Mediator;

namespace MacroDeckHost.Application.Themes;

public sealed class ThemeManager : IThemeManager
{
	private readonly IThemeCatalog _themes;
	private readonly IThemeAssetStore _assets;
	private readonly IThemeImageProcessor _images;
	private readonly IAppPreferenceService _preferences;
	private readonly IUiTransport _ui;
	private readonly IMediator _mediator;

	public ThemeManager(
		IThemeCatalog themes,
		IThemeAssetStore assets,
		IThemeImageProcessor images,
		IAppPreferenceService preferences,
		IUiTransport ui,
		IMediator mediator)
	{
		_themes = themes;
		_assets = assets;
		_images = images;
		_preferences = preferences;
		_ui = ui;
		_mediator = mediator;
	}

	public Task<ThemeImportResult> Save(string id, ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
	{
		return Stored(_themes.Save(id, content), cancellationToken);
	}

	public Task<ThemeImportResult> Import(ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
	{
		return Stored(_themes.Import(content), cancellationToken);
	}

	public Task<ThemeImportResult> InstallFromStore(
		string packageId,
		string version,
		ReadOnlyMemory<byte> content,
		CancellationToken cancellationToken)
	{
		return Stored(_themes.InstallFromStore(packageId, version, content), cancellationToken);
	}

	public Task<bool> Delete(string id, CancellationToken cancellationToken)
	{
		return Remove(() => _themes.Delete(id), cancellationToken);
	}

	public Task<bool> RemoveFromStore(string packageId, CancellationToken cancellationToken)
	{
		return Remove(() => _themes.RemoveFromStore(packageId), cancellationToken);
	}

	private async Task<bool> Remove(Func<bool> remove, CancellationToken cancellationToken)
	{
		var active = (await _preferences.GetAppearance()).Theme?.Id;
		var wasKnown = _themes.Contains(active);
		if (!remove())
		{
			return false;
		}

		if (wasKnown && !_themes.Contains(active))
		{
			await Publish(await _preferences.SetTheme(BuiltInThemes.MacroDeck3), cancellationToken);
		}

		await AnnounceChange(cancellationToken);
		return true;
	}

	public async Task<AppearanceSettings?> Use(string id, CancellationToken cancellationToken)
	{
		if (!_themes.Contains(id))
		{
			return null;
		}

		var appearance = await _preferences.SetTheme(id);
		await Publish(appearance, cancellationToken);
		return appearance;
	}

	public async Task<ThemeAssetResult> AddAsset(
		ReadOnlyMemory<byte> content,
		string fileName,
		ThemeAssetKind kind,
		CancellationToken cancellationToken)
	{
		if (content.Length > ThemePackageLimits.MaxAssetBytes)
		{
			return Rejected(ThemeAssetRejection.TooLarge);
		}

		if (await _images.Normalize(content, fileName, kind, cancellationToken) is not { } image)
		{
			return Rejected(ThemeAssetRejection.InvalidImage);
		}

		if (image.Length > ThemePackageLimits.MaxAssetBytes)
		{
			return Rejected(ThemeAssetRejection.TooLarge);
		}

		return _assets.Add(image, kind) is { } name
			? new ThemeAssetResult(name, null)
			: Rejected(ThemeAssetRejection.InvalidImage);
	}

	private static ThemeAssetResult Rejected(ThemeAssetRejection rejection)
	{
		return new ThemeAssetResult(null, rejection);
	}

	private async Task<ThemeImportResult> Stored(ThemeImportResult result, CancellationToken cancellationToken)
	{
		if (result.Theme is not { } theme)
		{
			return result;
		}

		var appearance = await _preferences.GetAppearance();
		if (appearance.Theme?.Id == theme.Id)
		{
			await Publish(appearance, cancellationToken);
		}

		await AnnounceChange(cancellationToken);
		return result;
	}

	private async Task AnnounceChange(CancellationToken cancellationToken)
	{
		await _ui.SendToGroup(UiAdminGroups.Admin, new ThemesChangedEvent(), cancellationToken);
	}

	private async Task Publish(AppearanceSettings appearance, CancellationToken cancellationToken)
	{
		await _mediator.Publish(new AppearanceChangedNotification(appearance), cancellationToken);
	}
}
