using System.Security.Cryptography;
using MacroDeck.Plugin.Packaging.Manifest;
using MacroDeck.Signing.Certificates;
using MacroDeck.Signing.Keys;
using MacroDeck.Signing.Packages;
using MacroDeck.Signing.TestSupport;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Application.Store;
using MacroDeckHost.Application.Store.Installation;
using MacroDeckHost.Application.Store.Model;
using MacroDeckHost.Application.Store.Operations;
using MacroDeckHost.Application.Store.Updates;
using MacroDeckHost.Application.Themes;
using MacroDeckHost.Infrastructure.Plugins;
using MacroDeckHost.Infrastructure.Plugins.Trust;
using MacroDeckHost.Infrastructure.Store;
using MacroDeckHost.Infrastructure.Themes;
using MacroDeckHost.Tests.UnitTests.Icons;
using MacroDeckHost.Tests.UnitTests.Licensing;
using MacroDeckHost.Tests.UnitTests.Plugins.Trust;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Tests.UnitTests.Themes;
using Microsoft.Extensions.DependencyInjection;
using Serilog.Core;

namespace MacroDeckHost.Tests.UnitTests.Store;

[TestFixture]
internal sealed class StoreThemeTests
{
	private const string PackageId = "com.acme.midnight";
	private const string ThemeId = "store.com.acme.midnight";

	private static readonly StoreRegistryOptions _options = StoreRegistryOptions.Default with
	{
		RootPublicKeyOverride = TestPki.Root.PublicKey
	};

	private TestPaths _paths = null!;
	private FakeUrlHttpClientFactory _http = null!;
	private StoreCatalog _catalog = null!;
	private StoreOperationTracker _tracker = null!;
	private JsonStoreInstallationStore _installations = null!;
	private StoreUpdateState _updates = null!;
	private StoreWithdrawalState _withdrawals = null!;
	private ThemeCatalog _themes = null!;
	private AppPreferenceService _preferences = null!;
	private RecordingMediator _mediator = null!;
	private ThemeManager _manager = null!;
	private StoreInstallExecutor _executor = null!;
	private StoreUninstallService _uninstall = null!;
	private StoreUpdateDetector _detector = null!;
	private IconTestHarness _icons = null!;
	private ServiceProvider _services = null!;
	private TestPki.IssuedCertificate _certificate = null!;

	[SetUp]
	public void SetUp()
	{
		_paths = new TestPaths();
		Directory.CreateDirectory(_paths.PluginsDirectory);
		Directory.CreateDirectory(_paths.StoreStagingDirectory);
		_http = new FakeUrlHttpClientFactory();
		_catalog = new StoreCatalog();
		_tracker = new StoreOperationTracker(new InMemoryStoreOperationStore(), TimeProvider.System);
		_installations = new JsonStoreInstallationStore(_paths, Logger.None);
		_updates = new StoreUpdateState();
		_withdrawals = new StoreWithdrawalState();
		_themes = ThemeTestFiles.Catalog(_paths);
		_mediator = new RecordingMediator();
		_icons = new IconTestHarness();
		_certificate = TestPki.IssueCertificate();
		_preferences = new AppPreferenceService(new CompanionLicenseServiceTests.MemoryPreferences(),
			new FakeBuildEnvironment(),
			new FakeHostListenerState(),
			TestColors.None,
			themes: _themes);
		var transport = new RecordingUiTransport();
		_manager = new ThemeManager(_themes,
			ThemeTestFiles.Assets(_paths),
			new ImageSharpThemeImageProcessor(),
			_preferences,
			transport,
			_mediator);
		_services = new ServiceCollection().AddScoped<IThemeManager>(_ => _manager).BuildServiceProvider();

		var plugins = new PluginInstallationCatalog(_paths, Logger.None);
		_executor = new StoreInstallExecutor(_catalog,
			new StoreCatalogQueryService(_catalog,
				plugins,
				_installations,
				new JsonStoreTestInstallationStore(_paths, Logger.None),
				new InstalledPluginSigners()),
			_tracker,
			new StoreArtifactDownloader(_http, _options, _paths, TimeProvider.System),
			new FakePluginInstaller(),
			_icons.Cache,
			_installations,
			new StoreInstallConsent(),
			new StoreInstallBackupBatches(),
			_services.GetRequiredService<IServiceScopeFactory>(),
			_paths,
			_options,
			TimeProvider.System,
			Logger.None);
		_detector = new StoreUpdateDetector(_catalog,
			plugins,
			_installations,
			_updates,
			_withdrawals,
			_options);
		_uninstall = new StoreUninstallService(_installations,
			new FakePluginInstaller(),
			null!,
			null!,
			_manager,
			_detector,
			_tracker,
			transport,
			Logger.None);
	}

	[TearDown]
	public void TearDown()
	{
		_services.Dispose();
		_icons.Dispose();
		_paths.Cleanup();
	}

