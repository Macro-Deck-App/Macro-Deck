using System.Collections.Concurrent;
using System.Globalization;
using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Integrations.GitHub.Actions;
using MacroDeckHost.Integrations.GitHub.Auth;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Events;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using MacroDeckHost.Integrations.GitHub.Variables;
using MacroDeckHost.Integrations.GitHub.Widgets;
using Serilog;

namespace MacroDeckHost.Integrations.GitHub;

[MacroDeckIntegration]
public sealed partial class GitHubIntegration
	: IIntegration, IVariableProvider, IConfigFlowProvider, IIntegrationIconProvider, IWidgetTypeProvider,
		IUiProvider, IConfigEntryLifecycle, IEventProvider, IGitHubActionTarget, IDisposable
{
	public const string IntegrationId = GitHubWidgetKeys.OwnerId;

	internal const int MaximumKeyLength = GitHubVariables.MaximumKeyLength;

	private const string FallbackKey = "github";

	private static readonly ILogger _logger = IntegrationLog.For<GitHubIntegration>(IntegrationId);

	private static readonly byte[] _icon = LoadIcon();

	private static readonly IReadOnlyList<VariableDefinition> _templateVariables = GitHubVariables.Template();

	private readonly Func<GitHubConnectionSettings, IGitHubClient> _clientFactory;
	private readonly Func<IGitHubStatusClient> _statusClientFactory;
	private readonly TimeProvider _time;

	private readonly GitHubHub _hub = new();
	private readonly GitHubUiProvider _ui;
	private readonly GitHubTriggers _triggers;
	private readonly GitHubDemandSet _variableDemands;
	private readonly ConcurrentDictionary<Guid, string> _pendingKeys = new();

	private IIntegrationContext? _context;
	private GitHubStatusPoller? _statusPoller;
	private volatile IReadOnlyList<GitHubAccount> _accounts = [];

	private volatile IReadOnlyDictionary<string, GitHubVariableRef> _variableIndex =
		new Dictionary<string, GitHubVariableRef>();

	public GitHubIntegration()
		: this(settings => new GitHubClient(settings.Endpoints, settings.Token),
			() => new GitHubStatusClient(),
			TimeProvider.System)
	{
	}

	internal GitHubIntegration(
		Func<GitHubConnectionSettings, IGitHubClient> clientFactory,
		Func<IGitHubStatusClient> statusClientFactory,
		TimeProvider time)
	{
		_clientFactory = clientFactory;
		_statusClientFactory = statusClientFactory;
		_time = time;
		_ui = new GitHubUiProvider(_hub, () => _context?.UiResources, ClientFor, Refresh);
		_triggers = new GitHubTriggers(_hub, time);
		_variableDemands = new GitHubDemandSet(_hub);
		_hub.DemandAdded += (_, entryId) => OnDemandAdded(entryId);
		_hub.Changed += (_, _) => RequestVariableRefresh();
		Actions = GitHubActions.Create(this);
	}

	public string Id => IntegrationId;

	public LocalizedText Name => "GitHub";

	public string Version => "1.0.0";

	public bool IsInitialized { get; private set; }

	public IReadOnlyList<IActionDefinition> Actions { get; }

	public string IconMimeType => "image/svg+xml";

	public bool AllowsMultipleConfigurations => true;

	public bool VariablesDependOnConfiguration => true;

	public IReadOnlyList<VariableDefinition> Variables
		=> [.. _accounts.SelectMany(account => GitHubVariables.Declare(account.Snapshot, _hub))];

	public IReadOnlyList<VariableDefinition> DeclaredVariables
		=> Variables is { Count: > 0 } provided ? provided : _templateVariables;

	public IReadOnlyList<EventDefinition> EventDefinitions => GitHubEventDefinitions.All;

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces => _ui.Surfaces;

	IReadOnlyList<GitHubAccountSnapshot> IGitHubActionTarget.Accounts => _hub.Accounts;

	IHostBrowser IGitHubActionTarget.Browser => _context?.Browser ?? UnsupportedHostBrowser.Instance;

	IUserVariableApi? IGitHubActionTarget.UserVariables => _context?.UserVariables;

	IVariableApi? IGitHubActionTarget.Variables => _context?.Variables;

	internal GitHubHub Hub => _hub;

	internal GitHubTriggers Triggers => _triggers;

	public byte[] GetIcon()
	{
		return _icon;
	}

	public IConfigFlow CreateConfigFlow()
	{
		return new GitHubConfigFlow(_clientFactory, () => new GitHubDeviceFlowClient(), Task.Delay);
	}

	public Task<IUiSession?> CreateSessionAsync(UiSessionRequest request, CancellationToken cancellationToken)
	{
		return _ui.CreateSessionAsync(request, cancellationToken);
	}

	public async Task InitializeAsync(IIntegrationContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		IntegrationHttp.Use(context.Http);
		_context = context;
		_hub.UseBrowser(context.Browser);
		_statusPoller = new GitHubStatusPoller(_statusClientFactory(), _hub, _time);
		_statusPoller.Start();
		await ReloadConfigurationsAsync(CancellationToken.None);
		_triggers.Attach(context.Events);
		IsInitialized = true;
		_hub.Announce();
	}

	public async Task ShutdownAsync()
	{
		IsInitialized = false;
		_triggers.Attach(null);
		_hub.UseBrowser(null);
		await ReplaceAccountsAsync([]);
		if (_statusPoller is { } poller)
		{
			_statusPoller = null;
			await poller.DisposeAsync();
		}
	}

	public void Dispose()
	{
		_triggers.Dispose();
		_variableDemands.Dispose();
		if (_statusPoller is { } poller)
		{
			_statusPoller = null;
			_ = poller.DisposeAsync().AsTask();
		}
	}

	public async Task InitializeAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);

		foreach (var descriptor in GetWidgetTypes())
		{
			await context.RegisterWidgetTypeAsync(descriptor, cancellationToken);
		}
	}

	public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes()
	{
		return [.. GitHubWidgetDefinitions.All.Select(definition => definition.Descriptor())];
	}

	public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(_variableIndex.TryGetValue(localId, out var reference)
			? GitHubVariables.Read(_hub, reference, DateOnly.FromDateTime(_time.GetLocalNow().DateTime))
			: VariableReading.Unavailable);
	}

	public async Task ReloadConfigurationsAsync(CancellationToken cancellationToken)
	{
		if (_context is not { } context)
		{
			return;
		}

		var entries = await context.Config.GetEntriesAsync(cancellationToken);
		var usedKeys = new HashSet<string>(StringComparer.Ordinal);
		var accounts = new List<GitHubAccount>(entries.Count);
		var previous = _accounts;

		foreach (var entry in entries)
		{
			var settings = await ReadSettingsAsync(context.Config, entry.Id, cancellationToken);
			if (settings is null)
			{
				_logger.Warning("GitHub config entry {EntryId} has no token; skipping", entry.Id);
				continue;
			}

			var storedKey = await context.Config.GetStringAsync(entry.Id,
				GitHubConfigKeys.VariableKey,
				cancellationToken);
			var key = storedKey is { Length: > 0 and <= MaximumKeyLength } && usedKeys.Add(storedKey)
				? storedKey
				: UniqueKey(entry.Title, usedKeys);
			var entryId = entry.Id.ToString("D");

			var unchanged = previous.FirstOrDefault(candidate
				=> candidate.EntryId == entryId
				&& candidate.Snapshot.Title == entry.Title
				&& candidate.Snapshot.VariableKey == key
				&& candidate.Settings == settings);
			if (unchanged is not null)
			{
				accounts.Add(unchanged);
				continue;
			}

			accounts.Add(new GitHubAccount(Snapshot(entryId, entry.Title, key, settings),
				settings,
				_clientFactory(settings.Connection),
				_hub,
				_time));
		}

		await ReplaceAccountsAsync(accounts);
	}

	IGitHubClient? IGitHubActionTarget.ClientFor(string entryId)
	{
		return ClientFor(entryId);
	}

	void IGitHubActionTarget.Refresh(string entryId, GitHubDemand? demand)
	{
		Refresh(entryId, demand);
	}

	void IGitHubActionTarget.RefreshWhere(string entryId, Func<GitHubDemand, bool> predicate)
	{
		foreach (var demand in _hub.DemandsFor(entryId).Where(predicate))
		{
			Refresh(entryId, demand);
		}

		Refresh(entryId, null);
	}

	internal static GitHubAccountSnapshot Snapshot(
		string entryId,
		string title,
		string variableKey,
		GitHubAccountSettings settings)
	{
		ArgumentNullException.ThrowIfNull(settings);

		return new GitHubAccountSnapshot
		{
			EntryId = entryId,
			Title = title,
			VariableKey = variableKey,
			Endpoints = settings.Endpoints,
			Login = settings.Login,
			TokenKind = settings.TokenKind,
			Scopes = settings.Scopes,
			Repositories = settings.Repositories,
			Workflows = settings.Workflows
		};
	}

	internal static string UniqueKey(string title, HashSet<string> used)
	{
		var baseKey = Truncate(ConfigurationIdentityAllocator.Sanitize(title), MaximumKeyLength);
		if (baseKey.Length == 0)
		{
			baseKey = FallbackKey;
		}

		var key = baseKey;
		var suffix = 2;
		while (!used.Add(key))
		{
			var tail = "_" + suffix.ToString(CultureInfo.InvariantCulture);
			key = Truncate(baseKey, MaximumKeyLength - tail.Length) + tail;
			suffix++;
		}

		return key;
	}

	private IGitHubClient? ClientFor(string entryId)
	{
		return Account(entryId)?.Client;
	}

	private void Refresh(string entryId, GitHubDemand? demand)
	{
		Account(entryId)?.RequestPoll(demand);
	}

	private GitHubAccount? Account(string entryId)
	{
		return _accounts.FirstOrDefault(candidate
			=> string.Equals(candidate.EntryId, entryId, StringComparison.Ordinal));
	}

	private void OnDemandAdded(string entryId)
	{
		if (string.Equals(entryId, GitHubHub.GlobalEntryId, StringComparison.Ordinal))
		{
			_statusPoller?.RequestPoll();
			return;
		}

		Account(entryId)?.RequestPoll();
	}

	private async Task ReplaceAccountsAsync(IReadOnlyList<GitHubAccount> accounts)
	{
		var previous = _accounts;
		_accounts = accounts;
		var snapshots = accounts.Select(account => account.Snapshot).ToList();
		_variableIndex = GitHubVariables.Index(snapshots);
		_hub.Replace(snapshots);

		foreach (var account in previous.Where(account => !accounts.Contains(account)))
		{
			await account.DisposeAsync();
		}

		_variableDemands.Set(snapshots.SelectMany(snapshot
			=> GitHubVariables.Demands(snapshot).Select(demand => (snapshot.EntryId, demand))));
		_triggers.Recompute();

		foreach (var account in accounts)
		{
			account.Start();
		}

		RequestVariableRefresh();
	}

	private void RequestVariableRefresh()
	{
		if (_context is { } context && IsInitialized)
		{
			_ = context.Variables.RequestRefreshAsync();
		}
	}

	private static async Task<GitHubAccountSettings?> ReadSettingsAsync(
		IIntegrationConfig config,
		Guid entryId,
		CancellationToken cancellationToken)
	{
		var token = await config.GetSecretAsync(entryId, GitHubConfigKeys.Token, cancellationToken);
		if (string.IsNullOrWhiteSpace(token))
		{
			return null;
		}

		var endpoints = GitHubEndpoints.FromStored(await config.GetStringAsync(entryId,
			GitHubConfigKeys.EnterpriseUrl,
			cancellationToken));
		var repositories = await config.GetStringAsync(entryId, GitHubConfigKeys.Repositories, cancellationToken);
		var workflows = await config.GetStringAsync(entryId, GitHubConfigKeys.Workflows, cancellationToken);

		return new GitHubAccountSettings
		{
			Connection = new GitHubConnectionSettings(endpoints, token.Trim()),
			Login = await config.GetStringAsync(entryId, GitHubConfigKeys.Login, cancellationToken),
			Scopes = GitHubGrantedScopes.Parse(await config.GetStringAsync(entryId,
				GitHubConfigKeys.Scopes,
				cancellationToken)),
			TokenKind = GitHubTokenKinds.Parse(await config.GetStringAsync(entryId,
				GitHubConfigKeys.TokenKind,
				cancellationToken)),
			Repositories = GitHubAccountSettings.ParseRepositories(repositories, out _) ?? [],
			Workflows = GitHubAccountSettings.ParseWorkflows(workflows, out _) ?? [],
			RefreshMultiplier = GitHubAccountSettings.ParseMultiplier(await config.GetStringAsync(entryId,
				GitHubConfigKeys.RefreshMultiplier,
				cancellationToken))
		};
	}

	private static string Truncate(string value, int length)
	{
		return value.Length <= length ? value : value[..length].TrimEnd('_');
	}

	private static byte[] LoadIcon()
	{
		var assembly = typeof(GitHubIntegration).Assembly;
		using var stream = assembly.GetManifestResourceStream(
			$"{typeof(GitHubIntegration).Namespace}.Icons.{GitHubWidgetIcons.IconFolder}.logo.svg")!;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		return memory.ToArray();
	}
}
