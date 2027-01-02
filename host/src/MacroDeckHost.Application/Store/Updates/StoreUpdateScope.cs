using MacroDeckHost.Application.Store.Model;

namespace MacroDeckHost.Application.Store.Updates;

public static class StoreUpdateScope
{
	// A profile template "update" imports a second copy of the profile, so it is never batched or announced.
	public static bool IsUpdatable(StoreExtensionKind kind)
	{
		return kind is StoreExtensionKind.Plugin or StoreExtensionKind.IconPack or StoreExtensionKind.Theme;
	}

	public static string Key(StoreAvailableUpdate update)
	{
		return $"{update.Kind}:{update.PackageId.ToLowerInvariant()}@{update.LatestVersion}";
	}
}
