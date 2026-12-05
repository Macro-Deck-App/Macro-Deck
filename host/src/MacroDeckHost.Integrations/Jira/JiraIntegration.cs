using System.Collections.Concurrent;
using System.Globalization;
using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Integrations.Jira.Actions;
using MacroDeckHost.Integrations.Jira.Configuration;
using MacroDeckHost.Integrations.Jira.Connections;
using MacroDeckHost.Integrations.Jira.Protocol;
using MacroDeckHost.Integrations.Jira.State;
using MacroDeckHost.Integrations.Jira.Variables;
using MacroDeckHost.Integrations.Jira.Widgets;
using Serilog;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.Jira;

namespace MacroDeckHost.Integrations.Jira;

[MacroDeckIntegration]
public sealed partial class JiraIntegration
	: IIntegration, IVariableProvider, IConfigFlowProvider, IIntegrationIconProvider, IWidgetTypeProvider,
		IUiProvider, IConfigEntryLifecycle, IJiraActionTarget
{
	public const string IntegrationId = JiraWidgetType.OwnerId;

	internal const int MaximumKeyLength = JiraVariables.MaximumKeyLength;

	private const string FallbackKey = "site";

	private static readonly ILogger _logger = IntegrationLog.For<JiraIntegration>(IntegrationId);

	private static readonly byte[] _icon = LoadIcon();

	private static readonly IReadOnlyList<VariableDefinition> _templateVariables = JiraVariables.Template();

	private static readonly string[] _nullableString = ["string", "null"];

	private readonly Func<JiraConnectionSettings, IJiraClient> _clientFactory;
	private readonly TimeProvider _time;

	private readonly JiraHub _hub = new();
	private readonly JiraUiProvider _ui;
	private readonly ConcurrentDictionary<Guid, string> _pendingKeys = new();

	private IIntegrationContext? _context;
	private volatile IReadOnlyList<JiraInstance> _instances = [];

	private volatile IReadOnlyDictionary<string, JiraVariableRef> _variableIndex =
		new Dictionary<string, JiraVariableRef>();

	public JiraIntegration()
		: this(settings => new JiraClient(settings), TimeProvider.System)
	{
	}

	internal JiraIntegration(Func<JiraConnectionSettings, IJiraClient> clientFactory, TimeProvider time)
	{
		_clientFactory = clientFactory;
		_time = time;
		_ui = new JiraUiProvider(_hub, () => _context?.UiResources, time);
		_hub.DemandAdded += (_, entryId) => Instance(entryId)?.RequestPoll();
		Actions = JiraActions.Create(this);
	}

	public string Id => IntegrationId;

	public LocalizedText Name => "Jira Cloud";

	public string Version => "1.0.0";

	public bool IsInitialized { get; private set; }

	public IReadOnlyList<IActionDefinition> Actions { get; }

	public string IconMimeType => "image/svg+xml";

	public bool AllowsMultipleConfigurations => true;

	public bool VariablesDependOnConfiguration => true;

	public IReadOnlyList<VariableDefinition> Variables
		=> [.. _instances.SelectMany(instance => JiraVariables.Declare(instance.Snapshot))];

	public IReadOnlyList<VariableDefinition> DeclaredVariables
		=> Variables is { Count: > 0 } provided ? provided : _templateVariables;

	public IReadOnlyList<JiraSnapshot> Snapshots => [.. _instances.Select(instance => instance.Snapshot)];

	public IReadOnlyList<UiSurfaceDeclaration> Surfaces => _ui.Surfaces;

	IHostBrowser IJiraActionTarget.Browser => _context?.Browser ?? UnsupportedHostBrowser.Instance;

	IUserVariableApi? IJiraActionTarget.UserVariables => _context?.UserVariables;

	IVariableApi? IJiraActionTarget.Variables => _context?.Variables;

	internal IJiraInstances Instances => _hub;

	public byte[] GetIcon()
	{
		return _icon;
	}

	public IConfigFlow CreateConfigFlow()
	{
		return new JiraConfigFlow(_clientFactory);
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
		await ReloadConfigurationsAsync(CancellationToken.None);
		IsInitialized = true;
		_hub.Announce();
	}

	public async Task ShutdownAsync()
	{
		IsInitialized = false;
		_hub.UseBrowser(null);
		await ReplaceInstancesAsync([]);
	}

	public Task InitializeAsync(IWidgetTypeProviderContext context, CancellationToken cancellationToken = default)
	{
		ArgumentNullException.ThrowIfNull(context);
		return context.RegisterWidgetTypeAsync(WidgetType(), cancellationToken);
	}

	public IReadOnlyList<WidgetTypeDescriptor> GetWidgetTypes()
	{
		return [WidgetType()];
	}

	public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
	{
		if (!_variableIndex.TryGetValue(localId, out var reference))
		{
			return ValueTask.FromResult(VariableReading.Unavailable);
		}

		return ValueTask.FromResult(JiraVariables.Read(_hub.Find(reference.EntryId), reference, _time.GetUtcNow()));
	}

	public async Task ReloadConfigurationsAsync(CancellationToken cancellationToken)
	{
		if (_context is not { } context)
		{
			return;
		}

		var entries = await context.Config.GetEntriesAsync(cancellationToken);
		var usedKeys = new HashSet<string>(StringComparer.Ordinal);
		var instances = new List<JiraInstance>(entries.Count);
		var previous = _instances;

		foreach (var entry in entries)
		{
			var settings = await ReadSettingsAsync(context.Config, entry.Id, cancellationToken);
			if (settings is null)
			{
				_logger.Warning("Jira config entry {EntryId} has no valid site; skipping", entry.Id);
				continue;
			}

			var watch = await ReadWatchAsync(context.Config, entry.Id, cancellationToken);
			var storedKey = await context.Config.GetStringAsync(entry.Id,
				JiraConfigKeys.VariableKey,
				cancellationToken);
			var key = storedKey is { Length: > 0 and <= MaximumKeyLength } && usedKeys.Add(storedKey)
				? storedKey
				: UniqueKey(entry.Title, usedKeys);
			var entryId = entry.Id.ToString("D");

			var unchanged = previous.FirstOrDefault(candidate
				=> candidate.Snapshot.EntryId == entryId
				&& candidate.Snapshot.Title == entry.Title
				&& candidate.Snapshot.VariableKey == key
				&& candidate.Settings == settings
				&& candidate.Watch.Equals(watch));
			if (unchanged is not null)
			{
				instances.Add(unchanged);
				continue;
			}

			JiraInstance? created = null;
			created = new JiraInstance(entryId,
				entry.Title,
				key,
				settings,
				watch,
				_clientFactory(settings),
				() => _hub.DemandsFor(entryId),
				snapshot => Publish(created!, snapshot));
			instances.Add(created);
		}

		await ReplaceInstancesAsync(instances);
	}

	IJiraClient? IJiraActionTarget.ClientFor(string entryId)
	{
		return Instance(entryId)?.Client;
	}

	void IJiraActionTarget.Refresh(string entryId)
	{
		Instance(entryId)?.RequestPoll();
	}

	internal static WidgetTypeDescriptor WidgetType()
	{
		return new WidgetTypeDescriptor(JiraWidgetType.LocalId,
			Strings.Widget.Name(),
			Strings.Widget.Description(),
			DefaultWidgetData,
			WidgetDataSchema,
			true)
		{
			AppearanceProperties = [WidgetAppearanceProperty.BackgroundColor]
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

	private static string DefaultWidgetData
		=> JsonSerializer.Serialize(new Dictionary<string, object>
		{
			[JiraWidgetType.InstanceKey] = string.Empty,
			[JiraWidgetType.DisplayNameKey] = string.Empty,
			[JiraWidgetType.ViewKey] = JiraWidgetType.AssignedView,
			[JiraWidgetType.QueryKey] = string.Empty,
			[JiraWidgetType.JqlKey] = string.Empty,
			[JiraWidgetType.IssueKeyKey] = string.Empty,
			[JiraWidgetType.BoardKey] = string.Empty
		});

	private static string WidgetDataSchema
		=> JsonSerializer.Serialize(new Dictionary<string, object>
		{
			["type"] = "object",
			["properties"] = new Dictionary<string, object>
			{
				[JiraWidgetType.InstanceKey] = new { type = "string" },
				[JiraWidgetType.DisplayNameKey] = new { type = "string" },
				[JiraWidgetType.ViewKey] = new { type = "string", @enum = JiraWidgetType.Views },
				[JiraWidgetType.QueryKey] = new { type = "string" },
				[JiraWidgetType.JqlKey] = new { type = "string" },
				[JiraWidgetType.IssueKeyKey] = new { type = "string" },
				[JiraWidgetType.BoardKey] = new { type = "string" },
				[JiraWidgetType.BackgroundColorKey] = new
				{
					type = _nullableString, description = "#rrggbb or transparent"
				}
			}
		});

	private JiraInstance? Instance(string entryId)
	{
		return _instances.FirstOrDefault(candidate
			=> string.Equals(candidate.Snapshot.EntryId, entryId, StringComparison.Ordinal));
	}

	private void Publish(JiraInstance source, JiraSnapshot snapshot)
	{
		if (!_instances.Contains(source))
		{
			return;
		}

		_hub.Update(snapshot);
		RequestVariableRefresh();
	}

	private async Task ReplaceInstancesAsync(IReadOnlyList<JiraInstance> instances)
	{
		var previous = _instances;
		_instances = instances;
		_variableIndex = JiraVariables.Index(instances.Select(instance => instance.Snapshot));
		_hub.Replace([.. instances.Select(instance => instance.Snapshot)]);

		foreach (var instance in previous.Where(instance => !instances.Contains(instance)))
		{
			await instance.DisposeAsync();
		}

		foreach (var instance in instances)
		{
			instance.Start();
		}

		RequestVariableRefresh();
	}

	private void RequestVariableRefresh()
	{
		if (_context is { } context)
		{
			_ = context.Variables.RequestRefreshAsync();
		}
	}

	private static async Task<JiraConnectionSettings?> ReadSettingsAsync(
		IIntegrationConfig config,
		Guid entryId,
		CancellationToken cancellationToken)
	{
		var site = JiraSite.TryBuild(await config.GetStringAsync(entryId, JiraConfigKeys.Site, cancellationToken));
		if (site is null)
		{
			return null;
		}

		var email = await config.GetStringAsync(entryId, JiraConfigKeys.Email, cancellationToken);
		var token = await config.GetSecretAsync(entryId, JiraConfigKeys.ApiToken, cancellationToken);
		return new JiraConnectionSettings(site, email?.Trim() ?? string.Empty, token ?? string.Empty);
	}

	private static async Task<JiraWatchSettings> ReadWatchAsync(
		IIntegrationConfig config,
		Guid entryId,
		CancellationToken cancellationToken)
	{
		return JiraWatchSettings.Read(await config.GetStringAsync(entryId, JiraConfigKeys.Queries, cancellationToken),
			await config.GetStringAsync(entryId, JiraConfigKeys.Issues, cancellationToken),
			await config.GetStringAsync(entryId, JiraConfigKeys.Board, cancellationToken),
			await config.GetStringAsync(entryId, JiraConfigKeys.BoardNames, cancellationToken),
			await config.GetStringAsync(entryId, JiraConfigKeys.RefreshInterval, cancellationToken));
	}

	private static string Truncate(string value, int length)
	{
		return value.Length <= length ? value : value[..length].TrimEnd('_');
	}

	private static byte[] LoadIcon()
	{
		var assembly = typeof(JiraIntegration).Assembly;
		using var stream = assembly.GetManifestResourceStream(
			$"{typeof(JiraIntegration).Namespace}.Icons.{JiraWidgetIcons.IconFolder}.logo.svg")!;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		return memory.ToArray();
	}
}
