using System.Collections.Concurrent;
using MacroDeck.Sdk;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.Jira;
using MacroDeckHost.Integrations.Jira.Configuration;

namespace MacroDeckHost.Tests.UnitTests.Jira;

internal sealed class FakeJiraContext : IIntegrationContext, IIntegrationConfig
{
	private readonly List<ConfigEntrySnapshot> _entries = [];
	private readonly Dictionary<(Guid EntryId, string Key), string?> _strings = [];
	private readonly Dictionary<(Guid EntryId, string Key), string> _secrets = [];

	public IIntegrationConfig Config => this;

	public FakeJiraVariables OwnVariables { get; } = new();

	public IVariableApi Variables => OwnVariables;

	public FakeHostBrowser OwnBrowser { get; } = new();

	public IHostBrowser Browser => OwnBrowser;

	public IUiResourceRegistry UiResources { get; } =
		new BuiltInUiResources(JiraIntegration.IntegrationId, new UiResourceStore(), typeof(JiraIntegration));

	public IUserVariableApi UserVariables => throw new NotSupportedException();

	public IDeckNavigator Deck => throw new NotSupportedException();

	public IScriptApi Scripts => throw new NotSupportedException();

	public IWidgetApi Widgets => throw new NotSupportedException();

	public IEventPublisher Events => throw new NotSupportedException();

	public IUserNotifier Notifications => throw new NotSupportedException();

	public Guid AddEntry(string title, string key, IReadOnlyDictionary<string, string?>? watch = null)
	{
		var entryId = Guid.NewGuid();
		_entries.Add(new ConfigEntrySnapshot(entryId, title));
		_strings[(entryId, JiraConfigKeys.Site)] = $"https://{key}.atlassian.net";
		_strings[(entryId, JiraConfigKeys.Email)] = "me@example.com";
		_strings[(entryId, JiraConfigKeys.VariableKey)] = key;
		_secrets[(entryId, JiraConfigKeys.ApiToken)] = "token";

		foreach (var (name, value) in watch ?? new Dictionary<string, string?>())
		{
			_strings[(entryId, name)] = value;
		}

		return entryId;
	}

	public Task<IReadOnlyList<ConfigEntrySnapshot>> GetEntriesAsync(CancellationToken cancellationToken = default)
	{
		return Task.FromResult<IReadOnlyList<ConfigEntrySnapshot>>([.. _entries]);
	}

	public Task<string?> GetStringAsync(Guid entryId, string key, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(_strings.GetValueOrDefault((entryId, key)));
	}

	public Task<string?> GetSecretAsync(Guid entryId, string key, CancellationToken cancellationToken = default)
	{
		return Task.FromResult<string?>(_secrets.GetValueOrDefault((entryId, key)));
	}

	public Task SetStringAsync(Guid entryId, string key, string? value, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}

	public Task SetSecretAsync(Guid entryId, string key, string value, CancellationToken cancellationToken = default)
	{
		throw new NotSupportedException();
	}
}

internal sealed class FakeHostBrowser : IHostBrowser
{
	public HostBrowserOpenResult Result { get; set; } = HostBrowserOpenResult.Opened;

	public ConcurrentQueue<Uri> Opened { get; } = new();

	public bool IsSupported => true;

	public Task<HostBrowserOpenResult> OpenAsync(Uri url, CancellationToken cancellationToken = default)
	{
		Opened.Enqueue(url);
		return Task.FromResult(Result);
	}
}

internal sealed class FakeJiraVariables : IVariableApi
{
	private readonly Lock _gate = new();
	private readonly List<VariableHandle> _variables = [];

	public void Add(VariableHandle variable)
	{
		lock (_gate)
		{
			_variables.Add(variable);
		}
	}

	public Task<IReadOnlyList<VariableHandle>> GetAllAsync()
	{
		lock (_gate)
		{
			return Task.FromResult<IReadOnlyList<VariableHandle>>([.. _variables]);
		}
	}

	public Task DeleteAsync(Guid variableId)
	{
		lock (_gate)
		{
			_variables.RemoveAll(variable => variable.Id == variableId);
		}

		return Task.CompletedTask;
	}

	public Task RequestRefreshAsync(CancellationToken cancellationToken = default)
	{
		return Task.CompletedTask;
	}

	public Task<VariableHandle?> GetByNameAsync(string name)
	{
		throw new NotSupportedException();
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
}
