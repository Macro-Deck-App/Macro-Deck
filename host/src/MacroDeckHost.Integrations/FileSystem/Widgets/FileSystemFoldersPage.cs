using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Ui.Config;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Runtime;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Integrations.FileSystem.State;
using MacroDeckHost.Integrations.FileSystem.Variables;
using Serilog;
using ParameterStrings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Parameters;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.FileSystem.Page;

namespace MacroDeckHost.Integrations.FileSystem.Widgets;

internal sealed record FolderRow(
	Guid Id,
	string Name,
	LocalizedText Description,
	LocalizedText Badge,
	string? Severity);

internal sealed record FolderPageStatus(LocalizedText Text);

internal sealed record FolderEditTarget(Guid? FolderId);

internal sealed class FileSystemFoldersPage : IAsyncDisposable
{
	private readonly IFileSystemFoldersHost _host;
	private readonly ILogger _logger;
	private readonly CultureInfo _culture;
	private readonly SemaphoreSlim _work = new(1, 1);

	private readonly UiState<IReadOnlyList<FolderRow>> _rows = new([]);
	private readonly UiState<bool> _available = new(false);
	private readonly UiState<bool> _readOnly = new(false);
	private readonly UiState<FolderPageStatus?> _status = new(null);
	private readonly UiState<FolderEditTarget?> _editing = new(null);
	private readonly UiState<string> _editName = new(string.Empty);
	private readonly UiState<string> _editPath = new(string.Empty);
	private readonly UiState<double> _editInterval = new(MonitoredFolderStore.DefaultIntervalMinutes);
	private readonly UiState<FolderPageStatus?> _editStatus = new(null);

	private bool _disposed;
	private int _refreshes;

	public FileSystemFoldersPage(IFileSystemFoldersHost host, string? culture, ILogger logger)
	{
		_host = host;
		_logger = logger;
		_culture = FormatCulture(culture);
		Refresh();
		_host.Changed += Refresh;
	}

	public UiElement Build()
	{
		return new UiConfigStack
		{
			Key = "file-system-folders",
			Children =
			[
				new UiProse { Key = "intro", Text = Strings.Intro() },
				new UiWhen
				{
					Key = "not-running-when",
					Condition = () => !_available.Value,
					Content = () => new UiBanner
					{
						Key = "not-running", Severity = "info", Text = Strings.NotRunning()
					}
				},
				new UiWhen
				{
					Key = "read-only-when",
					Condition = () => _available.Value && _readOnly.Value,
					Content = () => new UiBanner { Key = "read-only", Severity = "warning", Text = Strings.ReadOnly() }
				},
				new UiWhen
				{
					Key = "status-when",
					Condition = () => _status.Value is not null,
					Content = () => Banner("status", _status)
				},
				new UiWhen
				{
					Key = "list-when",
					Condition = () => _rows.Value.Count > 0,
					Content = FolderList
				},
				new UiWhen
				{
					Key = "empty-when",
					Condition = () => _available.Value && _rows.Value.Count == 0,
					Content = EmptyState
				},
				new UiWhen
				{
					Key = "edit-when",
					Condition = () => _editing.Value is not null,
					Content = EditorDialog
				}
			]
		};
	}

	public async ValueTask DisposeAsync()
	{
		_disposed = true;
		_host.Changed -= Refresh;
		await _work.WaitAsync().ConfigureAwait(false);
		_work.Release();
	}

	private static UiBanner Banner(string key, UiState<FolderPageStatus?> status)
	{
		return new UiBanner
		{
			Key = key,
			Severity = "error",
			Text = UiText.Optional(() => status.Value?.Text ?? default(LocalizedText))
		};
	}

	private UiConfigStack FolderList()
	{
		return new UiConfigStack
		{
			Key = "folders",
			Children =
			[
				new UiWhen
				{
					Key = "add-when",
					Condition = () => !_readOnly.Value,
					Content = () => AddButton("add")
				},
				new UiConfigList
				{
					Key = "folder-list",
					Label = Strings.Title(),
					Children =
					[
						new UiRepeat<FolderRow>
						{
							Key = "folder-items",
							Items = UiValue.From(() => _rows.Value),
							KeySelector = row => "row-" + row.Id.ToString("N"),
							Template = (row, key) => Row(row, key)
						}
					]
				}
			]
		};
	}

	private UiConfigButton AddButton(string key)
	{
		return new UiConfigButton
		{
			Key = key,
			Label = Strings.AddFolder(),
			Icon = "plus",
			IconWithLabel = true,
			Variant = UiButtonVariants.Secondary,
			Events = [UiEventHandler.On(UiConfigEvents.Activate, () => OpenEditor(null))]
		};
	}

