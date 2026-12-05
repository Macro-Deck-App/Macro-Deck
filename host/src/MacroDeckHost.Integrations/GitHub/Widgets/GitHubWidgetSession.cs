using System.Text.Json;
using MacroDeck.Sdk.Links;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Ui;
using MacroDeck.Ui.Dsl;
using MacroDeck.Ui.Model.Events;
using MacroDeck.Ui.Model.Nodes;
using MacroDeck.Ui.Model.Patches;
using MacroDeck.Ui.Model.Surfaces;
using MacroDeck.Ui.Runtime;
using MacroDeck.Ui.Widgets;
using MacroDeckHost.Integrations.GitHub.Configuration;
using MacroDeckHost.Integrations.GitHub.Connections;
using MacroDeckHost.Integrations.GitHub.Protocol;
using MacroDeckHost.Integrations.GitHub.State;
using Serilog;

namespace MacroDeckHost.Integrations.GitHub.Widgets;

internal sealed class GitHubWidgetSession : IUiSession
{
	private static readonly ILogger _logger = IntegrationLog.For<GitHubWidgetSession>(GitHubIntegration.IntegrationId);

	private readonly IGitHubWidgetDefinition _definition;
	private readonly JsonElement _data;
	private readonly string? _accountId;
	private readonly GitHubHub _hub;
	private readonly Func<string, IGitHubClient?> _clients;
	private readonly Action<string, GitHubDemand?> _refresh;
	private readonly GitHubDemandSet _demands;
	private readonly UiState<GitHubWidgetState> _state;
	private readonly UiState<GitHubWidgetIcons> _icons;
	private readonly UiView _view;
	private readonly Lock _sync = new();

	private Func<IUiResourceRegistry?>? _pendingIcons;
	private IUiEventOrigin? _origin;
	private bool _disposed;

	public GitHubWidgetSession(
		UiSurface surface,
		IGitHubWidgetDefinition definition,
		GitHubHub hub,
		Func<string, IGitHubClient?> clients,
		Action<string, GitHubDemand?> refresh,
		GitHubWidgetIcons icons,
		Func<IUiResourceRegistry?>? pendingIcons)
	{
		ArgumentNullException.ThrowIfNull(surface);
		ArgumentNullException.ThrowIfNull(definition);
		ArgumentNullException.ThrowIfNull(hub);

		_definition = definition;
		_data = UiWidgetSurface.Data(surface);
		_accountId = GitHubWidgetData.String(_data, GitHubWidgetKeys.AccountKey);
		_hub = hub;
		_clients = clients;
		_refresh = refresh;
		_pendingIcons = pendingIcons;
		_demands = new GitHubDemandSet(hub);
		_icons = new UiState<GitHubWidgetIcons>(icons);
		_state = new UiState<GitHubWidgetState>(Resolve(out _));
		_view = new UiView(surface,
			definition.BuildView(new GitHubWidgetViewContext(_data,
				_state,
				_icons,
				new GitHubWidgetCommands(Open, Run),
				UiWidgetSafeArea.RadiusOf(surface),
				GitHubWidgetData.Background(_data))));
		_view.Changed += (_, _) => Changed?.Invoke(this, EventArgs.Empty);
		_view.HandlerFaulted += (_, fault)
			=> Faulted?.Invoke(this, new UiSessionFaultedEventArgs(fault.Exception.Message, fault.Exception));

		_hub.Changed += OnHubChanged;
		Refresh();
	}

	public event EventHandler? Changed;

	public event EventHandler<UiSessionFaultedEventArgs>? Faulted;

	public UiTree BuildTree()
	{
		return _view.Tree;
	}

	public IReadOnlyList<UiPatch> DrainPatches()
	{
		return _view.DrainPatches();
	}

	public void Dispatch(UiEvent uiEvent)
	{
		Deliver(uiEvent, null);
	}

	public void Dispatch(UiEvent uiEvent, IUiEventOrigin origin)
	{
		Deliver(uiEvent, origin);
	}

