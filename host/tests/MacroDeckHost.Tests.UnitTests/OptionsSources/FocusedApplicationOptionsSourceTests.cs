using MacroDeck.Sdk.Actions;
using MacroDeckHost.Application.Deck;
using MacroDeckHost.Domain.Entities;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Infrastructure.OptionsSources;
using MacroDeckHost.Platform.Applications;
using MacroDeckHost.Tests.UnitTests.System;
using MacroDeckHost.Tests.UnitTests.TestSupport;

namespace MacroDeckHost.Tests.UnitTests.OptionsSources;

[TestFixture]
public class FocusedApplicationOptionsSourceTests
{
	private SystemIntegrationApplicationTests.FakeProcessSnapshots _processes = null!;
	private StubRunningApplications _running = null!;
	private FakeRecentApplicationsTracker _recent = null!;
	private FakeFolderCache _folders = null!;

	[SetUp]
	public void SetUp()
	{
		_processes = new SystemIntegrationApplicationTests.FakeProcessSnapshots();
		_processes.Running.Add(new RunningProcess(10, "obs64", @"C:\Program Files\obs-studio\bin\64bit\obs64.exe"));
		_processes.Running.Add(new RunningProcess(11, "steam", null));
		_running = new StubRunningApplications();
		_running.Applications.Add(new RunningApplication("com.obsproject.obs-studio",
			ApplicationIdentityKind.BundleId,
			"OBS Studio"));
		_recent = new FakeRecentApplicationsTracker();
		_recent.Recent.Add(new RecentApplication("Discord",
			"/Applications/Discord.app/Contents/MacOS/Discord",
			"com.hnc.Discord"));
		_folders = new FakeFolderCache();
		var folder = new FolderEntity { Id = Guid.NewGuid(), Name = "games", Order = 1 };
		folder.FocusRules.Add(new FolderFocusRule
		{
			ApplicationIdentity = "eldenring", IdentityKind = ApplicationIdentityKind.ProcessName
		});
		folder.FocusRules.Add(new FolderFocusRule
		{
			ApplicationIdentity = @"D:\Games\game.exe", IdentityKind = ApplicationIdentityKind.ExecutablePath
		});
		_folders.AddFolder(folder);
	}

	[Test]
	public async Task Names_offer_running_recent_and_folder_rule_apps_as_process_names()
	{
		var values = await ValuesOf(ApplicationIdentityKind.ProcessName, null);

		Assert.That(values, Is.EquivalentTo(new[] { "obs64", "steam", "Discord", "eldenring" }));
	}

	[Test]
	public async Task Paths_offer_only_executable_paths_and_skip_processes_without_one()
	{
		var values = await ValuesOf(ApplicationIdentityKind.ExecutablePath, null);

		Assert.That(values,
			Is.EquivalentTo(new[]
			{
				@"C:\Program Files\obs-studio\bin\64bit\obs64.exe",
				"/Applications/Discord.app/Contents/MacOS/Discord",
				@"D:\Games\game.exe"
			}));
	}

	[Test]
	public async Task Bundle_ids_come_from_the_running_application_catalog_with_its_label()
	{
		var source = Create(ApplicationIdentityKind.BundleId);

		var result = await source.GetOptionsAsync(null, CancellationToken.None);

		Assert.Multiple(() =>
		{
			Assert.That(result.Options.Select(option => option.Value),
				Is.EquivalentTo(new[] { "com.obsproject.obs-studio", "com.hnc.Discord" }));
			Assert.That(result.Options.Single(option => option.Value == "com.obsproject.obs-studio").Label.Literal,
				Does.Contain("OBS Studio"));
			Assert.That(result.AllowsCustomValue, Is.True);
		});
	}

	[Test]
	public async Task A_filter_keeps_matches_and_an_app_seen_twice_is_offered_once()
	{
		_recent.Recent.Add(new RecentApplication("OBS64", null, null));

		var values = await ValuesOf(ApplicationIdentityKind.ProcessName, "obs");

		Assert.That(values, Has.Count.EqualTo(1));
	}

	[Test]
	public async Task A_folder_rule_typed_in_other_casing_never_replaces_the_casing_of_a_running_app()
	{
		var folder = new FolderEntity { Id = Guid.NewGuid(), Name = "streaming", Order = 2 };
		folder.FocusRules.Add(new FolderFocusRule
		{
			ApplicationIdentity = "OBS64", IdentityKind = ApplicationIdentityKind.ProcessName
		});
		_folders.AddFolder(folder);

		var values = await ValuesOf(ApplicationIdentityKind.ProcessName, "obs");
		string[] expected = ["obs64"];

		Assert.That(values, Is.EqualTo(expected));
	}

	[Test]
	public void Each_kind_answers_under_the_id_the_system_integration_declares()
	{
		Assert.Multiple(() =>
		{
			Assert.That(Create(ApplicationIdentityKind.ProcessName).Id,
				Is.EqualTo(HostOptionsSources.ApplicationNames));
			Assert.That(Create(ApplicationIdentityKind.ExecutablePath).Id,
				Is.EqualTo(HostOptionsSources.ApplicationPaths));
			Assert.That(Create(ApplicationIdentityKind.BundleId).Id,
				Is.EqualTo(HostOptionsSources.ApplicationBundleIds));
		});
	}

	private async Task<List<string>> ValuesOf(ApplicationIdentityKind kind, string? filter)
	{
		var result = await Create(kind).GetOptionsAsync(filter, CancellationToken.None);
		return [.. result.Options.Select(option => option.Value)];
	}

	private FocusedApplicationOptionsSource Create(ApplicationIdentityKind kind)
	{
		return new FocusedApplicationOptionsSource(kind, _processes, _running, _recent, _folders);
	}

	private sealed class StubRunningApplications : IRunningApplicationCatalog
	{
		public List<RunningApplication> Applications { get; } = [];

		public Task<IReadOnlyList<RunningApplication>> GetAsync(string? filter, CancellationToken cancellationToken)
		{
			return Task.FromResult<IReadOnlyList<RunningApplication>>([.. Applications]);
		}
	}
}
