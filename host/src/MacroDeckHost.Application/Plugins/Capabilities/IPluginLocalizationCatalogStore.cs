using MacroDeck.Localization;

namespace MacroDeckHost.Application.Plugins.Capabilities;

public interface IPluginLocalizationCatalogStore
{
	LocalizationCatalog? Find(string pluginId);

	void Save(
		string pluginId,
		string defaultCulture,
		IReadOnlyDictionary<string, IReadOnlyDictionary<string, string>> templatesByCulture);

	void Remove(string pluginId);
}
