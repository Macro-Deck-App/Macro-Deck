using System.Text.Json;
using MacroDeck.Sdk.Storage;
using Serilog;

namespace MacroDeckHost.Integrations.GamePerformance.Configuration;

internal static class GamePerformanceConfigKeys
{
	public const string Mode = "mode";

	public const string AutomaticMode = "automatic";

	public const string ProcessMode = "process";

	public const string ProcessName = "processName";

	public const string IncludeWindowed = "includeWindowed";

	public const string ExcludedPrograms = "excludedPrograms";
}

internal sealed record GamePerformanceSettings(
	string? ProcessName,
	bool IncludeWindowed,
	IReadOnlyList<string> ExcludedPrograms)
{
	public static IReadOnlyList<string> DefaultExcludedPrograms { get; } =
	[
		"brave", "chrome", "discord", "firefox", "msedge", "msedgewebview2", "obs64", "opera", "spotify",
		"steamwebhelper", "vivaldi"
	];

	public static readonly GamePerformanceSettings Automatic = new(null, false, DefaultExcludedPrograms);

	public bool WatchesProcess => ProcessName is not null;

	public bool Excludes(string processName)
	{
		return ExcludedPrograms.Contains(processName, StringComparer.OrdinalIgnoreCase);
	}

	public bool Equals(GamePerformanceSettings? other)
	{
		return other is not null
			&& string.Equals(ProcessName, other.ProcessName, StringComparison.OrdinalIgnoreCase)
			&& IncludeWindowed == other.IncludeWindowed
			&& ExcludedPrograms.SequenceEqual(other.ExcludedPrograms, StringComparer.OrdinalIgnoreCase);
	}

	public override int GetHashCode()
	{
		return HashCode.Combine(ProcessName?.ToUpperInvariant(), IncludeWindowed, ExcludedPrograms.Count);
	}

	public static string? NormalizeProcessName(string? value)
	{
		var name = value?.Trim().Trim('"');
		if (string.IsNullOrEmpty(name))
		{
			return null;
		}

		name = Path.GetFileName(name);
		return name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? name[..^4] : name;
	}

	public static IReadOnlyList<string> NormalizeProgramList(IEnumerable<string?> values)
	{
		return
		[
			.. values.SelectMany(value => (value ?? string.Empty).Split([',', ';', '\r', '\n']))
				.Select(NormalizeProcessName)
				.OfType<string>()
				.Distinct(StringComparer.OrdinalIgnoreCase)
		];
	}
}

internal static class GamePerformanceSettingsStore
{
	public const string Key = "settings";

	private static readonly JsonSerializerOptions _json = new(JsonSerializerDefaults.Web);

	public static async Task<GamePerformanceSettings> ReadAsync(
		IIntegrationStorage storage,
		ILogger logger,
		CancellationToken cancellationToken = default)
	{
		var result = await storage.ReadAsync(Key, IsValid, cancellationToken).ConfigureAwait(false);
		switch (result.Status)
		{
			case IntegrationStorageReadStatus.Found:
				var document = JsonSerializer.Deserialize<SettingsDocument>(result.Content!, _json)!;
				var processName = document.Mode == GamePerformanceConfigKeys.ProcessMode
					? GamePerformanceSettings.NormalizeProcessName(document.ProcessName)
					: null;
				var excluded = document.ExcludedPrograms is { } programs
					? GamePerformanceSettings.NormalizeProgramList(programs)
					: GamePerformanceSettings.DefaultExcludedPrograms;
				return new GamePerformanceSettings(processName, document.IncludeWindowed, excluded);
			case IntegrationStorageReadStatus.Unreadable:
				logger.Warning("The game performance settings could not be read; automatic detection applies");
				return GamePerformanceSettings.Automatic;
			default:
				return GamePerformanceSettings.Automatic;
		}
	}

	public static Task WriteAsync(
		IIntegrationStorage storage,
		GamePerformanceSettings settings,
		CancellationToken cancellationToken = default)
	{
		var document = new SettingsDocument
		{
			Mode = settings.WatchesProcess
				? GamePerformanceConfigKeys.ProcessMode
				: GamePerformanceConfigKeys.AutomaticMode,
			ProcessName = settings.ProcessName,
			IncludeWindowed = settings.IncludeWindowed,
			ExcludedPrograms = [.. settings.ExcludedPrograms]
		};
		return storage.WriteAsync(Key, JsonSerializer.Serialize(document, _json), cancellationToken);
	}

	internal static bool IsValid(string content)
	{
		try
		{
			return JsonSerializer.Deserialize<SettingsDocument>(content, _json) is
			{
				Mode: GamePerformanceConfigKeys.AutomaticMode or GamePerformanceConfigKeys.ProcessMode
			};
		}
		catch (JsonException)
		{
			return false;
		}
	}

	private sealed class SettingsDocument
	{
		public string? Mode { get; set; }

		public string? ProcessName { get; set; }

		public bool IncludeWindowed { get; set; }

		public List<string>? ExcludedPrograms { get; set; }
	}
}
