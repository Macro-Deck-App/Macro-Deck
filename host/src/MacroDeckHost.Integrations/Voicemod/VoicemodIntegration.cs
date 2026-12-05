using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Issues;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Integrations.Voicemod.Actions;
using MacroDeckHost.Integrations.Voicemod.Configuration;
using MacroDeckHost.Integrations.Voicemod.Connections;
using MacroDeckHost.Integrations.Voicemod.Protocol;
using MacroDeckHost.Integrations.Voicemod.State;
using MacroDeckHost.Integrations.Voicemod.Variables;
using MacroDeckHost.Localization;
using Serilog;

namespace MacroDeckHost.Integrations.Voicemod;

[MacroDeckIntegration(Platforms = MacroDeckPlatform.Windows | MacroDeckPlatform.MacOs)]
public sealed class VoicemodIntegration
	: IIntegration,
		IConfigFlowProvider,
		IVariableProvider,
		IIntegrationIconProvider,
		IIntegrationIssueProvider,
		IDisposable
{
	public const string IntegrationId = "app.macro-deck.voicemod";

	internal const string AuthenticationIssueId = "authentication-failed";

	private static readonly ILogger _logger = IntegrationLog.For<VoicemodIntegration>(IntegrationId);
	private static readonly byte[] _icon = LoadIcon();

	private readonly Func<IVoicemodClient> _clientFactory;
	private readonly TimeSpan? _reconnectDelay;

	private volatile VoicemodConnection? _connection;
	private IVariableApi? _variables;
	private IWidgetApi? _widgets;

	public VoicemodIntegration()
		: this(() => new VoicemodClient())
	{
	}

	internal VoicemodIntegration(Func<IVoicemodClient> clientFactory, TimeSpan? reconnectDelay = null)
	{
		_clientFactory = clientFactory;
		_reconnectDelay = reconnectDelay;
		Actions = VoicemodActions.Create(() => _connection);
	}

	public string Id => IntegrationId;

	public LocalizedText Name => "Voicemod";

	public string Version => "1.0.0";

	public bool IsInitialized { get; private set; }

	public IReadOnlyList<IActionDefinition> Actions { get; }

	public IReadOnlyList<VariableDefinition> Variables => VoicemodVariables.All;

	public string IconMimeType => "image/png";

	public bool AllowsMultipleConfigurations => false;

	internal VoicemodConnection? Connection => _connection;

	public byte[] GetIcon()
	{
		return _icon;
	}

	public IConfigFlow CreateConfigFlow()
	{
		return new VoicemodConfigFlow(_clientFactory);
	}

	public async Task InitializeAsync(IIntegrationContext context)
	{
		IntegrationHttp.Use(context.Http);
		_variables = context.Variables;
		_widgets = context.Widgets;
		Stop();

		var entries = await context.Config.GetEntriesAsync();
		var clientKey = entries.Count > 0
			? await context.Config.GetSecretAsync(entries[0].Id, VoicemodConfigKeys.ClientKey)
			: null;

		if (string.IsNullOrEmpty(clientKey))
		{
			_logger.Information("Voicemod has no configured API key; skipping connection");
		}
		else
		{
			var connection = new VoicemodConnection(_clientFactory,
				clientKey,
				OnStateChanged,
				OnSoundsChanged,
				_reconnectDelay);
			_connection = connection;
			connection.Start();
		}

		IsInitialized = true;
	}

	public Task ShutdownAsync()
	{
		Stop();
		IsInitialized = false;
		return Task.CompletedTask;
	}

	public void Dispose()
	{
		Stop();
	}

	public ValueTask<VariableReading> ReadAsync(string localId, CancellationToken cancellationToken = default)
	{
		return ValueTask.FromResult(VoicemodVariables.Read(localId,
			_connection?.State ?? VoicemodState.Disconnected));
	}

	public Task<IReadOnlyList<IntegrationIssue>> GetIssuesAsync(CancellationToken cancellationToken = default)
	{
		IReadOnlyList<IntegrationIssue> issues = _connection?.NeedsAuthentication == true
			?
			[
				new IntegrationIssue
				{
					Id = AuthenticationIssueId,
					Title = AppStrings.Integrations.Voicemod.Issues.ApiKeyRejectedTitle(),
					Description = AppStrings.Integrations.Voicemod.Issues.ApiKeyRejectedDescription(),
					Severity = IntegrationIssueSeverity.Error,
					ActionLabel = AppStrings.Integrations.Voicemod.Issues.OpenSetupActionLabel()
				}
			]
			: [];

		return Task.FromResult(issues);
	}

	public Task<IssueResolution> ResolveIssueAsync(string issueId, CancellationToken cancellationToken = default)
	{
		return Task.FromResult(issueId == AuthenticationIssueId
			? IssueResolution.Ok(followUp: IssueResolutionFollowUp.StartConfigFlow)
			: IssueResolution.Failed(AppStrings.Integrations.Issues.UnknownIssue()));
	}

	private void OnStateChanged()
	{
		_ = _variables?.RequestRefreshAsync();
	}

	private void OnSoundsChanged()
	{
		_ = _widgets?.InvalidateIconAsync(VoicemodActions.PlaySoundId);
	}

	private void Stop()
	{
		var connection = _connection;
		_connection = null;
		connection?.Dispose();
	}

	private static byte[] LoadIcon()
	{
		var assembly = typeof(VoicemodIntegration).Assembly;
		var name = assembly.GetManifestResourceNames()
			.First(n => n.EndsWith("voicemod-icon.png", StringComparison.Ordinal));
		using var stream = assembly.GetManifestResourceStream(name)!;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		return memory.ToArray();
	}
}
