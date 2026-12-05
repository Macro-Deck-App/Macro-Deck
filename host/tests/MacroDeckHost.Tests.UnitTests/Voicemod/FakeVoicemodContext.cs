using MacroDeck.Sdk;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Integrations.Voicemod.Configuration;

namespace MacroDeckHost.Tests.UnitTests.Voicemod;

internal sealed class FakeVoicemodContext : IIntegrationContext, IIntegrationConfig, IWidgetApi, IVariableApi
{
	private readonly List<ConfigEntrySnapshot> _entries = [];
	private readonly Dictionary<Guid, string> _keys = [];
	private int _invalidations;
	private int _refreshes;

	public int IconInvalidations => Volatile.Read(ref _invalidations);

	public int VariableRefreshes => Volatile.Read(ref _refreshes);

	public List<string> InvalidatedActions { get; } = [];

	public IVariableApi Variables => this;
	public IIntegrationConfig Config => this;
	public IWidgetApi Widgets => this;
	public IUserVariableApi UserVariables => throw new NotSupportedException();
	public IDeckNavigator Deck => throw new NotSupportedException();
	public IScriptApi Scripts => throw new NotSupportedException();
	public IEventPublisher Events => throw new NotSupportedException();
	public IUserNotifier Notifications => throw new NotSupportedException();

	public void Configure(string clientKey)
	{
		var entryId = Guid.NewGuid();
		_entries.Add(new ConfigEntrySnapshot(entryId, "Voicemod"));
		_keys[entryId] = clientKey;
	}

	public Task<IReadOnlyList<ConfigEntrySnapshot>> GetEntriesAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IReadOnlyList<ConfigEntrySnapshot>>([.. _entries]);
	}

	public Task<string?> GetStringAsync(Guid entryId, string key, CancellationToken cancellationToken = default)
	{
		return Task.FromResult<string?>(null);
	}

	public Task<string?> GetSecretAsync(Guid entryId, string key, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(key == VoicemodConfigKeys.ClientKey ? _keys.GetValueOrDefault(entryId) : null);
	}

	public Task SetStringAsync(Guid entryId, string key, string? value, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task SetSecretAsync(Guid entryId, string key, string value, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public IReadOnlyList<WidgetTargetInfo> GetWidgets()
	{
		return [];
	}

	public bool Exists(string widgetId)
	{
		return false;
	}

	public Task<bool> ApplyAsync(WidgetAppearanceRequest request, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(false);
	}

	public Task InvalidateIconAsync(string actionId, CancellationToken cancellationToken = default)
	{
		lock (InvalidatedActions)
		{
			InvalidatedActions.Add(actionId);
		}

		Interlocked.Increment(ref _invalidations);
		return Task.CompletedTask;
	}

	public Task<IReadOnlyList<VariableHandle>> GetAllAsync()
	{
		return Task.FromResult<IReadOnlyList<VariableHandle>>([]);
	}

	public Task<VariableHandle?> GetByNameAsync(string name)
	{
		return Task.FromResult<VariableHandle?>(null);
	}

	public Task<VariableHandle> CreateAsync(
		string name,
		VariableType type,
		object? initialValue = null,
		int? decimalPlaces = null,
		string? definitionId = null)
	{
		throw new NotSupportedException();
	}

	public Task SetValueAsync(Guid variableId, object? value)
	{
		throw new NotSupportedException();
	}

	public Task DeleteAsync(Guid variableId)
	{
		throw new NotSupportedException();
	}

	public Task RequestRefreshAsync(CancellationToken cancellationToken = default)
	{
		Interlocked.Increment(ref _refreshes);
		return Task.CompletedTask;
	}
}
