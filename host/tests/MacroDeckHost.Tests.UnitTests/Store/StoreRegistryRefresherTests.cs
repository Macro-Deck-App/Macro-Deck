using System.IO.Compression;
using System.Net;
using MacroDeck.Signing.Certificates;
using MacroDeck.Signing.TestSupport;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Store;
using MacroDeckHost.Application.Store.Model;
using MacroDeckHost.Infrastructure.Store;
using MacroDeckHost.Tests.UnitTests.TestSupport;
using MacroDeckHost.Tests.UnitTests.Auth;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Store;

/// <summary>The official registry must fail closed: anything the signed manifest does not vouch for is
/// refused, and a refusal never costs the catalog that was already verified.</summary>
[TestFixture]
internal sealed class StoreRegistryRefresherTests
{
	private const string Commit = "0123456789abcdef0123456789abcdef01234567";

	private static readonly string[] _registryUsage = [SigningCertificateChain.RegistryKeyUsage];
	private static readonly string[] _packageUsage = [SigningCertificateChain.PackageKeyUsage];
	private static readonly string[] _expectedHistory = ["2.2.0", "2.1.0", "2.0.0"];
	private static readonly string[] _netTen = ["net10.0"];
	private static readonly string[] _serilogOnly = ["Serilog"];

	private static readonly string[] _expectedLanguages = ["en", "de", "zh-Hant-TW"];

	private static readonly string[] _declaredAiServices = ["OpenAI"];

	private static readonly string[] _normalizedTags = ["ok", "streaming"];
	private static readonly string[] _seededIds = ["com.acme.hue", "com.acme.material", "com.acme.streamer"];

	private static readonly DateTimeOffset _now = DateTimeOffset.UtcNow;

	private TestPaths _paths = null!;
	private ManualTimeProvider _time = null!;
	private StoreCatalog _catalog = null!;
	private JsonStoreRegistryStateStore _state = null!;
	private StoreRegistryRefreshTracker _tracker = null!;
	private StubHostApplicationLifetime _lifetime = null!;
	private RecordingMediator _mediator = null!;

	[SetUp]
	public void SetUp()
	{
		_mediator = new RecordingMediator();
		_paths = new TestPaths();
		Directory.CreateDirectory(_paths.StoreRegistryDirectory);
		Directory.CreateDirectory(_paths.StoreRegistryStagingDirectory);
		_time = new ManualTimeProvider { Now = _now };
		_catalog = new StoreCatalog();
		_state = new JsonStoreRegistryStateStore(_paths, Log.Logger);
		_tracker = new StoreRegistryRefreshTracker(_time);
		_lifetime = new StubHostApplicationLifetime();
	}

	[TearDown]
	public void TearDown()
	{
		_lifetime.Dispose();
		_paths.Cleanup();
	}

	private StoreRegistryRefresher Create(
		StoreRegistryFixture fixture,
		TimeSpan? maxSnapshotAge = null,
		IReadOnlyList<TimeSpan>? retryDelays = null,
		Mediator.IMediator? mediator = null,
		long? maxArchiveBytes = null)
	{
		return Create(fixture.Build(), maxSnapshotAge, retryDelays, mediator, maxArchiveBytes);
	}

	private StoreRegistryRefresher Create(
		IHttpClientFactory transport,
		TimeSpan? maxSnapshotAge = null,
		IReadOnlyList<TimeSpan>? retryDelays = null,
		Mediator.IMediator? mediator = null,
		long? maxArchiveBytes = null)
	{
		return new StoreRegistryRefresher(transport,
			StoreRegistryOptions.Default with
			{
				BaseUrl = new Uri(StoreRegistryFixture.BaseUrl),
				ArchiveUrl = new Uri(StoreRegistryFixture.ArchiveUrl),
				RootPublicKeyOverride = TestPki.Root.PublicKey,
				MaxSnapshotAge = maxSnapshotAge ?? StoreRegistryOptions.Default.MaxSnapshotAge,
				UpdateRaceRetryDelays = retryDelays ?? [],
				MaxRegistryArchiveBytes = maxArchiveBytes ?? StoreRegistryOptions.Default.MaxRegistryArchiveBytes
			},
			_state,
			new StoreRegistryReader(Log.Logger),
			_catalog,
			_paths,
			_time,
			_tracker,
			mediator ?? _mediator,
			_lifetime,
			Log.Logger);
	}

	private static StoreRegistryFixture Registry(
		long sequence = 1,
		TestPki.IssuedCertificate? certificate = null,
		TestPki.IssuedCertificate? issuer = null)
	{
		var fixture = new StoreRegistryFixture(certificate, issuer)
		{
			Sequence = sequence,
			SignedAt = _now
		};
		fixture.AddPackage("plugin",
			"com.acme.hue",
			"2.1.0",
			"Hue Bridge",
			"Philips Hue lights",
			"Acme");
		fixture.AddPackage("icon-pack",
			"com.acme.material",
			"1.0.0",
			"Material Icons",
			publisher: "Acme");
		fixture.AddPackage("profile",
			"com.acme.streamer",
			"1.0.0",
			"Streamer Profile",
			publisher: "Acme");
		return fixture;
	}

