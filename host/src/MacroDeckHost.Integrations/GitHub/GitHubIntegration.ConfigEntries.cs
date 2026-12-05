using System.Text.Json;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Variables;

namespace MacroDeckHost.Integrations.GitHub;

public sealed partial class GitHubIntegration
{
	public Task<ConfigEntryPreparationResult> PrepareEntryAsync(
		ConfigEntryPreparation preparation,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(preparation);

		var values = new Dictionary<string, JsonElement>(preparation.Values, StringComparer.Ordinal);

		var key = preparation.Existing is { } existing ? ReadKey(existing) : null;
		if (key is null)
		{
			var occupied = preparation.Siblings
				.Where(sibling => sibling.Id != preparation.EntryId)
				.Select(ReadKey)
				.OfType<string>()
				.Concat(_pendingKeys.Where(pair => pair.Key != preparation.EntryId).Select(pair => pair.Value))
				.ToHashSet(StringComparer.Ordinal);
			key = UniqueKey(preparation.Title, occupied);
		}

		_pendingKeys[preparation.EntryId] = key;
		values[GitHubConfigKeys.VariableKey] = JsonSerializer.SerializeToElement(key);
		return Task.FromResult(ConfigEntryPreparationResult.Accept(values));
	}

	public Task<ConfigEntryStatus> GetEntryStatusAsync(
		StoredConfigEntry entry,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(entry);

		return Task.FromResult(_hub.Find(entry.Id.ToString("D"))?.Connection switch
		{
			null => ConfigEntryStatus.Disconnected,
			GitHubConnection.Connected or GitHubConnection.RateLimited => ConfigEntryStatus.Connected,
			GitHubConnection.Connecting => ConfigEntryStatus.Connecting,
			GitHubConnection.Unauthorized => ConfigEntryStatus.NeedsReconfiguration,
			_ => ConfigEntryStatus.Disconnected
		});
	}

	public async Task<bool> ReloadEntriesAsync(CancellationToken cancellationToken = default)
	{
		if (IsInitialized)
		{
			await ReloadConfigurationsAsync(cancellationToken).ConfigureAwait(false);
		}

		return true;
	}

	public async Task SynchronizeEntriesAsync(
		IReadOnlyList<StoredConfigEntry> entries,
		CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(entries);

		if (_context is not { } context)
		{
			return;
		}

		var variables = await context.Variables.GetAllAsync().ConfigureAwait(false);
		foreach (var id in OrphanedVariables(variables, entries))
		{
			cancellationToken.ThrowIfCancellationRequested();
			await context.Variables.DeleteAsync(id).ConfigureAwait(false);
		}
	}

	public Task ReleasePreparationAsync(Guid entryId, CancellationToken cancellationToken = default)
	{
		_pendingKeys.TryRemove(entryId, out _);
		return Task.CompletedTask;
	}

	internal static IReadOnlyList<Guid> OrphanedVariables(
		IReadOnlyList<VariableHandle> variables,
		IReadOnlyList<StoredConfigEntry> entries)
	{
		var expected = new HashSet<string>(StringComparer.Ordinal);
		foreach (var entry in entries)
		{
			if (ReadKey(entry) is not { } key)
			{
				return [];
			}

			var repositories = GitHubAccountSettings.ParseRepositories(Value(entry, GitHubConfigKeys.Repositories),
					out _)
				?? [];
			var workflows = GitHubAccountSettings.ParseWorkflows(Value(entry, GitHubConfigKeys.Workflows), out _)
				?? [];
			expected.UnionWith(GitHubVariables.DefinitionIds(key, repositories, workflows));
		}

		return
		[
			.. variables
				.Where(variable => variable.DefinitionId is { } definitionId
					&& GitHubVariables.IsOwnDefinitionId(definitionId)
					&& !expected.Contains(definitionId))
				.Select(variable => variable.Id)
		];
	}

	private static string? Value(StoredConfigEntry entry, string name)
	{
		if (!entry.Values.TryGetValue(name, out var element))
		{
			return null;
		}

		return element.ValueKind == JsonValueKind.String ? element.GetString() : element.GetRawText();
	}

	private static string? ReadKey(StoredConfigEntry entry)
	{
		return entry.Values.TryGetValue(GitHubConfigKeys.VariableKey, out var element)
			&& element.ValueKind == JsonValueKind.String
			&& element.GetString() is { Length: > 0 } key
				? key
				: null;
	}
}
