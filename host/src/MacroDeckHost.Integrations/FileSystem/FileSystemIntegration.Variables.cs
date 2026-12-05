using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.FileSystem.Native;
using MacroDeckHost.Integrations.FileSystem.State;
using MacroDeckHost.Integrations.FileSystem.Variables;

namespace MacroDeckHost.Integrations.FileSystem;

public sealed partial class FileSystemIntegration : IVariableProvider
{
	public IReadOnlyList<VariableDefinition> Variables
		=> [.. FileSystemVariables.Status, .. MonitoredFolders.SelectMany(FileSystemVariables.ForFolder)];

	public IReadOnlyList<VariableDefinition> DeclaredVariables
		=> MonitoredFolders.Count > 0 ? Variables : [.. FileSystemVariables.Status, .. FileSystemVariables.Templates];

	private IReadOnlyList<MonitoredFolder> MonitoredFolders => _store?.Folders ?? [];

	// A definition id is the canonical name with '_' swapped for '-', and a canonical variable name can never
	// contain '-', so swapping the separator back recovers the name exactly.
	public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
	{
		var name = localId.Replace('-', '_');
		var action = _activity.Action;
		var change = _activity.Event;
		var reading = name switch
		{
			FileSystemVariables.LastAction => VariableReading.Of(action?.ActionId),
			FileSystemVariables.LastPath => VariableReading.Of(action?.Path),
			FileSystemVariables.LastResult => VariableReading.Of(action?.Result),
			FileSystemVariables.LastError => VariableReading.Of(action?.Error),
			FileSystemVariables.LastEvent => VariableReading.Of(change?.Kind),
			FileSystemVariables.LastEventPath => VariableReading.Of(change?.Path),
			FileSystemVariables.LastEventName => VariableReading.Of(change?.Name),
			FileSystemVariables.LastEventOldPath => VariableReading.Of(change?.OldPath),
			FileSystemVariables.LastEventTime => VariableReading.Of(change?.Time),
			_ => ReadFolder(name)
		};

		return ValueTask.FromResult(reading);
	}

	private VariableReading ReadFolder(string name)
	{
		if (!FileSystemVariables.TryParseFolder(name, out var slug, out var kind)
			|| MonitoredFolders.FirstOrDefault(folder => folder.Slug == slug) is not { } folder
			|| _monitor.Find(folder.Id) is not { Size.State: FolderSizeState.Measured } measurement
			|| measurement.Path != folder.Path)
		{
			return VariableReading.Unavailable;
		}

		return kind == FolderVariableKind.SizeGb
			? VariableReading.Of(measurement.Size.Bytes / FileSystemVariables.BytesPerGigabyte)
			: VariableReading.Of(measurement.Size.Files);
	}

	private async Task RemoveStaleFolderVariablesAsync(IVariableApi variables)
	{
		if (_store is not { IsReadOnly: false } store)
		{
			return;
		}

		var live = store.Folders.SelectMany(folder => new[]
			{
				FileSystemVariables.Name(folder.Slug, FolderVariableKind.SizeGb),
				FileSystemVariables.Name(folder.Slug, FolderVariableKind.Files)
			})
			.ToHashSet(StringComparer.Ordinal);
		foreach (var variable in await variables.GetAllAsync().ConfigureAwait(false))
		{
			var name = variable.DefinitionId?.Replace('-', '_') ?? variable.Name;
			if (FileSystemVariables.TryParseFolder(name, out _, out _) && !live.Contains(name))
			{
				await variables.DeleteAsync(variable.Id).ConfigureAwait(false);
			}
		}
	}

	private async Task RefreshVariablesAsync(IReadOnlyCollection<string> ids)
	{
		if (_context is not { } context || ids.Count == 0)
		{
			return;
		}

		try
		{
			await context.Variables.RequestDefinitionRefreshAsync(ids).ConfigureAwait(false);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			_log.Debug(exception, "File system variables could not be refreshed");
		}
	}

	private async Task NotifyDeclarationsChangedAsync()
	{
		try
		{
			if (_context is { } context)
			{
				await RemoveStaleFolderVariablesAsync(context.Variables).ConfigureAwait(false);
				await context.Variables.NotifyDeclarationsChangedAsync().ConfigureAwait(false);
			}
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			_log.Warning(exception, "File system variable declarations could not be refreshed");
		}
	}
}