	[Test]
	public async Task A_signed_registry_is_accepted_and_its_packages_become_the_catalog()
	{
		var refresher = Create(Registry());

		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id),
				Is.EquivalentTo(_seededIds));
			Assert.That(refresher.Status.HasCatalog, Is.True);
		});
	}

	[Test]
	public async Task Every_published_version_contributes_its_own_release_notes_newest_first()
	{
		var fixture = Registry();
		fixture.AddVersion("plugins", "com.acme.hue", "2.0.0");
		fixture.AddVersion("plugins", "com.acme.hue", "2.2.0");

		await Create(fixture).Refresh();

		var history = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History;
		Assert.Multiple(() =>
		{
			Assert.That(history.Select(entry => entry.Version), Is.EqualTo(_expectedHistory));
			Assert.That(history[0].Changelog, Is.EqualTo("# 2.2.0"));
		});
	}

	[Test]
	public async Task Every_published_version_keeps_its_own_verified_release_so_it_can_be_installed()
	{
		var fixture = Registry();
		fixture.Write("plugins/com.acme.hue/versions/2.0.0/manifest.json",
			new
			{
				url = "https://assets.test/com.acme.hue/2.0.0/older.bin",
				sha256 = new string('b', 64),
				size = 2048L,
				uploadedAt = DateTimeOffset.UnixEpoch
			});

		await Create(fixture).Refresh();

		var entry = _catalog.Snapshot.Entries.Single(candidate => candidate.Id == "com.acme.hue");
		var older = entry.FindRelease("2.0.0");
		Assert.Multiple(() =>
		{
			Assert.That(older?.ArtifactUrl, Is.EqualTo(new Uri("https://assets.test/com.acme.hue/2.0.0/older.bin")));
			Assert.That(older?.Sha256, Is.EqualTo(new string('b', 64)));
			Assert.That(older?.Size, Is.EqualTo(2048));
			Assert.That(entry.History.Single(version => version.Version == "2.0.0").Size, Is.EqualTo(2048));
			Assert.That(entry.History.Select(version => version.HasRelease), Has.All.True);
		});
	}

	[Test]
	public async Task A_malformed_older_release_only_makes_that_version_uninstallable()
	{
		var fixture = Registry();
		fixture.Write("plugins/com.acme.hue/versions/2.0.0/manifest.json",
			new
			{
				url = "http://assets.test/com.acme.hue/2.0.0/insecure.bin",
				sha256 = new string('b', 64),
				size = 2048L
			});
		fixture.WriteText("plugins/com.acme.hue/versions/1.0.0/manifest.json", "{ not json");

		var result = await Create(fixture).Refresh();

		var entry = _catalog.Snapshot.Entries.Single(candidate => candidate.Id == "com.acme.hue");
		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(entry.FindRelease("2.0.0"), Is.Null);
			Assert.That(entry.FindRelease("1.0.0"), Is.Null);
			Assert.That(entry.FindRelease(entry.LatestVersion), Is.Not.Null);
			Assert.That(entry.History.Where(version => version.Version != entry.LatestVersion)
					.Select(version => (version.HasRelease, version.Size)),
				Has.All.EqualTo((false, (long?)null)));
		});
	}

	[Test]
	public async Task A_version_that_published_its_dependencies_lists_them_and_one_that_did_not_lists_none()
	{
		var fixture = Registry();
		fixture.AddVersion("plugins", "com.acme.hue", "2.0.0");
		fixture.AddDependencies("plugins",
			"com.acme.hue",
			"2.1.0",
			new[]
			{
				new
				{
					framework = "net10.0",
					packages = new object[]
					{
						new
						{
							id = "MacroDeck.Sdk",
							version = "3.0.0-beta.16",
							requestedVersion = "3.0.0-beta.16",
							direct = true
						},
						new { id = "Serilog", version = "4.4.0", direct = false }
					}
				}
			},
			"10.0.401");

		await Create(fixture).Refresh();

		var history = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History;
		var dependencies = history.Single(entry => entry.Version == "2.1.0").Dependencies;
		Assert.Multiple(() =>
		{
			Assert.That(dependencies?.SdkVersion, Is.EqualTo("10.0.401"));
			Assert.That(dependencies?.Frameworks.Select(framework => framework.Framework), Is.EqualTo(_netTen));
			Assert.That(dependencies?.Frameworks.Single().Packages,
				Is.EqualTo(new[]
				{
					new StoreDependencyPackage
					{
						Id = "MacroDeck.Sdk",
						Version = "3.0.0-beta.16",
						RequestedVersion = "3.0.0-beta.16",
						Direct = true
					},
					new StoreDependencyPackage { Id = "Serilog", Version = "4.4.0", Direct = false }
				}));
			Assert.That(history.Single(entry => entry.Version == "2.0.0").Dependencies, Is.Null);
		});
	}

	[Test]
	public async Task A_dependency_entry_that_breaks_the_schema_is_dropped_and_the_rest_of_the_list_stays()
	{
		var fixture = Registry();
		fixture.AddDependencies("plugins",
			"com.acme.hue",
			"2.1.0",
			new object[]
			{
				new
				{
					framework = "net10.0",
					packages = new object[]
					{
						new { id = "Serilog", version = "4.4.0", direct = false },
						new { id = "Bad Id", version = "1.0.0", direct = false },
						new { id = "Avalonia", version = "latest", direct = false },
						new { id = "Missing.Direct", version = "1.0.0" },
						new { id = "Bad.Range", version = "1.0.0", requestedVersion = "1.0;rm", direct = true },
						"not an object"
					}
				},
				new { framework = "net 10", packages = Array.Empty<object>() }
			});

		var result = await Create(fixture).Refresh();

		var dependencies = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue")
			.History
			.Single(entry => entry.Version == "2.1.0")
			.Dependencies;
		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(dependencies?.Frameworks.Select(framework => framework.Framework), Is.EqualTo(_netTen));
			Assert.That(dependencies?.Frameworks.Single().Packages.Select(package => package.Id),
				Is.EqualTo(_serilogOnly));
		});
	}

	[Test]
	public async Task A_version_names_the_commit_and_tag_it_was_built_from()
	{
		var fixture = Registry();
		fixture.AddVersion("plugins", "com.acme.hue", "2.0.0", new { tag = "release/v2.0.0", commit = Commit });

		await Create(fixture).Refresh();

		var source = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue")
			.History
			.Single(entry => entry.Version == "2.0.0")
			.Source;
		Assert.That(source, Is.EqualTo(new StoreVersionSource { Commit = Commit, Tag = "release/v2.0.0" }));
	}

	[TestCase("not an object")]
	[TestCase("ABCDEF0123456789ABCDEF0123456789ABCDEF01", "-v2")]
	[TestCase("0123456789abcdef", "/v2")]
	[TestCase(null, "v2/")]
	[TestCase(null, "v2.lock")]
	[TestCase(null, "v2/../main")]
	[TestCase(null, "v2 beta")]
	public async Task A_source_reference_that_breaks_the_rules_is_ignored_and_the_version_stays_installable(
		string? commit,
		string? tag = null)
	{
		var fixture = Registry();
		fixture.AddVersion("plugins",
			"com.acme.hue",
			"2.0.0",
			commit == "not an object" ? (object)commit : new { tag, commit });

		var result = await Create(fixture).Refresh();

		var entry = _catalog.Snapshot.Entries.Single(candidate => candidate.Id == "com.acme.hue");
		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(entry.History.Single(version => version.Version == "2.0.0").Source, Is.Null);
			Assert.That(entry.FindRelease("2.0.0"), Is.Not.Null);
		});
	}

	[Test]
	public async Task A_dependency_list_names_its_ecosystem_and_one_it_cannot_read_as_unknown()
	{
		var fixture = Registry();
		fixture.AddVersion("plugins", "com.acme.hue", "1.0.0");
		fixture.AddVersion("plugins", "com.acme.hue", "2.0.0");
		fixture.AddVersion("plugins", "com.acme.hue", "2.2.0");
		var frameworks = new[] { new { framework = "net10.0", packages = Array.Empty<object>() } };
		fixture.AddDependencies("plugins", "com.acme.hue", "2.2.0", frameworks, ecosystem: "npm");
		fixture.AddDependencies("plugins", "com.acme.hue", "2.1.0", frameworks);
		fixture.AddDependencies("plugins", "com.acme.hue", "2.0.0", frameworks, ecosystem: "Npm!");
		fixture.AddDependencies("plugins", "com.acme.hue", "1.0.0", frameworks, ecosystem: 42);

		await Create(fixture).Refresh();

		var history = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History;
		Assert.Multiple(() =>
		{
			Assert.That(history.Select(entry => entry.Dependencies?.Ecosystem),
				Is.EqualTo(new[] { "npm", null, "unknown", "unknown" }));
			Assert.That(history.Select(entry => entry.Dependencies?.Frameworks.Count), Has.All.EqualTo(1));
		});
	}

	[Test]
	public async Task A_malformed_dependency_list_reads_as_no_list_without_failing_the_refresh()
	{
		var fixture = Registry();
		fixture.AddVersion("plugins", "com.acme.hue", "2.0.0");
		fixture.AddVersion("plugins", "com.acme.hue", "2.2.0");
		fixture.WriteText("plugins/com.acme.hue/versions/2.2.0/dependencies.json", "{ not json");
		fixture.AddDependencies("plugins", "com.acme.hue", "2.1.0", "net10.0");
		fixture.AddDependencies("plugins",
			"com.acme.hue",
			"2.0.0",
			Enumerable.Range(0, 33)
				.Select(index => new { framework = $"net{index}.0", packages = Array.Empty<object>() }));

		var result = await Create(fixture).Refresh();

		var history = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History;
		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(history.Select(entry => entry.Dependencies), Has.All.Null);
		});
	}

	[Test]
	public async Task A_list_without_frameworks_has_no_dependencies_while_one_with_only_broken_frameworks_is_no_list()
	{
		var fixture = Registry();
		fixture.AddVersion("plugins", "com.acme.hue", "2.0.0");
		fixture.AddDependencies("plugins", "com.acme.hue", "2.1.0", Array.Empty<object>());
		fixture.AddDependencies("plugins",
			"com.acme.hue",
			"2.0.0",
			new[] { new { framework = "not a framework!", packages = Array.Empty<object>() } });

		await Create(fixture).Refresh();

		var history = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History;
		Assert.Multiple(() =>
		{
			Assert.That(history.Single(entry => entry.Version == "2.1.0").Dependencies?.Frameworks, Is.Empty);
			Assert.That(history.Single(entry => entry.Version == "2.0.0").Dependencies, Is.Null);
		});
	}

	/// <summary>The registry is the only thing that can say which languages a package ships before it is
	/// installed; a package that declares none says nothing, which is never the same as "English only".</summary>
	[Test]
	public async Task A_packages_declared_languages_reach_the_catalog_and_an_absent_list_stays_empty()
	{
		var fixture = Registry();
		fixture.AddPackage("plugin",
			"com.acme.translated",
			"1.0.0",
			"Translated Plugin",
			languages: ["en", "de", "zh-Hant-TW"]);

		await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.translated").Languages,
				Is.EqualTo(_expectedLanguages));
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").Languages,
				Is.Empty);
		});
	}

	[Test]
	public async Task A_packages_ai_declaration_reaches_the_catalog_and_an_absent_one_stays_undeclared()
	{
		var fixture = Registry();
		fixture.AddPackage("plugin",
			"com.acme.assistant",
			ai: new { interaction = true, generatedContent = true, services = new[] { "OpenAI" } });
		fixture.AddPackage("icon-pack",
			"com.acme.generated-icons",
			ai: new { generatedAssets = true });

		await Create(fixture).Refresh();

		var assistant = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.assistant").Ai;
		var icons = _catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.generated-icons").Ai;
		Assert.Multiple(() =>
		{
			Assert.That(assistant!.Interaction, Is.True);
			Assert.That(assistant.GeneratedContent, Is.True);
			Assert.That(assistant.GeneratedAssets, Is.False);
			Assert.That(assistant.Services, Is.EqualTo(_declaredAiServices));
			Assert.That(icons!.GeneratedAssets, Is.True);
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").Ai, Is.Null);
		});
	}

	[Test]
	public async Task A_malformed_ai_declaration_keeps_the_package_listed_as_undeclared()
	{
		var fixture = Registry();
		fixture.AddPackage("plugin", "com.acme.odd", ai: "yes");

		await Create(fixture).Refresh();

		var entry = _catalog.Snapshot.Entries.SingleOrDefault(candidate => candidate.Id == "com.acme.odd");
		Assert.Multiple(() =>
		{
			Assert.That(entry, Is.Not.Null);
			Assert.That(entry!.Ai, Is.Null);
		});
	}

	[Test]
	public async Task A_packages_tags_reach_the_catalog_normalized_and_bad_entries_never_cost_the_listing()
	{
		var fixture = Registry();
		fixture.AddPackage("plugin",
			"com.acme.tagged",
			tags: new object[] { 1, " OK ", "Bad Tag", "a--b", new string('x', 33), "ok", "streaming" });
		fixture.AddPackage("plugin", "com.acme.number", tags: 5);
		fixture.AddPackage("plugin", "com.acme.object", tags: new { streaming = true });

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(Tags("com.acme.tagged"), Is.EqualTo(_normalizedTags));
			Assert.That(Tags("com.acme.number"), Is.Empty);
			Assert.That(Tags("com.acme.object"), Is.Empty);
			Assert.That(Tags("com.acme.hue"), Is.Empty);
		});
	}

	private IReadOnlyList<string> Tags(string id)
	{
		return _catalog.Snapshot.Entries.Single(entry => entry.Id == id).Tags;
	}

	[Test]
	public async Task A_packages_valid_additional_links_reach_the_catalog_in_declared_order()
	{
		var fixture = Registry();
		fixture.AddPackage("plugin",
			"com.acme.linked",
			additionalLinks: new object[]
			{
				new { type = "documentation", url = "https://docs.acme.test" },
				new { type = "wiki", url = "javascript:alert(1)" },
				new { type = "roadmap", url = "https://acme.test/roadmap" },
				new { type = "custom", label = "Setup Guide", url = "https://acme.test/setup" },
				new { type = "support", url = "https://docs.acme.test" }
			});

		await Create(fixture).Refresh();

		Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.linked").AdditionalLinks,
			Is.EqualTo(new[]
			{
				new StoreExtensionLink { Type = "documentation", Url = "https://docs.acme.test" },
				new StoreExtensionLink { Type = "custom", Url = "https://acme.test/setup", Label = "Setup Guide" }
			}));
	}

	[Test]
	public async Task Malformed_additional_links_never_cost_the_package_or_the_refresh()
	{
		var fixture = Registry();
		fixture.AddPackage("plugin", "com.acme.string-links", additionalLinks: "https://acme.test");
		fixture.AddPackage("plugin",
			"com.acme.odd-links",
			additionalLinks: new object?[] { null, 5, new { type = 7, url = new[] { 1 } } });

		await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.string-links").AdditionalLinks,
				Is.Empty);
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.odd-links").AdditionalLinks,
				Is.Empty);
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").AdditionalLinks,
				Is.Empty);
		});
	}

	[Test]
	public async Task Published_categories_reach_the_catalog_in_registry_order_with_their_names()
	{
		var fixture = Registry();
		fixture.Write("categories.json",
			new
			{
				version = 1,
				categories = new object[]
				{
					new
					{
						id = "streaming",
						names = new Dictionary<string, string> { ["en"] = "Streaming", ["cs"] = "Streamování" }
					},
					new { id = "music", names = new Dictionary<string, string> { ["en"] = "Music", ["de"] = "Musik" } }
				}
			});

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Categories.Select(category => category.Id),
				Is.EqualTo(new[] { "streaming", "music" }));
			Assert.That(_catalog.Snapshot.Categories[1].Names,
				Is.EquivalentTo(new Dictionary<string, string> { ["en"] = "Music", ["de"] = "Musik" }));
			Assert.That(_catalog.Snapshot.Categories[0].Names["cs"], Is.EqualTo("Streamování"));
		});
	}

	[Test]
	public async Task A_registry_without_categories_refreshes_and_has_no_categories()
	{
		var result = await Create(Registry()).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
			Assert.That(_catalog.Snapshot.Categories, Is.Empty);
		});
	}

	[Test]
	public async Task Malformed_categories_are_dropped_one_by_one_without_failing_the_refresh()
	{
		var fixture = Registry();
		fixture.Write("categories.json",
			new
			{
				version = 1,
				categories = new object[]
				{
					new { id = "Music", names = new Dictionary<string, object> { ["en"] = "Upper case id" } },
					new { id = "no-english", names = new Dictionary<string, object> { ["de"] = "Nur Deutsch" } },
					new { id = "numeric-name", names = new Dictionary<string, object> { ["en"] = 42 } },
					"not an object",
					new
					{
						id = "gaming",
						names = new Dictionary<string, object> { ["en"] = " Gaming ", ["deu"] = "Spiele", ["fr"] = 7 }
					},
					new { id = "gaming", names = new Dictionary<string, object> { ["en"] = "Duplicate" } },
					new { id = new string('a', 33), names = new Dictionary<string, object> { ["en"] = "Too long" } },
					new
					{
						id = "system",
						names = new Dictionary<string, object> { ["en"] = "System", ["de"] = new string('x', 65) }
					}
				}
			});

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Categories.Select(category => category.Id),
				Is.EqualTo(new[] { "gaming", "system" }));
			Assert.That(_catalog.Snapshot.Categories[0].Names,
				Is.EquivalentTo(new Dictionary<string, string> { ["en"] = "Gaming" }));
			Assert.That(_catalog.Snapshot.Categories[1].Names,
				Is.EquivalentTo(new Dictionary<string, string> { ["en"] = "System" }));
		});
	}

	[TestCase("{\"version\": 2, \"categories\": [{\"id\": \"music\", \"names\": {\"en\": \"Music\"}}]}")]
	[TestCase("{\"version\": \"one\", \"categories\": []}")]
	[TestCase("{ not json")]
	public async Task Categories_the_host_cannot_read_leave_the_catalog_without_categories(string document)
	{
		var fixture = Registry();
		fixture.WriteText("categories.json", document);

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
			Assert.That(_catalog.Snapshot.Categories, Is.Empty);
		});
	}

	[Test]
	public async Task Only_an_https_homepage_reaches_the_catalog()
	{
		var fixture = Registry();
		fixture.AddPackage("plugin", "com.acme.secure-home", homepage: "https://acme.example/plugin");
		fixture.AddPackage("plugin", "com.acme.plain-home", homepage: "http://acme.example/plugin");
		fixture.AddPackage("plugin", "com.acme.script-home", homepage: "javascript:alert(1)");
		fixture.AddPackage("icon-pack", "com.acme.pack-home", homepage: "https://acme.example/icons");

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.secure-home").Homepage,
				Is.EqualTo("https://acme.example/plugin"));
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.pack-home").Homepage,
				Is.EqualTo("https://acme.example/icons"));
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.plain-home").Homepage,
				Is.Null);
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.script-home").Homepage,
				Is.Null);
		});
	}

	[Test]
	public async Task A_published_featured_list_reaches_the_catalog_in_the_order_it_was_published()
	{
		var fixture = Registry();
		fixture.Featured =
		[
			new { kind = "icon-pack", id = "com.acme.material" },
			new { kind = "plugin", id = "com.acme.hue" }
		];

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Featured.Select(reference => (reference.Kind, reference.Id)),
				Is.EqualTo(new[]
				{
					(StoreExtensionKind.IconPack, "com.acme.material"),
					(StoreExtensionKind.Plugin, "com.acme.hue")
				}));
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
		});
	}

	[Test]
	public async Task Themes_reach_the_catalog_with_the_modes_the_host_knows_and_bad_modes_never_cost_the_refresh()
	{
		var fixture = Registry();
		fixture.AddPackage("theme", "com.acme.both", themeModes: new[] { "light", "dark", "sepia" });
		fixture.AddPackage("theme", "com.acme.dark", themeModes: new object[] { "dark", 5 });
		fixture.AddPackage("theme", "com.acme.malformed", themeModes: "dark");
		fixture.AddPackage("theme", "com.acme.silent");
		fixture.Featured = [new { kind = "theme", id = "com.acme.both" }];

		var result = await Create(fixture).Refresh();

		var themes = _catalog.Snapshot.Entries
			.Where(entry => entry.Kind == StoreExtensionKind.Theme)
			.ToDictionary(entry => entry.Id, entry => string.Join(",", entry.ThemeModes));
		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(themes["com.acme.both"], Is.EqualTo("dark,light"));
			Assert.That(themes["com.acme.dark"], Is.EqualTo("dark"));
			Assert.That(themes["com.acme.malformed"], Is.Empty);
			Assert.That(themes["com.acme.silent"], Is.Empty);
			Assert.That(_catalog.Snapshot.Featured.Single().Kind, Is.EqualTo(StoreExtensionKind.Theme));
		});
	}

	[Test]
	public async Task A_registry_that_publishes_no_featured_list_refreshes_and_features_nothing()
	{
		var result = await Create(Registry()).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
			Assert.That(_catalog.Snapshot.Featured, Is.Empty);
		});
	}

	// The two lists fail differently on purpose: an index entry the tree cannot describe means the
	// snapshot would be incomplete, while a curated pick that resolves to nothing costs a tile - and
	// refusing the refresh over one would also stop the removal and key-revocation news it carries.
	[Test]
	public async Task A_featured_pick_naming_no_package_still_refreshes_where_an_index_entry_would_not()
	{
		var featuresAGhost = Registry();
		featuresAGhost.Featured = [new { kind = "plugin", id = "com.acme.ghost" }];

		var featuredResult = await Create(featuresAGhost).Refresh();

		var listsAGhost = Registry(2);
		listsAGhost.PluginIds.Add("com.acme.ghost");

		var indexResult = await Create(listsAGhost).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(featuredResult.Success, Is.True);
			Assert.That(indexResult.Success, Is.False);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
		});
	}

	[Test]
	public async Task A_lower_sequence_is_refused_and_the_verified_catalog_is_kept()
	{
		var certificate = TestPki.IssueCertificate("service",
			_registryUsage);
		var refresher = Create(Registry(7, certificate));
		await refresher.Refresh();

		// Internally perfect, only older: nothing but the sequence check can reject this.
		var rolledBack = Registry(6, certificate);
		rolledBack.PluginIds.Clear();
		rolledBack.IconPackIds.Clear();
		rolledBack.ProfileTemplateIds.Clear();
		rolledBack.AddPackage("plugin", "com.acme.hue", "2.0.0");
		var rollbackRefresher = Create(rolledBack);

		var result = await rollbackRefresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.SequenceRollback));
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").LatestVersion,
				Is.EqualTo("2.1.0"));
			Assert.That(_state.Load(StoreRegistryFixture.BaseUrl)?.AcceptedSequence, Is.EqualTo(7));
		});
	}

	[Test]
	public async Task A_file_whose_bytes_do_not_match_the_declared_digest_is_refused()
	{
		var fixture = Registry();
		fixture.DeclaredDigestOverrides["index.json"] = new string('b', 64);

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.False);
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
		});
	}

	[Test]
	public async Task A_file_served_at_a_size_the_manifest_does_not_declare_is_refused()
	{
		var fixture = Registry();
		fixture.DeclaredSizeOverrides["index.json"] = 4;

		var result = await Create(fixture).Refresh();

		Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.SizeMismatch));
	}

	[Test]
	public async Task A_registry_file_the_manifest_does_not_list_is_refused()
	{
		var fixture = Registry();
		fixture.Unlisted.Add("security.json");

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.False);
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
		});
	}

	[Test]
	public async Task A_duplicated_manifest_entry_is_refused()
	{
		var fixture = Registry();
		fixture.DuplicateEntries.Add("index.json");

		var result = await Create(fixture).Refresh();

		Assert.That(result.Success, Is.False);
	}

	[Test]
	public async Task A_package_usage_certificate_cannot_sign_the_registry()
	{
		var packageCertificate = TestPki.IssueCertificate("creator",
			_packageUsage);

		var result = await Create(Registry(certificate: packageCertificate)).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.CertificateUntrusted));
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
		});
	}

	[Test]
	public async Task A_signing_key_the_cached_snapshot_revoked_cannot_publish_a_new_snapshot()
	{
		var retired = TestPki.IssueCertificate("service", _registryUsage);
		var revoking = Registry(1);
		revoking.RevokedKeyIds.Add(retired.CertificateId);
		await Create(revoking).Refresh();

		var result = await Create(Registry(2, retired)).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.SigningKeyRevoked));
			Assert.That(_catalog.Snapshot.Entries, Has.Count.EqualTo(3));
		});
	}

	[Test]
	public async Task A_failed_refresh_keeps_serving_the_last_verified_catalog_and_reports_the_failure()
	{
		var fixture = Registry();
		var refresher = Create(fixture);
		await refresher.Refresh();

		fixture.Offline = true;
		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.False);
			Assert.That(_catalog.Snapshot.Entries, Has.Count.EqualTo(3));
			Assert.That(refresher.Status.HasCatalog, Is.True);
			Assert.That(refresher.Status.LastError, Is.Not.Null);
			Assert.That(refresher.Status.Stale, Is.True);
		});
	}

	[Test]
	public async Task A_cached_tree_edited_on_disk_is_discarded_rather_than_trusted()
	{
		var refresher = Create(Registry());
		await refresher.Refresh();

		var indexPath = Path.Combine(_paths.StoreRegistryCurrentDirectory, "index.json");
		var original = await File.ReadAllTextAsync(indexPath);
		await File.WriteAllTextAsync(indexPath,
			original.Replace("\"com.acme.hue\"",
				"\"com.acme.hue\",\"com.evil.backdoor\"",
				StringComparison.Ordinal));

		var reloaded = Create(Registry());
		_catalog.Swap(StoreCatalogSnapshot.Empty);
		await reloaded.LoadCachedRegistry();

		Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Does.Not.Contain("com.evil.backdoor"));
	}

	[Test]
	public async Task An_older_but_validly_signed_tree_dropped_into_the_cache_is_refused_on_load()
	{
		var certificate = TestPki.IssueCertificate("service",
			_registryUsage);
		var refresher = Create(Registry(7, certificate));
		await refresher.Refresh();

		var older = Registry(6, certificate);
		older.PluginIds.Clear();
		older.IconPackIds.Clear();
		older.ProfileTemplateIds.Clear();
		older.AddPackage("plugin", "com.acme.hue", "2.0.0");
		await WriteTreeToCache(older);

		_catalog.Swap(StoreCatalogSnapshot.Empty);
		await Create(Registry(certificate: certificate)).LoadCachedRegistry();

		Assert.That(_catalog.Snapshot.Entries, Is.Empty);
	}

	[Test]
	public async Task A_snapshot_older_than_the_freshness_bound_is_reported_stale()
	{
		var refresher = Create(Registry(), TimeSpan.FromHours(1));
		await refresher.Refresh();

		_time.Now = _now.AddHours(2);

		Assert.Multiple(() =>
		{
			Assert.That(refresher.Status.HasCatalog, Is.True);
			Assert.That(refresher.Status.Stale, Is.True);
		});
	}

	[Test]
	public async Task Overlapping_refresh_requests_share_one_run_instead_of_refreshing_twice()
	{
		var fixture = Registry();
		fixture.ManifestHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var refresher = Create(fixture);

		var first = refresher.Refresh();
		await fixture.ManifestRequested.Task.WaitAsync(TimeSpan.FromSeconds(10));
		var second = refresher.Refresh(StoreRegistryRefreshTrigger.Scheduled);
		var statusWhileRunning = refresher.Status;
		var runWhileRunning = _tracker.Current!;
		fixture.ManifestHold.SetResult();
		var results = await Task.WhenAll(first, second);

		Assert.Multiple(() =>
		{
			Assert.That(fixture.ManifestRequests, Is.EqualTo(1));
			Assert.That(results.Select(result => result.Success), Is.All.True);
			Assert.That(statusWhileRunning.Refreshing, Is.True);
			Assert.That(runWhileRunning.State, Is.EqualTo(StoreRegistryRefreshRunState.Running));
			Assert.That(runWhileRunning.Trigger, Is.EqualTo(StoreRegistryRefreshTrigger.Manual));
			Assert.That(_tracker.Current!.Id, Is.EqualTo(runWhileRunning.Id));
			Assert.That(_tracker.Current.State, Is.EqualTo(StoreRegistryRefreshRunState.Succeeded));
			Assert.That(refresher.Status.Refreshing, Is.False);
		});
	}

	[Test]
	public async Task A_caller_that_stops_waiting_does_not_cancel_the_refresh_others_are_waiting_for()
	{
		var fixture = Registry();
		fixture.ManifestHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		using var refresher = Create(fixture);
		using var leaving = new CancellationTokenSource();

		var abandoned = refresher.Refresh(leaving.Token);
		await fixture.ManifestRequested.Task.WaitAsync(TimeSpan.FromSeconds(10));
		var waiting = refresher.Refresh();
		await leaving.CancelAsync();
		await Assert.CatchAsync<OperationCanceledException>(async () => await abandoned);
		fixture.ManifestHold.SetResult();
		var result = await waiting;

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
			Assert.That(_tracker.Current!.State, Is.EqualTo(StoreRegistryRefreshRunState.Succeeded));
		});
	}

	[Test]
	public async Task A_refresh_requested_after_the_previous_one_finished_fetches_the_registry_again()
	{
		var fixture = Registry();
		using var refresher = Create(fixture);

		await refresher.Refresh();
		var firstRun = _tracker.Current!;
		await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(fixture.ManifestRequests, Is.EqualTo(2));
			Assert.That(_tracker.Current!.Id, Is.Not.EqualTo(firstRun.Id));
		});
	}

	[Test]
	public async Task A_refresh_log_names_each_step_a_new_snapshot_goes_through_and_an_unchanged_one_skips()
	{
		using var refresher = Create(Registry());

		await refresher.Refresh();
		var applied = _tracker.Current!;
		await refresher.Refresh();
		var unchanged = _tracker.Current!;

		Assert.Multiple(() =>
		{
			Assert.That(applied.State, Is.EqualTo(StoreRegistryRefreshRunState.Succeeded));
			Assert.That(applied.Entries.Select(entry => entry.Step),
				Is.EqualTo(new[]
				{
					StoreRegistryRefreshStep.Started,
					StoreRegistryRefreshStep.FetchingManifest,
					StoreRegistryRefreshStep.DownloadingFiles,
					StoreRegistryRefreshStep.Verifying,
					StoreRegistryRefreshStep.ReadingCatalog,
					StoreRegistryRefreshStep.Applied
				}));
			Assert.That(applied.FilesTotal, Is.GreaterThan(0));
			Assert.That(applied.FilesCompleted, Is.EqualTo(applied.FilesTotal));
			Assert.That(unchanged.State, Is.EqualTo(StoreRegistryRefreshRunState.Succeeded));
			Assert.That(unchanged.Entries.Select(entry => entry.Step),
				Is.EqualTo(new[]
				{
					StoreRegistryRefreshStep.Started,
					StoreRegistryRefreshStep.FetchingManifest,
					StoreRegistryRefreshStep.UpToDate
				}));
		});
	}

	[Test]
	public async Task A_failed_refresh_ends_its_run_with_the_reason_and_the_status_every_session_should_show()
	{
		var fixture = Registry();
		using var refresher = Create(fixture);
		await refresher.Refresh();

		fixture.Offline = true;
		await refresher.Refresh();
		var run = _tracker.Current!;

		Assert.Multiple(() =>
		{
			Assert.That(run.State, Is.EqualTo(StoreRegistryRefreshRunState.Failed));
			Assert.That(run.Entries[^1].Step, Is.EqualTo(StoreRegistryRefreshStep.Failed));
			Assert.That(run.Entries[^1].Error, Is.EqualTo(RegistryRefreshError.NetworkFailure));
			Assert.That(run.Status!.LastError, Is.EqualTo(RegistryRefreshError.NetworkFailure));
			Assert.That(run.Status.Stale, Is.True);
			Assert.That(run.Status.Refreshing, Is.False);
		});
	}

	[Test]
	public async Task Shutting_down_during_a_refresh_ends_the_run_as_cancelled()
	{
		var fixture = Registry();
		fixture.ManifestHold = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
		var refresher = Create(fixture);

		var pending = refresher.Refresh();
		await fixture.ManifestRequested.Task.WaitAsync(TimeSpan.FromSeconds(10));

		Assert.DoesNotThrow(refresher.Dispose);
		await Assert.CatchAsync<OperationCanceledException>(async () => await pending);
		Assert.Multiple(() =>
		{
			Assert.That(_tracker.Current!.State, Is.EqualTo(StoreRegistryRefreshRunState.Cancelled));
			Assert.That(_tracker.Current.Entries[^1].Step, Is.EqualTo(StoreRegistryRefreshStep.Cancelled));
		});
	}

	[Test]
	public async Task A_manifest_ahead_of_the_archive_applies_what_the_archive_holds_and_waits_for_nothing()
	{
		var (older, newer) = Generations();
		var refresher = Create(older, retryDelays: _productionDelays);
		await refresher.Refresh();
		var armed = _time.ScheduledCount;
		older.ServeOverride = relative => relative == "registry-manifest.json"
			? StoreRegistryFixture.Serve(newer.BuiltTree, relative)
			: null;

		var lagging = await refresher.Refresh().WaitAsync(TimeSpan.FromSeconds(10));
		var stillOlder = _state.Load(StoreRegistryFixture.BaseUrl)?.AcceptedSequence;
		older.ServeOverride = relative => StoreRegistryFixture.Serve(newer.BuiltTree, relative);
		var caughtUp = await refresher.Refresh().WaitAsync(TimeSpan.FromSeconds(10));

		Assert.Multiple(() =>
		{
			Assert.That(lagging.Success, Is.True, lagging.ErrorMessage);
			Assert.That(stillOlder, Is.EqualTo(1));
			Assert.That(_time.ScheduledCount, Is.EqualTo(armed));
			Assert.That(caughtUp.Success, Is.True, caughtUp.ErrorMessage);
			Assert.That(_state.Load(StoreRegistryFixture.BaseUrl)?.AcceptedSequence, Is.EqualTo(2));
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History[0].Changelog,
				Is.EqualTo(ChangedChangelog));
		});
	}

	[TestCase(ChangedFile, RegistryRefreshError.SizeMismatch)]
	[TestCase(DeletedFile, RegistryRefreshError.Malformed)]
	public async Task An_archive_that_disagrees_with_its_own_manifest_fails_at_once_without_waiting(
		string path,
		RegistryRefreshError expected)
	{
		var (older, newer) = Generations();
		older.Build();
		var tree = new Dictionary<string, byte[]>(older.BuiltTree, StringComparer.Ordinal);
		if (newer.BuiltTree.TryGetValue(path, out var replacement))
		{
			tree[path] = replacement;
		}
		else
		{
			tree.Remove(path);
		}

		older.ServeOverride = relative => relative == StoreRegistryFixture.ArchivePath
			? StoreRegistryFixture.Serve(tree, relative)
			: null;
		var refresher = Create(older, retryDelays: _productionDelays);
		var armed = _time.ScheduledCount;

		var result = await refresher.Refresh().WaitAsync(TimeSpan.FromSeconds(10));

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(expected));
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
			Assert.That(_state.Load(StoreRegistryFixture.BaseUrl), Is.Null);
			Assert.That(_time.ScheduledCount, Is.EqualTo(armed));
		});
	}

	[Test]
	public async Task An_older_snapshot_served_after_a_newer_one_was_accepted_is_waited_out_but_never_accepted()
	{
		var (older, newer) = Generations();
		older.Build();
		var refresher = Create(newer, retryDelays: _productionDelays);
		await refresher.Refresh();
		newer.ServeOverride = relative => StoreRegistryFixture.Serve(older.BuiltTree, relative);

		var result = await RefreshThroughWaits(refresher);

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.SequenceRollback));
			Assert.That(_state.Load(StoreRegistryFixture.BaseUrl)?.AcceptedSequence, Is.EqualTo(2));
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History[0].Changelog,
				Is.EqualTo(ChangedChangelog));
		});
	}

	[Test]
	public async Task A_failure_no_registry_update_can_cause_is_reported_at_once_without_waiting()
	{
		var certificate = TestPki.IssueCertificate("service", _packageUsage);
		var refresher = Create(Registry(certificate: certificate), retryDelays: _productionDelays);
		var armed = _time.ScheduledCount;

		var result = await refresher.Refresh().WaitAsync(TimeSpan.FromSeconds(10));

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.CertificateUntrusted));
			Assert.That(_time.ScheduledCount, Is.EqualTo(armed));
			Assert.That(_tracker.Current!.Entries.Select(entry => entry.Step),
				Does.Not.Contain(StoreRegistryRefreshStep.WaitingForRegistryUpdate));
		});
	}

	[Test]
	public async Task
		Shutting_down_while_waiting_for_a_registry_update_ends_the_run_as_cancelled_and_announces_nothing()
	{
		var (older, newer) = Generations();
		older.Build();
		var refresher = Create(newer, retryDelays: _productionDelays);
		await refresher.Refresh();
		var announced = _mediator.Published.Count;
		newer.ServeOverride = relative => StoreRegistryFixture.Serve(older.BuiltTree, relative);

		var armed = _time.ScheduledCount;
		var pending = refresher.Refresh();
		await _time.WaitForScheduleAsync(armed).WaitAsync(TimeSpan.FromSeconds(10));

		Assert.DoesNotThrow(refresher.Dispose);
		await Assert.CatchAsync<OperationCanceledException>(async () => await pending);
		Assert.Multiple(() =>
		{
			Assert.That(_tracker.Current!.State, Is.EqualTo(StoreRegistryRefreshRunState.Cancelled));
			Assert.That(_mediator.Published, Has.Count.EqualTo(announced));
		});
	}

	[Test]
	public async Task A_refresh_whose_caller_stopped_waiting_still_announces_its_outcome_once()
	{
		var (older, newer) = Generations();
		older.Build();
		var refresher = Create(newer, retryDelays: _productionDelays);
		await refresher.Refresh();
		var before = _mediator.Published.Count;
		var switched = false;
		newer.ServeOverride = relative => switched ? null : StoreRegistryFixture.Serve(older.BuiltTree, relative);
		using var leaving = new CancellationTokenSource();

		var armed = _time.ScheduledCount;
		var abandoned = refresher.Refresh(leaving.Token);
		await _time.WaitForScheduleAsync(armed).WaitAsync(TimeSpan.FromSeconds(10));
		await leaving.CancelAsync();
		await Assert.CatchAsync<OperationCanceledException>(async () => await abandoned);
		switched = true;
		_time.Advance(TimeSpan.FromSeconds(30));
		await Eventually(() => _mediator.Published.Count > before);

		var announced = _mediator.Published.Skip(before).OfType<StoreRegistryRefreshedNotification>().Single();
		Assert.Multiple(() =>
		{
			Assert.That(announced.Status.Sequence, Is.EqualTo(2));
			Assert.That(announced.Status.LastError, Is.Null);
			Assert.That(_mediator.Published, Has.Count.EqualTo(before + 1));
		});
	}

	[Test]
	public async Task A_failed_refresh_is_announced_once_with_the_failure_it_ended_with()
	{
		var fixture = Registry();
		fixture.Offline = true;

		await Create(fixture).Refresh();

		var announced = _mediator.Published.OfType<StoreRegistryRefreshedNotification>().Single();
		Assert.That(announced.Status.LastError, Is.EqualTo(RegistryRefreshError.NetworkFailure));
	}

	[Test]
	public async Task A_listener_that_throws_does_not_turn_an_applied_refresh_into_a_failure()
	{
		var refresher = Create(Registry(), mediator: new ThrowingPublishMediator());

		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True);
			Assert.That(_tracker.Current!.State, Is.EqualTo(StoreRegistryRefreshRunState.Succeeded));
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
		});
	}

	[Test]
	public async Task A_changed_registry_is_fetched_as_one_archive_without_requesting_any_file_on_its_own()
	{
		var fixture = Registry();
		using var refresher = Create(fixture);

		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
			Assert.That(fixture.Requested,
				Is.EqualTo(new[] { "registry-manifest.json", StoreRegistryFixture.ArchivePath }));
		});
	}

	[Test]
	public async Task An_unchanged_registry_is_confirmed_from_its_manifest_without_downloading_the_archive()
	{
		var fixture = Registry();
		using var refresher = Create(fixture);
		await refresher.Refresh();

		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(_tracker.Current!.Entries[^1].Step, Is.EqualTo(StoreRegistryRefreshStep.UpToDate));
			Assert.That(fixture.Requested.Count(path => path == StoreRegistryFixture.ArchivePath), Is.EqualTo(1));
		});
	}

	[Test]
	public async Task An_archive_entry_the_manifest_does_not_declare_never_reaches_the_cached_registry()
	{
		var fixture = Registry();
		fixture.Build();
		var tree = new Dictionary<string, byte[]>(fixture.BuiltTree, StringComparer.Ordinal)
		{
			["scripts/publish.sh"] = "echo not registry data"u8.ToArray()
		};
		fixture.ServeOverride = relative => relative == StoreRegistryFixture.ArchivePath
			? StoreRegistryFixture.Serve(tree, relative)
			: null;
		using var refresher = Create(fixture);

		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(File.Exists(Path.Combine(_paths.StoreRegistryCurrentDirectory, "scripts", "publish.sh")),
				Is.False);
		});
	}

	[TestCase("outside-root", TestName = "An_archive_entry_outside_the_archive_root_folder_is_refused")]
	[TestCase("duplicate", TestName = "An_archive_that_holds_a_registry_file_twice_is_refused")]
	[TestCase("not-a-zip", TestName = "A_download_that_is_not_a_zip_archive_is_refused")]
	public async Task An_archive_that_is_not_one_unambiguous_registry_tree_is_refused(string defect)
	{
		var fixture = Registry();
		fixture.Build();
		var archive = defect switch
		{
			"outside-root" => ZipWith(fixture.BuiltTree, ("Other-main/index.json", fixture.BuiltTree["index.json"])),
			"duplicate" => ZipWith(fixture.BuiltTree, ("Registry-main/index.json", fixture.BuiltTree["index.json"])),
			_ => "not a zip archive"u8.ToArray()
		};
		fixture.ServeOverride = relative => relative == StoreRegistryFixture.ArchivePath
			? new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent(archive) }
			: null;
		using var refresher = Create(fixture);

		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.Malformed));
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
		});
	}

	[Test]
	public async Task An_archive_above_the_download_budget_is_refused_before_anything_is_extracted()
	{
		using var refresher = Create(Registry(), maxArchiveBytes: 512);

		var result = await refresher.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.BudgetExceeded));
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
			Assert.That(Directory.Exists(_paths.StoreRegistryCurrentDirectory), Is.False);
		});
	}

	[Test]
	public async Task A_forced_refresh_of_an_unchanged_registry_replaces_the_cached_registry_with_a_fresh_download()
	{
		var fixture = Registry();
		using var refresher = Create(fixture);
		await refresher.Refresh();
		var leftover = Path.Combine(_paths.StoreRegistryCurrentDirectory, "leftover.json");
		await File.WriteAllTextAsync(leftover, "{}");

		var result = await refresher.Refresh(StoreRegistryRefreshTrigger.Manual, true);

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(_tracker.Current!.Entries.Select(entry => entry.Step),
				Does.Contain(StoreRegistryRefreshStep.Applied).And.Not.Contain(StoreRegistryRefreshStep.UpToDate));
			Assert.That(fixture.Requested.Count(path => path == StoreRegistryFixture.ArchivePath), Is.EqualTo(2));
			Assert.That(File.Exists(leftover), Is.False);
			Assert.That(_state.Load(StoreRegistryFixture.BaseUrl)?.AcceptedSequence, Is.EqualTo(1));
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
		});
	}

	[Test]
	public async Task A_forced_refresh_never_accepts_an_older_archive_and_keeps_the_verified_catalog()
	{
		var (older, newer) = Generations();
		older.Build();
		using var refresher = Create(newer);
		await refresher.Refresh();
		newer.ServeOverride = relative => relative == StoreRegistryFixture.ArchivePath
			? StoreRegistryFixture.Serve(older.BuiltTree, relative)
			: null;

		var result = await refresher.Refresh(StoreRegistryRefreshTrigger.Manual, true);

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.SequenceRollback));
			Assert.That(_state.Load(StoreRegistryFixture.BaseUrl)?.AcceptedSequence, Is.EqualTo(2));
			Assert.That(_catalog.Snapshot.Entries.Single(entry => entry.Id == "com.acme.hue").History[0].Changelog,
				Is.EqualTo(ChangedChangelog));
		});
	}

	[Test]
	public async Task A_cache_discarded_at_startup_is_downloaded_again_although_the_registry_did_not_change()
	{
		var fixture = Registry();
		await Create(fixture).Refresh();
		var indexPath = Path.Combine(_paths.StoreRegistryCurrentDirectory, "index.json");
		await File.AppendAllTextAsync(indexPath, " ");
		var restarted = Create(fixture);
		_catalog.Swap(StoreCatalogSnapshot.Empty);
		await restarted.LoadCachedRegistry();

		var result = await restarted.Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(_tracker.Current!.Entries[^1].Step, Is.EqualTo(StoreRegistryRefreshStep.Applied));
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
		});
	}

	private const string ChangedFile = "plugins/com.acme.hue/versions/2.1.0/changelog.md";
	private const string ChangedChangelog = "# 2.1.0 with notes that grew in the update";
	private const string DeletedFile = "plugins/com.acme.hue/versions/2.0.0/changelog.md";

	private static readonly TimeSpan[] _productionDelays = [.. StoreRegistryOptions.Default.UpdateRaceRetryDelays];

	private static (StoreRegistryFixture Older, StoreRegistryFixture Newer) Generations()
	{
		var certificate = TestPki.IssueCertificate("service", _registryUsage);
		var older = Registry(1, certificate);
		older.AddVersion("plugins", "com.acme.hue", "2.0.0");
		var newer = Registry(2, certificate);
		newer.WriteText(ChangedFile, ChangedChangelog);
		newer.Build();
		return (older, newer);
	}

	private async Task<MacroDeckHost.Domain.Common.Result<RegistryRefreshError>> RefreshThroughWaits(
		StoreRegistryRefresher refresher)
	{
		var armed = _time.ScheduledCount;
		var pending = refresher.Refresh();
		foreach (var delay in _productionDelays)
		{
			await _time.WaitForScheduleAsync(armed).WaitAsync(TimeSpan.FromSeconds(10));
			armed = _time.ScheduledCount;
			_time.Advance(delay);
		}

		return await pending.WaitAsync(TimeSpan.FromSeconds(10));
	}

	private static byte[] ZipWith(IReadOnlyDictionary<string, byte[]> tree, params (string Name, byte[] Body)[] extra)
	{
		using var buffer = new MemoryStream();
		using (var zip = new ZipArchive(buffer, ZipArchiveMode.Create, true))
		{
			foreach (var (name, body) in tree.Select(file => ($"Registry-main/{file.Key}", file.Value)).Concat(extra))
			{
				using var stream = zip.CreateEntry(name).Open();
				stream.Write(body);
			}
		}

		return buffer.ToArray();
	}

	private static async Task Eventually(Func<bool> condition)
	{
		var deadline = DateTime.UtcNow.AddSeconds(10);
		while (!condition())
		{
			if (DateTime.UtcNow > deadline)
			{
				Assert.Fail("The condition did not become true within 10 seconds.");
			}

			await Task.Delay(10);
		}
	}

	private sealed class ThrowingPublishMediator : Mediator.IMediator
	{
		public ValueTask Publish<TNotification>(
			TNotification notification,
			CancellationToken cancellationToken = default)
			where TNotification : Mediator.INotification
		{
			throw new InvalidOperationException("listener failed");
		}

		public ValueTask Publish(object notification, CancellationToken cancellationToken = default)
		{
			throw new InvalidOperationException("listener failed");
		}

		public ValueTask<TResponse> Send<TResponse>(
			Mediator.IRequest<TResponse> request,
			CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public ValueTask<TResponse> Send<TResponse>(
			Mediator.ICommand<TResponse> command,
			CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public ValueTask<TResponse> Send<TResponse>(
			Mediator.IQuery<TResponse> query,
			CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public ValueTask<object?> Send(object message, CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
			Mediator.IStreamRequest<TResponse> request,
			CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
			Mediator.IStreamCommand<TResponse> command,
			CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public IAsyncEnumerable<TResponse> CreateStream<TResponse>(
			Mediator.IStreamQuery<TResponse> query,
			CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}

		public IAsyncEnumerable<object?> CreateStream(object request, CancellationToken cancellationToken = default)
		{
			throw new NotSupportedException();
		}
	}

	private async Task WriteTreeToCache(StoreRegistryFixture fixture)
	{
		var factory = fixture.Build();
		using var client = factory.CreateClient("test");
		var root = _paths.StoreRegistryCurrentDirectory;
		if (Directory.Exists(root))
		{
			Directory.Delete(root, true);
		}

		Directory.CreateDirectory(root);
		var paths = fixture.Served.Keys
			.Concat(["registry-manifest.json", "registry-signature.json"])
			.Distinct(StringComparer.Ordinal);

		foreach (var relative in paths)
		{
			var response = await client.GetAsync(new Uri(new Uri(StoreRegistryFixture.BaseUrl), relative));
			if (!response.IsSuccessStatusCode)
			{
				continue;
			}

			var destination = Path.Combine([root, .. relative.Split('/')]);
			Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
			await File.WriteAllBytesAsync(destination, await response.Content.ReadAsByteArrayAsync());
		}
	}

	[Test]
	public async Task A_registry_signed_through_an_issuer_certificate_is_accepted()
	{
		var result = await Create(Registry(issuer: TestPki.IssueIssuer())).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Success, Is.True, result.ErrorMessage);
			Assert.That(_catalog.Snapshot.Entries.Select(entry => entry.Id), Is.EquivalentTo(_seededIds));
		});
	}

	[Test]
	public async Task A_registry_whose_issuer_certificate_is_not_published_is_refused()
	{
		var fixture = Registry(issuer: TestPki.IssueIssuer());
		fixture.Unlisted.Add($"certificates/{fixture.Issuer!.CertificateId}.json");

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.CertificateUntrusted));
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
		});
	}

	[Test]
	public async Task A_registry_certificate_from_an_issuer_the_root_did_not_sign_is_refused()
	{
		var result = await Create(Registry(issuer: TestPki.IssueIssuer(signingRoot: TestPki.OtherRoot))).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.CertificateUntrusted));
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
		});
	}

	[Test]
	public async Task A_registry_signed_under_a_revoked_issuer_is_refused()
	{
		var fixture = Registry(issuer: TestPki.IssueIssuer());
		fixture.RevokedKeyIds.Add(fixture.Issuer!.CertificateId);

		var result = await Create(fixture).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.SigningKeyRevoked));
			Assert.That(_catalog.Snapshot.Entries, Is.Empty);
		});
	}

	[Test]
	public async Task An_issuer_the_cached_snapshot_revoked_cannot_vouch_for_a_new_snapshot()
	{
		var issuer = TestPki.IssueIssuer();
		var revoking = Registry(1);
		revoking.RevokedKeyIds.Add(issuer.CertificateId);
		await Create(revoking).Refresh();

		var result = await Create(Registry(2, issuer: issuer)).Refresh();

		Assert.Multiple(() =>
		{
			Assert.That(result.Error, Is.EqualTo(RegistryRefreshError.SigningKeyRevoked));
			Assert.That(_catalog.Snapshot.Sequence, Is.EqualTo(1));
		});
	}

	[Test]
	public async Task Revoked_package_signers_are_published_to_the_catalog()
	{
		var fixture = Registry();
		fixture.RevokedKeyIds.Add("cert_0123456789abcdef0123456789abcdef");

		await Create(fixture).Refresh();

		Assert.That(_catalog.Snapshot.RevokedKeyIds, Does.Contain("cert_0123456789abcdef0123456789abcdef"));
	}

}