	private UiConfigListItem Row(FolderRow row, string key)
	{
		return new UiConfigListItem
		{
			Key = key,
			Label = row.Name,
			Description = row.Description,
			Badge = row.Badge.IsEmpty ? UiText.None() : row.Badge,
			Icon = "folder",
			Severity = row.Severity is { } severity ? UiValue.Of(severity) : UiValue.None<string>(),
			Events = [UiEventHandler.On(UiConfigEvents.Activate, () => OpenEditor(row.Id))],
			Children =
			[
				new UiWhen
				{
					Key = "remove-when",
					Condition = () => !_readOnly.Value,
					Content = () => new UiConfigButton
					{
						Key = "remove",
						Label = MacroDeckStrings.Common.Remove(),
						Icon = "trash",
						Variant = UiButtonVariants.Danger,
						ConfirmTitle = Strings.RemoveTitle(),
						ConfirmMessage = Strings.RemoveMessage(row.Name),
						ConfirmLabel = MacroDeckStrings.Common.Remove(),
						ConfirmDanger = true,
						Events =
						[
							UiEventHandler.OnAsync(UiConfigEvents.Activate,
								cancellationToken => RemoveAsync(row.Id, cancellationToken))
						]
					}
				}
			]
		};
	}

	private UiEmptyState EmptyState()
	{
		return new UiEmptyState
		{
			Key = "empty",
			Icon = "folder",
			Title = Strings.EmptyTitle(),
			Text = Strings.EmptyText(),
			Children =
			[
				new UiWhen
				{
					Key = "empty-add-when",
					Condition = () => !_readOnly.Value,
					Content = () => AddButton("empty-add") with { Variant = UiButtonVariants.Primary }
				}
			]
		};
	}

	private UiConfigDialog EditorDialog()
	{
		return new UiConfigDialog
		{
			Key = "edit-dialog",
			Title = UiText.FromLocalized(() => _editing.Value is { FolderId: null }
				? Strings.AddTitle()
				: Strings.EditTitle()),
			Events = [UiEventHandler.On(UiConfigEvents.Cancel, CloseEditor)],
			Children =
			[
				new UiWhen
				{
					Key = "edit-status-when",
					Condition = () => _editStatus.Value is not null,
					Content = () => Banner("edit-status", _editStatus)
				},
				new UiStringInput
				{
					Key = "edit-name",
					LiteralOnly = true,
					Transient = true,
					MaxLength = MonitoredFolderStore.MaxNameLength,
					Label = Strings.NameLabel(),
					Description = Strings.NameDescription(),
					Binding = Bind.To(_editName)
				},
				new UiStringInput
				{
					Key = "edit-path",
					LiteralOnly = true,
					Transient = true,
					Label = ParameterStrings.Folder(),
					Description = ParameterStrings.PathDescription(),
					Binding = Bind.To(_editPath)
				},
				new UiNumberInput
				{
					Key = "edit-interval",
					LiteralOnly = true,
					Transient = true,
					Min = MonitoredFolderStore.MinIntervalMinutes,
					Max = MonitoredFolderStore.MaxIntervalMinutes,
					Step = 1,
					Label = Strings.IntervalLabel(),
					Description = Strings.IntervalDescription(),
					Binding = Bind.To(_editInterval)
				},
				new UiConfigButton
				{
					Key = "edit-cancel",
					Label = MacroDeckStrings.Common.Cancel(),
					Events = [UiEventHandler.On(UiConfigEvents.Activate, CloseEditor)]
				},
				new UiConfigButton
				{
					Key = "edit-save",
					Label = UiText.FromLocalized(() => _editing.Value is { FolderId: null }
						? MacroDeckStrings.Common.Add()
						: MacroDeckStrings.Common.Save()),
					Variant = UiButtonVariants.Primary,
					Events = [UiEventHandler.OnAsync(UiConfigEvents.Activate, SubmitAsync)]
				}
			]
		};
	}

	private void OpenEditor(Guid? id)
	{
		if (_readOnly.Value || !_available.Value)
		{
			return;
		}

		var folder = id is { } existing ? _host.Folders?.Find(existing) : null;
		_editStatus.Value = null;
		_editName.Value = folder?.Name ?? string.Empty;
		_editPath.Value = folder?.Path ?? string.Empty;
		_editInterval.Value = folder?.IntervalMinutes ?? MonitoredFolderStore.DefaultIntervalMinutes;
		_editing.Value = new FolderEditTarget(folder?.Id);
	}

	private void CloseEditor()
	{
		_editStatus.Value = null;
		_editing.Value = null;
	}

	private Task SubmitAsync(CancellationToken cancellationToken)
	{
		return RunExclusiveAsync(async store =>
			{
				if (_editing.Value is not { } target)
				{
					return;
				}

				var interval = _editInterval.Value;
				if (double.IsNaN(interval)
					|| interval != Math.Floor(interval)
					|| interval is < MonitoredFolderStore.MinIntervalMinutes
						or > MonitoredFolderStore.MaxIntervalMinutes)
				{
					throw new MonitoredFolderException(MonitoredFolderError.InvalidInterval);
				}

				if (target.FolderId is { } id)
				{
					await store.UpdateAsync(id, _editName.Value, _editPath.Value, (int)interval, cancellationToken)
						.ConfigureAwait(false);
				}
				else
				{
					await store.AddAsync(_editName.Value, _editPath.Value, (int)interval, cancellationToken)
						.ConfigureAwait(false);
				}

				CloseEditor();
			},
			_editStatus);
	}

