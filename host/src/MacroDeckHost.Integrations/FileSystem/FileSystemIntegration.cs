using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Issues;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.FileSystem.Actions;
using MacroDeckHost.Integrations.FileSystem.Events;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Integrations.FileSystem.State;
using MacroDeckHost.Integrations.FileSystem.Variables;
using Serilog;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem;

namespace MacroDeckHost.Integrations.FileSystem;

[MacroDeckIntegration(EnabledByDefault = false)]
public sealed partial class FileSystemIntegration
	: IIntegration, IEventProvider, IIntegrationIssueProvider, IIntegrationIconProvider, IDisposable
{
	public const string IntegrationId = "app.macro-deck.file-system";

	internal const string WatchIssuePrefix = "watch:";
	internal const string FolderSizeIssuePrefix = "folder-size:";

	private static readonly ILogger _logger = IntegrationLog.For<FileSystemIntegration>(IntegrationId);
	private static readonly byte[] _icon = LoadIcon();

	private readonly FolderWatchers _watchers;
	private readonly FileSystemActivity _activity;
	private readonly FolderSizeMonitor _monitor;
	private readonly ILogger _log;
	private readonly SemaphoreSlim _lifecycle = new(1, 1);

	private IIntegrationContext? _context;
	private MonitoredFolderStore? _store;

	public FileSystemIntegration()
		: this(TrashFactory.Create(), TimeProvider.System, _logger)
	{
	}

	internal FileSystemIntegration(ITrash trash, TimeProvider time, ILogger logger)
		: this(trash, time, logger, Directory.Move)
	{
	}

	internal FileSystemIntegration(
		ITrash trash,
		TimeProvider time,
		ILogger logger,
		Action<string, string> moveDirectory)
		: this(trash, time, logger, moveDirectory, FolderMeasurer.Measure)
	{
	}

	internal FileSystemIntegration(
		ITrash trash,
		TimeProvider time,
		ILogger logger,
		Func<string, CancellationToken, FolderSize> measureFolder)
		: this(trash, time, logger, Directory.Move, measureFolder)
	{
	}

	private FileSystemIntegration(
		ITrash trash,
		TimeProvider time,
		ILogger logger,
		Action<string, string> moveDirectory,
		Func<string, CancellationToken, FolderSize> measureFolder)
	{
		_log = logger;
		var own = new OwnChanges(time);
		_activity = new FileSystemActivity(time);
		_monitor = new FolderSizeMonitor(time, logger, measureFolder);
		_monitor.Measured += OnFolderMeasured;
		_watchers = new FolderWatchers(own,
			time,
			logger,
			_activity,
			() => _ = RefreshVariablesAsync(FileSystemVariables.LastEventIds));
		var services = new FileSystemActionServices(trash,
			own,
			() => _context,
			logger,
			moveDirectory,
			_activity,
			() => RefreshVariablesAsync(FileSystemVariables.LastActionIds));
		Actions =
		[
			new CreateFileActionDefinition(services),
			new ReadFileActionDefinition(services),
			new WriteFileActionDefinition(services),
			new CopyFileActionDefinition(services),
			new MoveFileActionDefinition(services),
			new RenameFileActionDefinition(services),
			new DeleteFileActionDefinition(services),
			new FileExistsActionDefinition(services),
			new FileInfoActionDefinition(services),
			new CreateFolderActionDefinition(services),
			new RenameFolderActionDefinition(services),
			new MoveFolderActionDefinition(services),
			new CopyFolderActionDefinition(services),
			new DeleteFolderActionDefinition(services),
			new FolderExistsActionDefinition(services),
			new ListFolderActionDefinition(services),
			new FindFileActionDefinition(services)
		];
	}

	public string Id => IntegrationId;

	public LocalizedText Name => Strings.Name();

	public string Version => "1.0.0";

	public bool IsInitialized { get; private set; }

	public IReadOnlyList<IActionDefinition> Actions { get; }

	public IReadOnlyList<EventDefinition> EventDefinitions => FileSystemEventDefinitions.All;

	public string IconMimeType => "image/svg+xml";

	internal FolderWatchers Watchers => _watchers;

	internal MonitoredFolderStore? Folders => _store;

	internal FolderSizeMonitor Monitor => _monitor;

	public byte[] GetIcon()
	{
		return _icon;
	}

	public async Task InitializeAsync(IIntegrationContext context)
	{
		await _lifecycle.WaitAsync().ConfigureAwait(false);
		try
		{
			StopLocked();
			_context = context;
			var store = new MonitoredFolderStore(context.Storage, _log);
			await store.LoadAsync().ConfigureAwait(false);
			_store = store;
			store.Changed += OnFoldersChanged;
			_monitor.Start(store.Folders);
			_watchers.Attach(context.Events);
			IsInitialized = true;
		}
		finally
		{
			_lifecycle.Release();
		}

		RaisePageChanged();
		await NotifyDeclarationsChangedAsync().ConfigureAwait(false);
	}

	public async Task ShutdownAsync()
	{
		await _lifecycle.WaitAsync().ConfigureAwait(false);
		try
		{
			StopLocked();
		}
		finally
		{
			_lifecycle.Release();
		}

		RaisePageChanged();
	}

	public Task<IReadOnlyList<IntegrationIssue>> GetIssuesAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<IntegrationIssue> issues =
		[
			.. _watchers.Problems.Select(problem => new IntegrationIssue
			{
				Id = WatchIssuePrefix + problem.Folder,
				Title = problem.State == WatchState.Missing
					? Strings.Issues.FolderMissing.Title()
					: Strings.Issues.WatchFailed.Title(),
				Description = problem.State == WatchState.Missing
					? Strings.Issues.FolderMissing.Description(problem.Folder)
					: Strings.Issues.WatchFailed.Description(problem.Folder)
			}),
			.. FolderSizeIssues()
		];
		return Task.FromResult(issues);
	}

	public Task<IssueResolution> ResolveIssueAsync(string issueId, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(IssueResolution.Failed());
	}

	public void Dispose()
	{
		_watchers.Dispose();
		_monitor.Dispose();
		_store?.Dispose();
	}

	private IEnumerable<IntegrationIssue> FolderSizeIssues()
	{
		foreach (var folder in MonitoredFolders)
		{
			if (_monitor.Find(folder.Id) is { } measurement
				&& measurement.Path == folder.Path
				&& FolderSizeIssue(folder, measurement.Size.State) is { } issue)
			{
				yield return issue;
			}
		}
	}

	private static IntegrationIssue? FolderSizeIssue(MonitoredFolder folder, FolderSizeState state)
	{
		var id = FolderSizeIssuePrefix + folder.Id.ToString("N");
		return state switch
		{
			FolderSizeState.Missing => new IntegrationIssue
			{
				Id = id,
				Title = Strings.Issues.FolderSizeMissing.Title(),
				Description = Strings.Issues.FolderSizeMissing.Description(folder.Path)
			},
			FolderSizeState.Denied => new IntegrationIssue
			{
				Id = id,
				Title = Strings.Issues.FolderSizeDenied.Title(),
				Description = Strings.Issues.FolderSizeDenied.Description(folder.Path)
			},
			FolderSizeState.TooLarge => new IntegrationIssue
			{
				Id = id,
				Title = Strings.Issues.FolderTooLarge.Title(),
				Description = Strings.Issues.FolderTooLarge.Description(folder.Path, TreeWalker.SearchLimit)
			},
			FolderSizeState.Failed => new IntegrationIssue
			{
				Id = id,
				Title = Strings.Issues.FolderSizeFailed.Title(),
				Description = Strings.Issues.FolderSizeFailed.Description(folder.Path)
			},
			_ => null
		};
	}

	private void StopLocked()
	{
		IsInitialized = false;
		_watchers.Detach();
		_monitor.Stop();
		if (_store is { } store)
		{
			store.Changed -= OnFoldersChanged;
			store.Dispose();
		}

		_store = null;
	}

	private void OnFoldersChanged(MonitoredFolderChange change)
	{
		if (_store is not { } store)
		{
			return;
		}

		_monitor.Update(store.Folders);
		RaisePageChanged();
		_ = NotifyDeclarationsChangedAsync();
		if (change is { Kind: MonitoredFolderChangeKind.Updated, FolderId: { } id } && store.Find(id) is { } folder)
		{
			_ = RefreshVariablesAsync(FileSystemVariables.IdsOf(folder));
		}
	}

	private void OnFolderMeasured(Guid id)
	{
		RaisePageChanged();
		if (_store?.Find(id) is { } folder)
		{
			_ = RefreshVariablesAsync(FileSystemVariables.IdsOf(folder));
		}
	}

	private static byte[] LoadIcon()
	{
		var assembly = typeof(FileSystemIntegration).Assembly;
		using var stream = assembly.GetManifestResourceStream(
			$"{typeof(FileSystemIntegration).Namespace}.Icons.file-system-icon.svg")!;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		return memory.ToArray();
	}
}
