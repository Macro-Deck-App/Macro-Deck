using System.Globalization;
using MacroDeck.Localization;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Integrations.FileSystem.State;

internal sealed record LastAction(string ActionId, string Path, string Result, string Error);

internal sealed record LastEvent(string Kind, string Path, string Name, string OldPath, string Time);

internal static class ActionOutcomes
{
	public const string Succeeded = "succeeded";
	public const string Failed = "failed";
	public const string Cancelled = "cancelled";
}

internal static class EventKinds
{
	public const string Created = "created";
	public const string Modified = "modified";
	public const string Deleted = "deleted";
	public const string Renamed = "renamed";
	public const string FolderChanged = "folder_changed";
}

internal sealed class FileSystemActivity
{
	private const string TimeFormat = "yyyy-MM-dd'T'HH:mm:sszzz";

	private static readonly LocalizationResolver _resolver = CreateResolver();

	private readonly TimeProvider _time;
	private readonly Lock _lock = new();

	private LastAction? _action;
	private LastEvent? _event;

	public FileSystemActivity(TimeProvider time)
	{
		_time = time;
	}

	public LastAction? Action
	{
		get
		{
			lock (_lock)
			{
				return _action;
			}
		}
	}

	public LastEvent? Event
	{
		get
		{
			lock (_lock)
			{
				return _event;
			}
		}
	}

	public void RecordAction(string actionId, string path, string result, LocalizedText error)
	{
		var snapshot = new LastAction(actionId, path, result, error.IsEmpty ? string.Empty : Resolve(error));
		lock (_lock)
		{
			_action = snapshot;
		}
	}

	public void RecordEvent(string kind, string path, string? oldPath)
	{
		var snapshot = new LastEvent(kind,
			path,
			Path.GetFileName(Path.TrimEndingDirectorySeparator(path)),
			oldPath ?? string.Empty,
			_time.GetLocalNow().ToString(TimeFormat, CultureInfo.InvariantCulture));
		lock (_lock)
		{
			_event = snapshot;
		}
	}

	// A variable value is a plain string, so it is resolved in the system language: an integration is not
	// told which language the reader picked.
	private static string Resolve(LocalizedText text)
	{
		return _resolver.Resolve(text, CultureInfo.CurrentUICulture.Name) ?? string.Empty;
	}

	private static LocalizationResolver CreateResolver()
	{
		var catalogs = new LocalizationCatalogRegistry();
		catalogs.Register(MacroDeckStrings.LocalizationCatalog);
		catalogs.Register(AppStrings.LocalizationCatalog);
		return new LocalizationResolver(catalogs);
	}
}
