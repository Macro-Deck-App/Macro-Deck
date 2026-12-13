using System.Collections.Concurrent;
using MacroDeckHost.Application.Deck;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Domain.Entities;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Tests.UnitTests.Deck;

[TestFixture]
public class RecentApplicationsTrackerTests
{
	private MemoryPreferences _preferences = null!;
	private ServiceProvider _services = null!;

	[SetUp]
	public void SetUp()
	{
		_preferences = new MemoryPreferences();
		_services = new ServiceCollection()
			.AddScoped<IAppPreferenceRepository>(_ => _preferences)
			.BuildServiceProvider();
	}

	[TearDown]
	public void TearDown()
	{
		_services.Dispose();
	}

	[Test]
	public async Task The_most_recently_focused_app_comes_first_and_each_app_appears_once()
	{
		using var tracker = CreateTracker();

		await tracker.RecordAsync(Focus("obs64"));
		await tracker.RecordAsync(Focus("steam"));
		await tracker.RecordAsync(Focus("obs64"));

		var recent = await tracker.GetAsync();

		Assert.That(recent.Select(app => app.ProcessName), Is.EqualTo(new[] { "obs64", "steam" }));
	}

	[Test]
	public async Task The_list_keeps_only_the_newest_apps_up_to_its_capacity()
	{
		using var tracker = CreateTracker();

		for (var index = 0; index < RecentApplicationsTracker.Capacity + 5; index++)
		{
			await tracker.RecordAsync(Focus($"app{index}"));
		}

		var recent = await tracker.GetAsync();

		Assert.Multiple(() =>
		{
			Assert.That(recent, Has.Count.EqualTo(RecentApplicationsTracker.Capacity));
			Assert.That(recent[0].ProcessName, Is.EqualTo($"app{RecentApplicationsTracker.Capacity + 4}"));
		});
	}

	[Test]
	public async Task The_list_survives_a_restart()
	{
		using (var first = CreateTracker())
		{
			await first.RecordAsync(Focus("obs64"));
			await first.RecordAsync(Focus("steam"));
		}

		using var restarted = CreateTracker();
		var recent = await restarted.GetAsync();

		Assert.That(recent.Select(app => app.ProcessName), Is.EquivalentTo(new[] { "obs64", "steam" }));
	}

	[Test]
	public async Task Switching_between_apps_already_on_the_list_does_not_write_it_again()
	{
		using var tracker = CreateTracker();
		await tracker.RecordAsync(Focus("obs64"));
		await tracker.RecordAsync(Focus("steam"));
		var writes = _preferences.Writes;

		await tracker.RecordAsync(Focus("obs64"));
		await tracker.RecordAsync(Focus("steam"));

		Assert.That(_preferences.Writes, Is.EqualTo(writes));
	}

	[Test]
	public async Task A_focus_without_any_identity_is_not_recorded()
	{
		using var tracker = CreateTracker();

		await tracker.RecordAsync(new FocusedApplication(1, null, null, null));

		Assert.That(await tracker.GetAsync(), Is.Empty);
	}

	private RecentApplicationsTracker CreateTracker()
	{
		return new RecentApplicationsTracker(_services.GetRequiredService<IServiceScopeFactory>(), Log.Logger);
	}

	private static FocusedApplication Focus(string name)
	{
		return new FocusedApplication(name.GetHashCode(), $"/apps/{name}", name, null);
	}

	private sealed class MemoryPreferences : IAppPreferenceRepository
	{
		private readonly ConcurrentDictionary<string, string> _values = new();

		public int Writes { get; private set; }

		public Task<AppPreferenceEntity?> GetByKey(string key)
		{
			return Task.FromResult(_values.TryGetValue(key, out var value)
				? new AppPreferenceEntity { Key = key, Value = value }
				: null);
		}

		public Task SetValue(string key, string value)
		{
			Writes++;
			_values[key] = value;
			return Task.CompletedTask;
		}
	}
}
