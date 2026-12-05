using MacroDeck.Localization;

namespace MacroDeckHost.Integrations.FileSystem.State;

internal sealed record MonitoredFolder
{
	public required Guid Id { get; init; }

	public required string Name { get; init; }

	public required string Path { get; init; }

	public required int IntervalMinutes { get; init; }

	public required string Slug { get; init; }
}

internal enum MonitoredFolderChangeKind
{
	Loaded,
	Added,
	Updated,
	Removed
}

internal sealed record MonitoredFolderChange(MonitoredFolderChangeKind Kind, Guid? FolderId);

internal enum MonitoredFolderError
{
	ReadOnly,
	NotFound,
	InvalidName,
	DuplicateName,
	InvalidPath,
	InvalidInterval,
	TooMany
}

internal sealed class MonitoredFolderException : Exception
{
	public MonitoredFolderException(MonitoredFolderError error, LocalizedText detail = default)
		: base($"Monitored folders: {error}")
	{
		Error = error;
		Detail = detail;
	}

	public MonitoredFolderError Error { get; }

	public LocalizedText Detail { get; }
}
