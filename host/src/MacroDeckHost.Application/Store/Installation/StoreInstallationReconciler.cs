using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Store.Model;
using MacroDeckHost.Application.Themes;

namespace MacroDeckHost.Application.Store.Installation;

public sealed class StoreInstallationReconciler : IStoreInstallationReconciler
{
	private readonly IStoreInstallationStore _installations;
	private readonly IIconPackCache _iconPackCache;
	private readonly IThemeCatalog _themes;

	public StoreInstallationReconciler(
		IStoreInstallationStore installations,
		IIconPackCache iconPackCache,
		IThemeCatalog themes)
	{
		_installations = installations;
		_iconPackCache = iconPackCache;
		_themes = themes;
	}

	public void PruneOrphanedIconPackRecords()
	{
		foreach (var record in _installations.LoadAll())
		{
			if (record.Kind != StoreExtensionKind.IconPack)
			{
				continue;
			}

			if (record.TargetIds.Any(id => _iconPackCache.GetPackById(id) is not null))
			{
				continue;
			}

			_installations.Delete(record.Kind, record.PackageId);
		}
	}

	public void PruneOrphanedThemeRecords()
	{
		foreach (var record in _installations.LoadAll())
		{
			if (record.Kind == StoreExtensionKind.Theme && !_themes.HasStoreFile(record.PackageId))
			{
				_installations.Delete(record.Kind, record.PackageId);
			}
		}
	}
}
