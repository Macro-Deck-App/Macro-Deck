using System.Text.Json;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.FileSystem.State;
using MacroDeckHost.Integrations.FileSystem.Widgets;
using MacroDeckHost.Integrations.Ui;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Page;

namespace MacroDeckHost.Integrations.FileSystem;

public sealed partial class FileSystemIntegration : IUiProvider, IFileSystemFoldersHost
{
	internal const string FoldersPageId = "folders";

	private Action? _pageChanged;

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces { get; } =
	[
		new()
			{ Kind = UiSurfaceKinds.Page, SessionMode = UiSessionModes.Exclusive }
	];

	public IReadOnlyList<UiPageDeclaration> Pages { get; } =
	[
		new()
			{ Id = FoldersPageId, Title = Strings.Title() }
	];

	public Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		var surface = request.Surface;
		if (surface.Kind != UiSurfaceKinds.Page || Attribute(surface, UiPageSurfaceAttributes.PageId) != FoldersPageId)
		{
			return Task.FromResult<IUiSession?>(null);
		}

		var page = new FileSystemFoldersPage(this, Attribute(surface, UiPageSurfaceAttributes.Culture), _log);
		var session = new UiViewSession(new UiView(surface, page.Build()), page.DisposeAsync);
		return Task.FromResult<IUiSession?>(session);
	}

	event Action? IFileSystemFoldersHost.Changed
	{
		add => _pageChanged += value;
		remove => _pageChanged -= value;
	}

	MonitoredFolderStore? IFileSystemFoldersHost.Folders => _store;

	FolderSizeMonitor IFileSystemFoldersHost.Monitor => _monitor;

	private void RaisePageChanged()
	{
		try
		{
			_pageChanged?.Invoke();
		}
		catch (Exception exception)
		{
			_log.Warning(exception, "A monitored folder page could not follow a change");
		}
	}

	private static string? Attribute(UiSurface surface, string name)
	{
		return surface.Attributes.TryGetValue(name, out var value) && value.ValueKind == JsonValueKind.String
			? value.GetString()
			: null;
	}
}
