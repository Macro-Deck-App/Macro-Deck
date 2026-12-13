using MacroDeck.Localization;
using MacroDeck.Sdk.Actions;
using MacroDeckHost.Application.Actions.Options;
using MacroDeckHost.Application.Caching;
using MacroDeckHost.Application.Deck;
using MacroDeckHost.Domain.Enums;
using MacroDeckHost.Platform.Applications;
using Microsoft.Extensions.DependencyInjection;

namespace MacroDeckHost.Infrastructure.OptionsSources;

public sealed class FocusedApplicationOptionsSource : IHostOptionsSource
{
	private readonly ApplicationIdentityKind _kind;
	private readonly IProcessSnapshotSource _processes;
	private readonly IRunningApplicationCatalog _runningApplications;
	private readonly IRecentApplicationsTracker _recentApplications;
	private readonly IFolderCache _folders;

	internal FocusedApplicationOptionsSource(
		ApplicationIdentityKind kind,
		IProcessSnapshotSource processes,
		IRunningApplicationCatalog runningApplications,
		IRecentApplicationsTracker recentApplications,
		IFolderCache folders)
	{
		_kind = kind;
		_processes = processes;
		_runningApplications = runningApplications;
		_recentApplications = recentApplications;
		_folders = folders;
	}

	public string Id => _kind switch
	{
		ApplicationIdentityKind.ProcessName => HostOptionsSources.ApplicationNames,
		ApplicationIdentityKind.ExecutablePath => HostOptionsSources.ApplicationPaths,
		_ => HostOptionsSources.ApplicationBundleIds
	};

	public static FocusedApplicationOptionsSource Create(IServiceProvider services, ApplicationIdentityKind kind)
	{
		return new FocusedApplicationOptionsSource(kind,
			new ProcessSnapshotSource(),
			services.GetRequiredService<IRunningApplicationCatalog>(),
			services.GetRequiredService<IRecentApplicationsTracker>(),
			services.GetRequiredService<IFolderCache>());
	}

	public async Task<DynamicOptionsResult> GetOptionsAsync(string? filter, CancellationToken cancellationToken)
	{
		var labels = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);

		foreach (var recent in await _recentApplications.GetAsync(cancellationToken))
		{
			Add(labels, ValueOf(recent), null);
		}

		foreach (var (value, label) in await RunningAsync(cancellationToken))
		{
			Add(labels, value, label);
		}

		// Folder rules match case-insensitively but conditions compare exactly, so a typed rule
		// must never replace the casing of an app actually seen.
		foreach (var rule in _folders.GetAllFolders().SelectMany(folder => folder.FocusRules))
		{
			if (rule.IdentityKind == _kind)
			{
				Add(labels, rule.ApplicationIdentity, null);
			}
		}

		var options = labels
			.Where(entry => Matches(entry.Key, entry.Value, filter))
			.OrderBy(entry => entry.Value ?? entry.Key, StringComparer.OrdinalIgnoreCase)
			.Select(entry => new ActionParameterOption
			{
				Value = entry.Key,
				Label = entry.Value is null ? default : LocalizedText.FromLiteral($"{entry.Value} ({entry.Key})")
			})
			.ToList();

		return new DynamicOptionsResult { Options = options, AllowsCustomValue = true, CacheSeconds = 5 };
	}

	private async Task<IReadOnlyList<(string Value, string? Label)>> RunningAsync(CancellationToken cancellationToken)
	{
		if (_kind == ApplicationIdentityKind.BundleId)
		{
			var running = await _runningApplications.GetAsync(null, cancellationToken);
			return running
				.Where(app => app.IdentityKind == ApplicationIdentityKind.BundleId)
				.Select(app => (app.Identity, (string?)app.Label))
				.ToList();
		}

		return _processes.Capture()
			.Select(process => (_kind == ApplicationIdentityKind.ProcessName ? process.Name : process.Path,
				(string?)null))
			.Where(entry => !string.IsNullOrEmpty(entry.Item1))
			.Select(entry => (entry.Item1!, entry.Item2))
			.ToList();
	}

	private string? ValueOf(RecentApplication application)
	{
		return _kind switch
		{
			ApplicationIdentityKind.ProcessName => application.ProcessName,
			ApplicationIdentityKind.ExecutablePath => application.ExecutablePath,
			_ => application.BundleId
		};
	}

	private static void Add(Dictionary<string, string?> labels, string? value, string? label)
	{
		if (string.IsNullOrWhiteSpace(value))
		{
			return;
		}

		if (!labels.TryGetValue(value, out var existing) || existing is null)
		{
			labels[value] = string.IsNullOrWhiteSpace(label) ? null : label;
		}
	}

	private static bool Matches(string value, string? label, string? filter)
	{
		return string.IsNullOrWhiteSpace(filter)
			|| value.Contains(filter, StringComparison.OrdinalIgnoreCase)
			|| label?.Contains(filter, StringComparison.OrdinalIgnoreCase) == true;
	}
}
