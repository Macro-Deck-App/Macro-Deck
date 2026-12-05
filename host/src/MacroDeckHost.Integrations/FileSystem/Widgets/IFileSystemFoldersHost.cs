using MacroDeckHost.Integrations.FileSystem.State;

namespace MacroDeckHost.Integrations.FileSystem.Widgets;

internal interface IFileSystemFoldersHost
{
	MonitoredFolderStore? Folders { get; }

	FolderSizeMonitor Monitor { get; }

	event Action? Changed;
}