	public ValueTask DisposeAsync()
	{
		_hub.Changed -= OnHubChanged;
		lock (_sync)
		{
			_disposed = true;
		}

		_demands.Dispose();
		_view.Dispose();
		return ValueTask.CompletedTask;
	}

	private void Deliver(UiEvent uiEvent, IUiEventOrigin? origin)
	{
		lock (_sync)
		{
			_origin = origin;
			try
			{
				_view.Dispatch(uiEvent);
			}
			finally
			{
				_origin = null;
			}
		}
	}

	private void OnHubChanged(object? sender, EventArgs args)
	{
		Refresh();
	}

	private GitHubWidgetState Resolve(out IReadOnlyList<(string EntryId, GitHubDemand Demand)> wanted)
	{
		var account = _definition.UsesAccount ? _hub.FindOrFirst(_accountId) : null;
		var demands = _definition.UsesAccount && account is null ? [] : _definition.Demands(_data, account);
		var entryId = _definition.UsesAccount ? account?.EntryId : GitHubHub.GlobalEntryId;
		wanted = entryId is null ? [] : [.. demands.Select(demand => (entryId, demand))];
		return GitHubWidgetState.Resolve(_definition, account, demands, _hub, _accountId is not null);
	}

	private void Refresh()
	{
		IReadOnlyList<(string EntryId, GitHubDemand Demand)> wanted;
		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			var next = Resolve(out wanted);
			if (next != _state.Value)
			{
				using (_view.Batch())
				{
					_state.Set(next);
				}
			}

			if (_pendingIcons?.Invoke() is { } registry)
			{
				_pendingIcons = null;
				_ = ResolveIconsAsync(registry);
			}
		}

		// Subscribing raises the hub event synchronously, so it runs outside this session lock.
		_demands.Set(wanted);
	}

	private UiEventOutcome Open(Uri? url)
	{
		if (url is null || url.Scheme != Uri.UriSchemeHttps && url.Scheme != Uri.UriSchemeHttp)
		{
			return UiEventOutcome.Rejected("Nothing to open.");
		}

		_ = OpenAsync(url, _origin);
		return UiEventOutcome.Accepted;
	}

	private UiEventOutcome Run(Func<IGitHubClient, CancellationToken, Task> work, GitHubDemand? refresh)
	{
		var account = _state.Value.Account;
		if (account is null || _clients(account.EntryId) is not { } client)
		{
			return UiEventOutcome.Rejected("No GitHub account to act on.");
		}

		_ = RunAsync(work, client, account.EntryId, refresh, _origin);
		return UiEventOutcome.Accepted;
	}

	private async Task RunAsync(
		Func<IGitHubClient, CancellationToken, Task> work,
		IGitHubClient client,
		string entryId,
		GitHubDemand? refresh,
		IUiEventOrigin? origin)
	{
		try
		{
			await work(client, CancellationToken.None).ConfigureAwait(false);
			_refresh(entryId, refresh);
		}
		catch (GitHubException exception)
		{
			_logger.Warning(exception, "A GitHub widget command failed");
			if (origin is not null)
			{
				await origin.ReportFailureAsync(GitHubText.Failure(exception.Kind)).ConfigureAwait(false);
			}
		}
	}

	private async Task OpenAsync(Uri url, IUiEventOrigin? origin)
	{
		var result = await _hub.OpenAsync(url, CancellationToken.None).ConfigureAwait(false);
		if (result == HostBrowserOpenResult.Opened || origin is null)
		{
			return;
		}

		await origin.ReportFailureAsync(GitHubText.Browser(result)).ConfigureAwait(false);
	}

	private async Task ResolveIconsAsync(IUiResourceRegistry registry)
	{
		var icons = await GitHubWidgetIcons.ResolveAsync(registry, CancellationToken.None).ConfigureAwait(false);

		lock (_sync)
		{
			if (_disposed)
			{
				return;
			}

			using (_view.Batch())
			{
				_icons.Set(icons);
			}
		}
	}
}