	private Task RemoveAsync(Guid id, CancellationToken cancellationToken)
	{
		return RunExclusiveAsync(store => store.RemoveAsync(id, cancellationToken), _status);
	}

	private async Task RunExclusiveAsync(Func<MonitoredFolderStore, Task> work, UiState<FolderPageStatus?> failures)
	{
		await _work.WaitAsync().ConfigureAwait(false);
		try
		{
			if (_disposed)
			{
				return;
			}

			failures.Value = null;
			if (_host.Folders is not { } store)
			{
				failures.Value = new FolderPageStatus(Strings.NotRunning());
				return;
			}

			await work(store).ConfigureAwait(false);
		}
		catch (MonitoredFolderException exception)
		{
			failures.Value = new FolderPageStatus(Describe(exception));
		}
		catch (Exception exception) when (exception is IOException
			or UnauthorizedAccessException
			or ObjectDisposedException)
		{
			_logger.Warning(exception, "A monitored folder could not be saved");
			failures.Value = new FolderPageStatus(Strings.OperationFailed());
		}
		finally
		{
			_work.Release();
		}

		Refresh();
	}

	// Measurements refresh from the monitor's thread, and setting a state may wait for the page, so no lock:
	// a refresh that was overtaken while it read the list reads it again, so a removed row never comes back.
	private void Refresh()
	{
		int refresh;
		do
		{
			refresh = Interlocked.Increment(ref _refreshes);
			var store = _host.Folders;
			_available.Value = store is not null;
			_readOnly.Value = store?.IsReadOnly ?? false;
			_rows.Value =
			[
				.. (store?.Folders ?? []).OrderBy(folder => folder.Name, StringComparer.CurrentCultureIgnoreCase)
				.Select(RowOf)
			];
		} while (Volatile.Read(ref _refreshes) != refresh);
	}

	private FolderRow RowOf(MonitoredFolder folder)
	{
		var measurement = _host.Monitor.Find(folder.Id);
		if (measurement is null || measurement.Path != folder.Path)
		{
			return new FolderRow(folder.Id,
				folder.Name,
				Strings.RowPending(folder.IntervalMinutes, folder.Path),
				default,
				null);
		}

		var size = measurement.Size;
		return size.State switch
		{
			FolderSizeState.Measured => new FolderRow(folder.Id,
				folder.Name,
				Strings.RowMeasured(folder.IntervalMinutes,
					folder.Path,
					measurement.MeasuredAt.ToLocalTime().ToString("g", _culture)),
				Strings.SizeBadge(size.Files,
					(size.Bytes / FileSystemVariables.BytesPerGigabyte).ToString("0.00", _culture)),
				"success"),
			FolderSizeState.Missing => Problem(folder, Strings.RowMissing(folder.Path)),
			FolderSizeState.Denied => Problem(folder, Strings.RowDenied(folder.Path)),
			FolderSizeState.TooLarge => Problem(folder, Strings.RowTooLarge(folder.Path, TreeWalker.SearchLimit)),
			_ => Problem(folder, Strings.RowFailed(folder.Path))
		};
	}

	private static FolderRow Problem(MonitoredFolder folder, LocalizedText description)
	{
		return new FolderRow(folder.Id, folder.Name, description, default, "warning");
	}

	private static LocalizedText Describe(MonitoredFolderException exception)
	{
		return exception.Error switch
		{
			MonitoredFolderError.ReadOnly => Strings.ReadOnly(),
			MonitoredFolderError.NotFound => Strings.Gone(),
			MonitoredFolderError.InvalidName => Strings.InvalidName(MonitoredFolderStore.MaxNameLength),
			MonitoredFolderError.DuplicateName => Strings.DuplicateName(),
			MonitoredFolderError.InvalidPath => exception.Detail,
			MonitoredFolderError.InvalidInterval => Strings.InvalidInterval(MonitoredFolderStore.MinIntervalMinutes,
				MonitoredFolderStore.MaxIntervalMinutes),
			MonitoredFolderError.TooMany => Strings.TooMany(MonitoredFolderStore.MaxFolders),
			_ => Strings.OperationFailed()
		};
	}

	private static CultureInfo FormatCulture(string? culture)
	{
		if (string.IsNullOrWhiteSpace(culture))
		{
			return CultureInfo.InvariantCulture;
		}

		try
		{
			return CultureInfo.GetCultureInfo(culture);
		}
		catch (CultureNotFoundException)
		{
			return CultureInfo.InvariantCulture;
		}
	}
}