	[Test]
	public async Task An_installed_theme_is_listed_with_its_package_and_survives_a_restart()
	{
		var operation = await Install("1.2.0", Theme("#112233"));

		var entry = ThemeTestFiles.Catalog(_paths).List().Single(theme => theme.StorePackageId is not null);

		Assert.Multiple(() =>
		{
			Assert.That(operation.State, Is.EqualTo(StoreOperationState.Completed), operation.ErrorMessage);
			Assert.That(entry.StorePackageId, Is.EqualTo(PackageId));
			Assert.That(entry.BuiltIn, Is.False);
			Assert.That(entry.Theme.Id, Is.EqualTo(ThemeId));
			Assert.That(entry.Theme.Version, Is.EqualTo("1.2.0"));
			Assert.That(entry.Theme.Variants["dark"].Colors["background.primary"].ToString(),
				Does.Contain("112233").IgnoreCase);
			Assert.That(entry.Theme.Icons, Contains.Key("play"));
		});
	}

	[Test]
	public async Task An_installed_theme_can_be_used_but_neither_changed_deleted_nor_exported()
	{
		await Install("1.0.0", Theme("#112233"));

		var saved = _themes.Save(ThemeId, ThemeTestFiles.Theme("midnight"));
		var used = await _manager.Use(ThemeId, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(saved.Theme, Is.Null);
			Assert.That(_themes.Delete(ThemeId), Is.False);
			Assert.That(_themes.Export(ThemeId), Is.Null);
			Assert.That(used?.Theme?.Id, Is.EqualTo(ThemeId));
		});
	}

	[Test]
	public async Task An_update_replaces_the_store_theme_and_leaves_a_theme_of_the_user_with_the_same_id_alone()
	{
		_themes.Import(ThemeTestFiles.Theme("midnight", ""","version":"9.9.9" """));
		var userFile = Path.Combine(_paths.ThemesDirectory, "midnight.json");
		var before = await File.ReadAllBytesAsync(userFile);
		await Install("1.0.0", Theme("#112233"));
		_catalog.Swap(Snapshot("2.0.0", []));
		var offered = _detector.Check();

		await Install("2.0.0", Theme("#445566"));

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(offered.Select(update => (update.Kind, update.PackageId, update.LatestVersion)),
				Is.EqualTo(new[] { (StoreExtensionKind.Theme, PackageId, "2.0.0") }));
			Assert.That(StoreUpdateScope.IsUpdatable(StoreExtensionKind.Theme), Is.True);
			Assert.That(_themes.Resolve(ThemeId).Version, Is.EqualTo("2.0.0"));
			Assert.That(_installations.Find(StoreExtensionKind.Theme, PackageId)!.Version, Is.EqualTo("2.0.0"));
			Assert.That(_themes.List().Count(theme => theme.StorePackageId is not null), Is.EqualTo(1));
			Assert.That(await File.ReadAllBytesAsync(userFile), Is.EqualTo(before));
			Assert.That(_themes.Resolve("midnight").Version, Is.EqualTo("9.9.9"));
		});
	}

	[Test]
	public async Task An_update_of_the_theme_in_use_is_shown_at_once()
	{
		await Install("1.0.0", Theme("#112233"));
		await _manager.Use(ThemeId, CancellationToken.None);
		_mediator.Published.Clear();

		await Install("2.0.0", Theme("#445566"));

		Assert.That(_mediator.Published.OfType<AppearanceChangedNotification>()
				.Select(change => change.Appearance.Theme?.Version),
			Is.EqualTo(new[] { "2.0.0" }));
	}

	[Test]
	public async Task Uninstalling_the_theme_in_use_switches_to_the_default_and_keeps_the_users_own()
	{
		_themes.Import(ThemeTestFiles.Theme("midnight"));
		await Install("1.0.0", Theme("#112233"));
		await _manager.Use(ThemeId, CancellationToken.None);

		var result = await _uninstall.Uninstall(StoreExtensionKind.Theme, PackageId);
		var again = await _uninstall.Uninstall(StoreExtensionKind.Theme, PackageId);

		await Assert.MultipleAsync(async () =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(again.Error, Is.EqualTo(StoreUninstallError.NotInstalled));
			Assert.That((await _preferences.GetAppearance()).Theme?.Id, Is.EqualTo(BuiltInThemes.MacroDeck3));
			Assert.That(_themes.Contains(ThemeId), Is.False);
			Assert.That(_themes.Contains("midnight"), Is.True);
			Assert.That(_installations.Find(StoreExtensionKind.Theme, PackageId), Is.Null);
			Assert.That(ThemeTestFiles.Catalog(_paths).Contains(ThemeId), Is.False);
		});
	}

	[Test]
	public async Task Uninstalling_another_theme_keeps_the_one_in_use()
	{
		_themes.Import(ThemeTestFiles.Theme("mine"));
		await Install("1.0.0", Theme("#112233"));
		await _manager.Use("mine", CancellationToken.None);

		await _uninstall.Uninstall(StoreExtensionKind.Theme, PackageId);

		Assert.That((await _preferences.GetAppearance()).Theme?.Id, Is.EqualTo("mine"));
	}

	[Test]
	public async Task A_package_that_is_unsigned_changed_or_signed_by_a_stranger_is_refused()
	{
		var unsigned = await Install("1.0.0", Theme("#112233"), sign: false);
		var changed = await Install("1.0.0", Theme("#112233"), tamper: true);
		var stranger = await Install("1.0.0",
			Theme("#112233"),
			certificate: TestPki.IssueCertificate(signingRoot: TestPki.OtherRoot));

		AssertRefused(unsigned, StoreOperationError.SignatureUnverifiable);
		AssertRefused(changed, StoreOperationError.SignatureInvalid);
		AssertRefused(stranger, StoreOperationError.SignatureUntrusted);
	}

	[Test]
	public async Task A_package_whose_certificate_was_revoked_is_refused()
	{
		var operation = await Install("1.0.0", Theme("#112233"), revoked: [_certificate.CertificateId]);

		AssertRefused(operation, StoreOperationError.SignatureUntrusted);
	}

	[Test]
	public async Task A_theme_written_for_a_newer_version_asks_for_an_update_of_macro_deck()
	{
		var newer = ThemeTestFiles.Theme("midnight", "", 99);

		var operation = await Install("1.0.0", newer);

		AssertRefused(operation, StoreOperationError.RequiresNewerMacroDeck);
	}

	[Test]
	public async Task A_package_id_that_is_no_store_id_is_not_installed()
	{
		var operation = await Install("1.0.0", Theme("#112233"), "Midnight");

		AssertRefused(operation, StoreOperationError.MalformedPackage);
	}

	[Test]
	public async Task A_host_that_does_not_know_themes_still_reads_the_other_records()
	{
		_installations.Save(new StoreInstallationRecord
		{
			Origin = _options.BaseUrl.ToString(),
			Kind = StoreExtensionKind.IconPack,
			PackageId = "com.acme.icons",
			Version = "1.0.0",
			InstalledAt = DateTimeOffset.UtcNow,
			TargetIds = [Guid.NewGuid()]
		});

		await Install("1.0.0", Theme("#112233"));

		var known = await File.ReadAllTextAsync(Path.Combine(_paths.StoreDirectory, "installations.json"));
		Assert.Multiple(() =>
		{
			Assert.That(known, Does.Contain("com.acme.icons"));
			Assert.That(known, Does.Not.Contain(PackageId));
			Assert.That(_installations.LoadAll().Select(record => record.PackageId),
				Is.EquivalentTo(new[] { "com.acme.icons", PackageId }));
		});
	}

	[Test]
	public async Task A_record_whose_theme_is_gone_is_dropped_and_others_stay()
	{
		await Install("1.0.0", Theme("#112233"));
		var reconciler = new StoreInstallationReconciler(_installations, _icons.Cache, _themes);

		reconciler.PruneOrphanedThemeRecords();
		var kept = _installations.Find(StoreExtensionKind.Theme, PackageId);
		File.Delete(Path.Combine(_paths.ThemesDirectory, "store", "packages", ThemeId + ".json"));
		reconciler.PruneOrphanedThemeRecords();

		Assert.Multiple(() =>
		{
			Assert.That(kept, Is.Not.Null);
			Assert.That(_installations.Find(StoreExtensionKind.Theme, PackageId), Is.Null);
		});
	}

	[TestCase(false)]
	[TestCase(true)]
	public async Task Clean_up_keeps_the_pictures_of_a_store_theme_even_when_it_cannot_be_read(bool broken)
	{
		await Install("1.0.0", Theme("#112233"));
		var picture = _themes.Resolve(ThemeId).Icons["play"];
		File.SetLastWriteTimeUtc(Path.Combine(_paths.ThemesDirectory, "assets", picture), DateTime.UtcNow.AddDays(-30));
		if (broken)
		{
			await File.WriteAllTextAsync(Path.Combine(_paths.ThemesDirectory, "store", "packages", ThemeId + ".json"),
				"{");
		}

		ThemeTestFiles.Catalog(_paths).RemoveUnusedAssets(new HashSet<string>());

		Assert.That(ThemeTestFiles.Assets(_paths).Size(picture), Is.Not.Null);
	}

	[TestCase("com.example.hue-lights", true)]
	[TestCase("com.example", true)]
	[TestCase("my-plugin2.a", true)]
	[TestCase("com.Example.hue_lights", false)]
	[TestCase("myplugin", false)]
	[TestCase("-my.a", false)]
	[TestCase("my--plugin.a", false)]
	[TestCase("my-.a", false)]
	[TestCase("1a.b", false)]
	[TestCase("a..b", false)]
	[TestCase("a.b.", false)]
	[TestCase("../../settings", false)]
	[TestCase("a.b/c", false)]
	[TestCase("a.b\n", false)]
	[TestCase("", false)]
	public void Store_ids_follow_the_manifest_reference(string id, bool valid)
	{
		Assert.That(StorePackageIds.IsValid(id), Is.EqualTo(valid));
	}

	private static byte[] Theme(string background)
	{
		return ThemeTestFiles.Theme("midnight",
			$$$$""","icons":{"play":"play.png"},"variants":{"dark":{"colors":{"background.primary":"{{{{background}}}}"}}}""");
	}

	private static StoreCatalogSnapshot Snapshot(
		string version,
		byte[] artifact,
		string packageId = PackageId,
		IReadOnlyList<string>? revoked = null)
	{
		var release = new StoreReleaseManifest
		{
			Version = version,
			ArtifactUrl = new Uri("https://cdn.example/midnight.macroDeckTheme"),
			Sha256 = Convert.ToHexStringLower(SHA256.HashData(artifact)),
			Size = artifact.Length
		};
		return new StoreCatalogSnapshot
		{
			Sequence = 1,
			RevokedKeyIds = revoked ?? [],
			Entries =
			[
				new StoreCatalogEntry
				{
					Kind = StoreExtensionKind.Theme,
					Id = packageId,
					Name = "Midnight",
					LatestVersion = version,
					LatestRelease = release
				}
			]
		};
	}

	private async Task<StoreOperation> Install(
		string version,
		byte[] document,
		string packageId = PackageId,
		bool sign = true,
		bool tamper = false,
		TestPki.IssuedCertificate? certificate = null,
		IReadOnlyList<string>? revoked = null)
	{
		var artifact = await Package(document, sign, tamper, certificate ?? _certificate);
		_http.Body = artifact;
		_catalog.Swap(Snapshot(version, artifact, packageId, revoked));
		var operation = _tracker.Create(StoreOperationKind.Install,
			StoreExtensionKind.Theme,
			packageId,
			version,
			"Midnight",
			null);

		await _executor.Execute(operation.Id);

		return _tracker.Find(operation.Id)!;
	}

	private async Task<byte[]> Package(
		byte[] document,
		bool sign,
		bool tamper,
		TestPki.IssuedCertificate certificate)
	{
		var folder = Directory.CreateDirectory(Path.Combine(_paths.StoreDirectory, $"{Guid.NewGuid():N}")).FullName;
		var source = Path.Combine(folder, "theme.macroDeckTheme");
		await File.WriteAllBytesAsync(source,
			ThemeTestFiles.Package("midnight", document, [("play.png", ThemeTestFiles.Png())]));
		if (!sign)
		{
			return await File.ReadAllBytesAsync(source);
		}

		var signingCertificate = SigningCertificateChain.Verify(certificate.CertificateBytes,
			certificate.CertificateSignatureBytes,
			null,
			null,
			certificate == _certificate ? TestPki.Root.PublicKey : TestPki.OtherRoot.PublicKey,
			SigningCertificateChain.PackageKeyUsage);
		Assert.That(signingCertificate.Success, Is.True, signingCertificate.Message);
		using var material = SigningMaterial
			.Create(certificate.PrivateKey, signingCertificate.TrustedCertificate!.Certificate)
			.Material!;
		var output = Path.Combine(folder, "signed.macroDeckTheme");
		var signed = await PackageSigner.SignAsync(source,
			output,
			material,
			certificate.CertificateBytes,
			certificate.CertificateSignatureBytes,
			new PluginManifestReader());
		Assert.That(signed.Success, Is.True, signed.Message);
		if (tamper)
		{
			PackageArchiveFixtures.ReplaceEntry(output, "play.png", "changed");
		}

		return await File.ReadAllBytesAsync(output);
	}

	private void AssertRefused(StoreOperation operation, StoreOperationError error)
	{
		Assert.Multiple(() =>
		{
			Assert.That(operation.State, Is.EqualTo(StoreOperationState.Failed));
			Assert.That(operation.Error, Is.EqualTo(error), operation.ErrorMessage);
			Assert.That(_themes.List().All(theme => theme.BuiltIn), Is.True);
			Assert.That(_installations.LoadAll(), Is.Empty);
			Assert.That(Directory.Exists(Path.Combine(_paths.StoreStagingDirectory, operation.Id.ToString("N"))),
				Is.False);
		});
	}

	private sealed class FakeBuildEnvironment : IBuildEnvironment
	{
		public string Version => "0.0.0-test";

		public bool IsBeta => false;

		public BuildChannel Channel => BuildChannel.Production;
	}
}
