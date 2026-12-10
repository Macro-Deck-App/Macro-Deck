using MacroDeck.Localization;
using MacroDeckHost.Infrastructure.Plugins;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.Plugins;

[TestFixture]
internal sealed class PluginLocalizationCatalogStoreTests
{
	private const string PluginId = "com.example.plugin";

	private TestPaths _paths = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		_paths.EnsureDirectoriesExist();
	}

	[TearDown]
	public void TearDown()
	{
		_paths.Cleanup();
	}

	[Test]
	public void A_saved_catalog_is_still_there_after_a_host_restart()
	{
		using (var store = NewStore())
		{
			store.Save(PluginId, "en", Catalog());
		}

		using var restarted = NewStore();
		var catalog = restarted.Find(PluginId);

		var resolved = new LocalizationCatalogRegistry();
		resolved.Register(catalog!);
		var resolver = new LocalizationResolver(resolved);
		var key = new LocalizedString(new LocalizationKey(LocalizationScope.ForPlugin(PluginId), "Connect"));
		Assert.Multiple(() =>
		{
			Assert.That(catalog!.Scope, Is.EqualTo(LocalizationScope.ForPlugin(PluginId)));
			Assert.That(catalog.DefaultCulture, Is.EqualTo("en"));
			Assert.That(resolver.Resolve(key, "en"), Is.EqualTo("Connect"));
			Assert.That(resolver.Resolve(key, "de"), Is.EqualTo("Verbinden"));
		});
	}

	[Test]
	public void Saving_again_replaces_what_the_plugin_declared_before()
	{
		using var store = NewStore();
		store.Save(PluginId, "en", Catalog());

		store.Save(PluginId,
			"en",
			new Dictionary<string, IReadOnlyDictionary<string, string>>
			{
				["en"] = new Dictionary<string, string> { ["Disconnect"] = "Disconnect" }
			});

		using var restarted = NewStore();
		var catalog = restarted.Find(PluginId)!;
		Assert.Multiple(() =>
		{
			Assert.That(catalog.TryGetTemplate("en", "Disconnect", out _), Is.True);
			Assert.That(catalog.TryGetTemplate("en", "Connect", out _), Is.False);
			Assert.That(catalog.Cultures, Is.EqualTo(new[] { "en" }));
		});
	}

	[Test]
	public void A_removed_catalog_is_gone_for_good_and_other_plugins_keep_theirs()
	{
		using (var store = NewStore())
		{
			store.Save(PluginId, "en", Catalog());
			store.Save("com.example.other", "en", Catalog());
			store.Remove(PluginId);

			Assert.That(store.Find(PluginId), Is.Null);
		}

		using var restarted = NewStore();
		Assert.Multiple(() =>
		{
			Assert.That(restarted.Find(PluginId), Is.Null);
			Assert.That(restarted.Find("com.example.other"), Is.Not.Null);
		});
	}

	[Test]
	public void A_plugin_that_never_declared_a_catalog_has_none()
	{
		using var store = NewStore();

		Assert.That(store.Find(PluginId), Is.Null);
	}

	[Test]
	public void An_unreadable_file_yields_no_catalog()
	{
		Directory.CreateDirectory(_paths.ConfigDirectory);
		File.WriteAllText(Path.Combine(_paths.ConfigDirectory, "plugin-localization-catalogs.json"),
			"{ this is not json");

		using var store = NewStore();

		Assert.That(store.Find(PluginId), Is.Null);
	}

	private PluginLocalizationCatalogStore NewStore()
	{
		return new PluginLocalizationCatalogStore(_paths, Serilog.Core.Logger.None);
	}

	private static Dictionary<string, IReadOnlyDictionary<string, string>> Catalog()
	{
		return new Dictionary<string, IReadOnlyDictionary<string, string>>
		{
			["en"] = new Dictionary<string, string> { ["Connect"] = "Connect" },
			["de"] = new Dictionary<string, string> { ["Connect"] = "Verbinden" }
		};
	}
}
