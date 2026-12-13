using System.Text.Json;
using MacroDeckHost.Application.Persistence.Repositories;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Application.Deck;

public sealed record RecentApplication(string? ProcessName, string? ExecutablePath, string? BundleId);

public interface IRecentApplicationsTracker
{
	Task RecordAsync(FocusedApplication application, CancellationToken cancellationToken = default);

	Task<IReadOnlyList<RecentApplication>> GetAsync(CancellationToken cancellationToken = default);
}

public sealed class RecentApplicationsTracker : IRecentApplicationsTracker, IDisposable
{
	public const string PreferenceKey = "focus.recent-applications";

	public const int Capacity = 20;

	private readonly IServiceScopeFactory _scopeFactory;
	private readonly ILogger _logger;
	private readonly SemaphoreSlim _gate = new(1, 1);

	private List<RecentApplication>? _recent;

	public RecentApplicationsTracker(IServiceScopeFactory scopeFactory, ILogger logger)
	{
		_scopeFactory = scopeFactory;
		_logger = logger.ForContext<RecentApplicationsTracker>();
	}

	public async Task RecordAsync(FocusedApplication application, CancellationToken cancellationToken = default)
	{
		if (string.IsNullOrEmpty(application.ProcessName)
			&& string.IsNullOrEmpty(application.ExecutablePath)
			&& string.IsNullOrEmpty(application.BundleId))
		{
			return;
		}

		var entry = new RecentApplication(application.ProcessName, application.ExecutablePath, application.BundleId);

		await _gate.WaitAsync(cancellationToken);
		try
		{
			var recent = await LoadAsync();
			var index = recent.FindIndex(existing => SameApplication(existing, entry));
			if (index == 0)
			{
				return;
			}

			var membershipChanged = index < 0 || recent[index] != entry;
			if (index > 0)
			{
				recent.RemoveAt(index);
			}

			recent.Insert(0, entry);
			if (recent.Count > Capacity)
			{
				recent.RemoveRange(Capacity, recent.Count - Capacity);
			}

			if (membershipChanged)
			{
				await SaveAsync(recent);
			}
		}
		finally
		{
			_gate.Release();
		}
	}

	public async Task<IReadOnlyList<RecentApplication>> GetAsync(CancellationToken cancellationToken = default)
	{
		await _gate.WaitAsync(cancellationToken);
		try
		{
			return [.. await LoadAsync()];
		}
		finally
		{
			_gate.Release();
		}
	}

	public void Dispose()
	{
		_gate.Dispose();
	}

	private static bool SameApplication(RecentApplication left, RecentApplication right)
	{
		return string.Equals(left.ExecutablePath ?? left.BundleId ?? left.ProcessName,
			right.ExecutablePath ?? right.BundleId ?? right.ProcessName,
			StringComparison.OrdinalIgnoreCase);
	}

	private async Task<List<RecentApplication>> LoadAsync()
	{
		if (_recent is not null)
		{
			return _recent;
		}

		try
		{
			using var scope = _scopeFactory.CreateScope();
			var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
			var stored = await preferences.GetByKey(PreferenceKey);
			_recent = string.IsNullOrWhiteSpace(stored?.Value)
				? []
				: JsonSerializer.Deserialize<List<RecentApplication>>(stored.Value) ?? [];
		}
		catch (JsonException ex)
		{
			_logger.Warning(ex, "Could not read the recently focused applications; starting a new list");
			_recent = [];
		}

		return _recent;
	}

	private async Task SaveAsync(List<RecentApplication> recent)
	{
		try
		{
			using var scope = _scopeFactory.CreateScope();
			var preferences = scope.ServiceProvider.GetRequiredService<IAppPreferenceRepository>();
			await preferences.SetValue(PreferenceKey, JsonSerializer.Serialize(recent));
		}
		catch (Exception ex) when (ex is not OperationCanceledException)
		{
			_logger.Warning(ex, "Could not save the recently focused applications");
		}
	}
}
