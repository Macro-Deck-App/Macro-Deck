using System.Globalization;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using MacroDeck.Localization;
using MacroDeck.Plugin.Packaging.Artifacts;
using MacroDeck.Plugin.Packaging.Manifest;
using MacroDeck.Plugin.Protocol.Envelope;
using MacroDeck.Plugin.Protocol.Errors;
using MacroDeck.Plugin.Protocol.Handshake;
using MacroDeck.Plugin.Protocol.Limits;
using MacroDeck.Plugin.Protocol.Serialization;
using MacroDeckHost.Application.Configuration;
using MacroDeckHost.Application.Events;
using MacroDeckHost.Application.Lifecycle;
using MacroDeckHost.Application.Persistence.Repositories;
using MacroDeckHost.Application.Plugins;
using MacroDeckHost.Application.Plugins.IconPacks;
using MacroDeckHost.Application.Plugins.Runtime;
using MacroDeckHost.Application.Plugins.Trust;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Infrastructure.Plugins.Installation;
using MacroDeckHost.Localization;
using Mediator;
using Microsoft.Extensions.DependencyInjection;
using Serilog;

namespace MacroDeckHost.Infrastructure.Plugins;

public sealed class PluginSupervisor : IPluginSupervisor
{
	private static readonly TimeSpan _postKillWait = TimeSpan.FromSeconds(2);
	private static readonly TimeSpan _iconPackSyncBound = TimeSpan.FromSeconds(30);
	private static readonly TimeSpan _hostPortBound = TimeSpan.FromSeconds(30);

	private readonly IPluginManifestReader _manifestReader;
	private readonly IPluginInstallationCatalog _catalog;
	private readonly IPluginRuntimeStateStore _stateStore;
	private readonly IPluginProcessJournal _journal;
	private readonly IPluginProcessLauncher _launcher;
	private readonly IDotnetMuxerLocator _muxerLocator;
	private readonly IPluginHealthProbe _healthProbe;
	private readonly IPluginSessionRegistry _sessionRegistry;
	private readonly IPluginLaunchTokenService _launchTokenService;
	private readonly IHostListenerState _hostListenerState;
	private readonly IPluginTrustEvaluator _trustEvaluator;
	private readonly IPluginTakeoverRegistry _takeovers;
	private readonly IServiceScopeFactory _scopeFactory;
	private readonly TimeProvider _timeProvider;
	private readonly PluginSupervisorOptions _options;
	private readonly ILogger _logger;
	private readonly IPluginIconPackSync? _iconPackSync;
	private readonly UserSessionEnd _sessionEnd;
	private readonly IPluginRunPolicy? _runPolicy;
	private readonly Random _random = new();
	private bool _pausedForSessionEnd;
	private volatile bool _hostShuttingDown;

	private readonly Dictionary<string, PluginRuntimeEntry> _entries = new(StringComparer.Ordinal);
	private readonly object _entriesLock = new();

	public PluginSupervisor(
		IPluginManifestReader manifestReader,
		IPluginInstallationCatalog catalog,
		IPluginRuntimeStateStore stateStore,
		IPluginProcessJournal journal,
		IPluginProcessLauncher launcher,
		IDotnetMuxerLocator muxerLocator,
		IPluginHealthProbe healthProbe,
		IPluginSessionRegistry sessionRegistry,
		IPluginLaunchTokenService launchTokenService,
		IHostListenerState hostListenerState,
		IPluginTrustEvaluator trustEvaluator,
		IPluginTakeoverRegistry takeovers,
		IServiceScopeFactory scopeFactory,
		TimeProvider timeProvider,
		PluginSupervisorOptions options,
		ILogger logger,
		IPluginIconPackSync? iconPackSync = null,
		UserSessionEnd? sessionEnd = null,
		IPluginRunPolicy? runPolicy = null)
	{
		_iconPackSync = iconPackSync;
		_runPolicy = runPolicy;
		_sessionEnd = sessionEnd ?? new UserSessionEnd();
		_manifestReader = manifestReader;
		_catalog = catalog;
		_stateStore = stateStore;
		_journal = journal;
		_launcher = launcher;
		_muxerLocator = muxerLocator;
		_healthProbe = healthProbe;
		_sessionRegistry = sessionRegistry;
		_launchTokenService = launchTokenService;
		_hostListenerState = hostListenerState;
		_trustEvaluator = trustEvaluator;
		_takeovers = takeovers;
		_scopeFactory = scopeFactory;
		_timeProvider = timeProvider;
		_options = options;
		_logger = logger.ForContext<PluginSupervisor>();
	}

	public IReadOnlyList<PluginRuntimeSnapshot> Snapshot()
	{
		var installed = SafeDiscover();
		var installedIds = installed.Select(p => p.PluginId).ToHashSet(StringComparer.Ordinal);
		var sessions = _sessionRegistry.Snapshot();

		var result = new List<PluginRuntimeSnapshot>();

		var desired = _stateStore.Load();

		foreach (var plugin in installed)
		{
			var entry = GetOrCreateEntry(plugin.PluginId);
			result.Add(BuildSnapshot(entry, true) with
			{
				DesiredStarted = desired.TryGetValue(plugin.PluginId, out var started) && started
			});
		}

		foreach (var session in sessions)
		{
			if (session.Origin == PluginSessionOrigin.Managed || installedIds.Contains(session.PluginId))
			{
				continue;
			}

			result.Add(new PluginRuntimeSnapshot
			{
				PluginId = session.PluginId,
				DisplayName = PluginDisplayNameResolver.Resolve(session, null, session.PluginId),
				Version = PluginVersionResolver.Resolve(null, session.DeclaredVersion),
				State = session.State == PluginSessionState.Connected
					? PluginRuntimeState.Running
					: PluginRuntimeState.Stopped,
				Health = session.State == PluginSessionState.Connected
					? PluginHealthState.Healthy
					: PluginHealthState.Unknown,
				Managed = false,
				LastHeartbeatAt = session.LastInboundAt
			});
		}

		return result;
	}

	public async Task<PluginSupervisorResult> Start(string pluginId, CancellationToken cancellationToken = default)
	{
		try
		{
			if (!TryResolveInstalled(pluginId, out _))
			{
				return NotSupervisable(pluginId);
			}

			var entry = GetOrCreateEntry(pluginId);

			_muxerLocator.Invalidate();

			await entry.LaunchClaim.WaitAsync(cancellationToken);
			try
			{
				return await StartClaimed(entry, cancellationToken);
			}
			finally
			{
				entry.LaunchClaim.Release();
			}
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.StartFailed(_logger, pluginId, ex);
			return PluginSupervisorResult.Fail(PluginSupervisorError.Failed, ex.Message);
		}
	}

	public async Task<IPluginLaunchHold> HoldLaunches(string pluginId, CancellationToken cancellationToken = default)
	{
		var entry = GetOrCreateEntry(pluginId);
		await entry.LaunchClaim.WaitAsync(cancellationToken);
		return new LaunchHold(this, entry);
	}

	private async Task<PluginSupervisorResult> StartClaimed(PluginRuntimeEntry entry, CancellationToken ct)
	{
		var pluginId = entry.PluginId;
		try
		{
			if (!TryResolveInstalled(pluginId, out var installed))
			{
				return NotSupervisable(pluginId);
			}

			if (_takeovers.IsActive(pluginId))
			{
				return TakenOver();
			}

			var stamp = await BeginLaunch(entry);
			try
			{
				await entry.Gate.WaitAsync(ct);
				bool alreadyRunning;
				bool wasFailed;
				try
				{
					alreadyRunning = entry.State is PluginRuntimeState.Starting or PluginRuntimeState.Running;
					wasFailed = entry.State == PluginRuntimeState.Failed;
				}
				finally
				{
					entry.Gate.Release();
				}

				if (alreadyRunning)
				{
					return PluginSupervisorResult.Fail(PluginSupervisorError.AlreadyRunning);
				}

				if (wasFailed)
				{
					ResetRestartBudget(entry);
				}

				var result = await AttemptLaunch(entry, installed!, stamp, true, ct);
				if (result.Success)
				{
					await PersistStartedUnlessStopped(entry, stamp);
					await PublishRuntimeChanged(ct);
				}
				else if (result.Error == PluginSupervisorError.IntegrationSwitchedOff)
				{
					// The start is only deferred, so switching the integration on must bring the plugin up.
					await PersistStartedUnlessStopped(entry, stamp);
				}

				return result;
			}
			finally
			{
				await EndLaunch(entry);
			}
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.StartFailed(_logger, pluginId, ex);
			return PluginSupervisorResult.Fail(PluginSupervisorError.Failed, ex.Message);
		}
	}

	public async Task<PluginSupervisorResult> Stop(
		string pluginId,
		PluginStopReason reason,
		CancellationToken cancellationToken = default)
	{
		try
		{
			if (!TryResolveInstalled(pluginId, out _))
			{
				return NotSupervisable(pluginId);
			}

			var entry = GetOrCreateEntry(pluginId);

			IPluginProcess? process;
			string? launchId;
			await entry.Gate.WaitAsync(cancellationToken);
			try
			{
				if (reason == PluginStopReason.Update)
				{
					entry.TerminalLaunchFailure = false;
				}

				if (!TryDecideStopLocked(entry, reason, out process, out launchId)
					&& !WantsAutoStartCleared(entry, reason))
				{
					return PluginSupervisorResult.Fail(PluginSupervisorError.NotRunning);
				}

				// In the section that decides the stop, so it orders against PersistStartedUnlessStopped.
				if (reason == PluginStopReason.UserRequested)
				{
					await _stateStore.Save(pluginId, false);
				}
			}
			finally
			{
				entry.Gate.Release();
			}

			if (process is not null)
			{
				await TerminateAfterIntentSet(entry, cancellationToken, process, launchId);
			}

			await PublishRuntimeChanged(cancellationToken);
			return PluginSupervisorResult.Ok();
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.StopFailed(_logger, pluginId, ex);
			return PluginSupervisorResult.Fail(PluginSupervisorError.Failed, ex.Message);
		}
	}

	public async Task<PluginSupervisorResult> Restart(string pluginId, CancellationToken cancellationToken = default)
	{
		try
		{
			if (!TryResolveInstalled(pluginId, out var installed))
			{
				return NotSupervisable(pluginId);
			}

			if (_takeovers.IsActive(pluginId))
			{
				return TakenOver();
			}

			if (!MayRun(pluginId))
			{
				return SwitchedOff();
			}

			var entry = GetOrCreateEntry(pluginId);

			_muxerLocator.Invalidate();

			PluginSupervisorResult result;
			await entry.LaunchClaim.WaitAsync(cancellationToken);
			try
			{
				if (!TryResolveInstalled(pluginId, out installed))
				{
					return NotSupervisable(pluginId);
				}

				var stamp = await BeginLaunch(entry);
				try
				{
					result = await RestartClaimed(entry, installed!, stamp, cancellationToken);
				}
				finally
				{
					await EndLaunch(entry);
				}
			}
			finally
			{
				entry.LaunchClaim.Release();
			}

			await PublishRuntimeChanged(cancellationToken);
			return result;
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.RestartFailed(_logger, pluginId, ex);
			return PluginSupervisorResult.Fail(PluginSupervisorError.Failed, ex.Message);
		}
	}

	private async Task<PluginSupervisorResult> RestartClaimed(
		PluginRuntimeEntry entry,
		InstalledPlugin installed,
		int stamp,
		CancellationToken ct)
	{
		IPluginProcess? process;
		string? launchId;
		bool stopped;

		await entry.Gate.WaitAsync(ct);
		try
		{
			stopped = entry.StopRequests != stamp;
			process = stopped ? null : entry.Process;
			launchId = entry.LaunchId;
			if (process is not null)
			{
				entry.PendingIntent = PluginStopReason.ManualRestart;
				entry.State = PluginRuntimeState.Stopping;
			}
		}
		finally
		{
			entry.Gate.Release();
		}

		if (stopped)
		{
			return StopOvertookLaunch();
		}

		if (process is not null)
		{
			await TerminateAfterIntentSet(entry, ct, process, launchId);
		}

		ResetRestartBudget(entry);

		var result = await AttemptLaunch(entry, installed, stamp, true, ct);
		if (result.Success)
		{
			await PersistStartedUnlessStopped(entry, stamp);
		}

		return result;
	}

	// Every plugin can burn its full graceful budget and then the same budget again waiting for a kill
	// to land, so the entries are terminated concurrently. Stopping them one after another summed those
	// budgets and pushed host shutdown past the generic host's stop timeout, which cost an intentional
	// restart its exit code and made the shell report a crash (#737).
	public async Task StopAll(PluginStopReason reason, CancellationToken cancellationToken = default)
	{
		if (reason == PluginStopReason.HostShutdown)
		{
			_hostShuttingDown = true;
		}

		List<PluginRuntimeEntry> entries;
		lock (_entriesLock)
		{
			entries = _entries.Values.ToList();
		}

		await Task.WhenAll(entries.Select(entry => StopAllEntry(entry, reason, cancellationToken)));
	}

	private async Task StopAllEntry(PluginRuntimeEntry entry, PluginStopReason reason, CancellationToken ct)
	{
		try
		{
			IPluginProcess? process;
			string? launchId;
			await entry.Gate.WaitAsync(ct);
			try
			{
				TryDecideStopLocked(entry, reason, out process, out launchId);
			}
			finally
			{
				entry.Gate.Release();
			}

			if (process is not null)
			{
				await TerminateAfterIntentSet(entry, ct, process, launchId);
			}
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.StopAllEntryFailed(_logger, entry.PluginId, ex);
		}
	}

	public async Task Forget(string pluginId, CancellationToken cancellationToken = default)
	{
		lock (_entriesLock)
		{
			_entries.Remove(pluginId);
		}

		await _stateStore.Remove(pluginId);
		await PublishRuntimeChanged(cancellationToken);
	}

	public async Task Reconcile(CancellationToken cancellationToken = default)
	{
		if (_hostShuttingDown)
		{
			return;
		}

		if (_sessionEnd.IsEnding)
		{
			if (!_pausedForSessionEnd)
			{
				_pausedForSessionEnd = true;
				PluginInfrastructureLog.ReconcilePausedForSessionEnd(_logger);
			}

			return;
		}

		if (_pausedForSessionEnd)
		{
			_pausedForSessionEnd = false;
			PluginInfrastructureLog.ReconcileResumedAfterSessionEnd(_logger);
		}

		try
		{
			var installed = SafeDiscover().ToDictionary(p => p.PluginId, StringComparer.Ordinal);
			var desired = _stateStore.Load();
			var sessions = _sessionRegistry.Snapshot()
				.Where(s => s.Origin == PluginSessionOrigin.Managed)
				.ToDictionary(s => s.PluginId, StringComparer.Ordinal);
			var now = _timeProvider.GetUtcNow();

			foreach (var plugin in installed.Values)
			{
				GetOrCreateEntry(plugin.PluginId);
			}

			List<PluginRuntimeEntry> entries;
			lock (_entriesLock)
			{
				entries = _entries.Values.ToList();
			}

			var anyChanged = false;

			foreach (var entry in entries)
			{
				if (_hostShuttingDown || _sessionEnd.IsEnding)
				{
					break;
				}

				try
				{
					var before = BuildSnapshot(entry, true);
					installed.TryGetValue(entry.PluginId, out var plugin);
					if (plugin is not null)
					{
						await SeedMetadataIfNeeded(entry, plugin, cancellationToken);
					}

					var wantsStarted = desired.TryGetValue(entry.PluginId, out var w) && w;
					sessions.TryGetValue(entry.PluginId, out var session);

					await ReconcileEntry(entry, plugin, wantsStarted, session, now, cancellationToken);

					var after = BuildSnapshot(entry, true);
					if (!SnapshotEqualsIgnoringLiveness(before, after))
					{
						anyChanged = true;
					}
				}
				catch (Exception ex)
				{
					PluginInfrastructureLog.ReconcileEntryFailed(_logger, entry.PluginId, ex);
				}
			}

			if (anyChanged)
			{
				await PublishRuntimeChanged(cancellationToken);
			}
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.ReconcileTickFailed(_logger, ex);
		}
	}

	public async Task SuspendForTakeover(string pluginId, CancellationToken cancellationToken = default)
	{
		// A token minted before AttemptLaunch stored entry.LaunchId is only reachable by plugin id.
		_launchTokenService.DiscardForPlugin(pluginId);

		PluginRuntimeEntry? entry;
		lock (_entriesLock)
		{
			_entries.TryGetValue(pluginId, out entry);
		}

		IPluginProcess? process = null;
		string? launchId = null;

		if (entry is not null)
		{
			await entry.Gate.WaitAsync(cancellationToken);
			try
			{
				launchId = entry.LaunchId;
				process = entry.Process;
				if (process is not null)
				{
					entry.PendingIntent = PluginStopReason.DevelopmentTakeover;
					entry.State = PluginRuntimeState.Stopping;
				}
				else if (entry.State is PluginRuntimeState.Starting
					or PluginRuntimeState.Running
					or PluginRuntimeState.Backoff)
				{
					MarkStoppedForTakeoverLocked(entry);
				}
			}
			finally
			{
				entry.Gate.Release();
			}
		}

		if (launchId is not null)
		{
			_launchTokenService.Discard(launchId);
		}

		await EndManagedSessions(pluginId);

		// The graceful wait can take the manifest's full shutdown budget, far longer than a pairing
		// redemption may block, so only the exit accounting runs on after this returns.
		if (entry is not null && process is not null)
		{
			_ = AwaitExitInBackground(entry, process, launchId);
		}

		await PublishRuntimeChanged(cancellationToken);
	}

	private async Task ReconcileEntry(
		PluginRuntimeEntry entry,
		InstalledPlugin? installed,
		bool wantsStarted,
		PluginSessionSnapshot? session,
		DateTimeOffset now,
		CancellationToken ct)
	{
		switch (entry.State)
		{
			case PluginRuntimeState.Stopped:
				if (wantsStarted && installed?.ActiveVersion is not null && MayRelaunchStopped(entry))
				{
					await RelaunchFromReconcile(entry, PluginRuntimeState.Stopped, ct);
				}

				break;

			case PluginRuntimeState.Backoff:
				if (_takeovers.IsActive(entry.PluginId))
				{
					await entry.Gate.WaitAsync(ct);
					try
					{
						MarkStoppedForTakeoverLocked(entry);
					}
					finally
					{
						entry.Gate.Release();
					}
				}
				else if (installed?.ActiveVersion is null || !MayRun(entry.PluginId))
				{
					await entry.Gate.WaitAsync(ct);
					try
					{
						entry.State = PluginRuntimeState.Stopped;
						entry.NextRestartAt = null;
					}
					finally
					{
						entry.Gate.Release();
					}
				}
				else if (entry.NextRestartAt is { } next && now >= next)
				{
					await RelaunchFromReconcile(entry, PluginRuntimeState.Backoff, ct);
				}

				break;

			case PluginRuntimeState.Starting or PluginRuntimeState.Running when _takeovers.IsActive(entry.PluginId):
				await StopLiveInstanceForTakeover(entry, ct);
				break;

			case PluginRuntimeState.Starting or PluginRuntimeState.Running when !MayRun(entry.PluginId):
				await StopSwitchedOffInstance(entry, ct);
				break;

			case PluginRuntimeState.Starting:
				await EvaluateStarting(entry, session, now, ct);
				break;

			case PluginRuntimeState.Running:
				await EvaluateRunning(entry, session, now, ct);
				break;

			case PluginRuntimeState.Stopping:
			case PluginRuntimeState.Failed:
				break;
		}
	}

	private bool MayRelaunchStopped(PluginRuntimeEntry entry)
	{
		return !entry.TerminalLaunchFailure && !_takeovers.IsActive(entry.PluginId) && MayRun(entry.PluginId);
	}

	private bool MayRun(string pluginId)
	{
		return _runPolicy?.MayRun(pluginId) ?? true;
	}

	// Skips the tick while another launch or an installer hold owns the plugin. The catalog is read again
	// under the claim because the tick's own copy can predate an activation and name the old version.
	private async Task RelaunchFromReconcile(
		PluginRuntimeEntry entry,
		PluginRuntimeState expectedState,
		CancellationToken ct)
	{
		if (!entry.LaunchClaim.Wait(0, CancellationToken.None))
		{
			return;
		}

		try
		{
			var stamp = await BeginLaunch(entry);
			try
			{
				// The tick's desired state can predate a Stop that finished while it worked on other plugins.
				if (entry.State != expectedState
					|| expectedState == PluginRuntimeState.Stopped && !MayRelaunchStopped(entry)
					|| expectedState == PluginRuntimeState.Stopped && !IsDesiredStarted(entry.PluginId)
					|| expectedState == PluginRuntimeState.Backoff && _takeovers.IsActive(entry.PluginId)
					|| !MayRun(entry.PluginId)
					|| !TryResolveInstalled(entry.PluginId, out var installed)
					|| installed!.ActiveVersion is null)
				{
					return;
				}

				await AttemptLaunch(entry, installed, stamp, true, ct);
			}
			finally
			{
				await EndLaunch(entry);
			}
		}
		finally
		{
			entry.LaunchClaim.Release();
		}
	}

	private bool WantsAutoStartCleared(PluginRuntimeEntry entry, PluginStopReason reason)
	{
		return reason == PluginStopReason.UserRequested
			&& entry.State is PluginRuntimeState.Stopped or PluginRuntimeState.Failed
			&& IsDesiredStarted(entry.PluginId);
	}

	private bool IsDesiredStarted(string pluginId)
	{
		return _stateStore.Load().TryGetValue(pluginId, out var started) && started;
	}

	private async Task<int> BeginLaunch(PluginRuntimeEntry entry)
	{
		await entry.Gate.WaitAsync(CancellationToken.None);
		try
		{
			entry.LaunchInFlight = true;
			entry.LaunchCancel = new CancellationTokenSource();
			if (_hostShuttingDown)
			{
				entry.LaunchCancel.Cancel();
			}

			return entry.StopRequests;
		}
		finally
		{
			entry.Gate.Release();
		}
	}

	private static async Task EndLaunch(PluginRuntimeEntry entry)
	{
		await entry.Gate.WaitAsync(CancellationToken.None);
		try
		{
			entry.LaunchInFlight = false;
			entry.LaunchCancel?.Dispose();
			entry.LaunchCancel = null;
		}
		finally
		{
			entry.Gate.Release();
		}
	}

	// Under the Gate so it orders against a Stop, which saves false in the section that decides the stop.
	private async Task PersistStartedUnlessStopped(PluginRuntimeEntry entry, int stamp)
	{
		await entry.Gate.WaitAsync(CancellationToken.None);
		try
		{
			if (entry.StopRequests == stamp)
			{
				await _stateStore.Save(entry.PluginId, true);
			}
		}
		finally
		{
			entry.Gate.Release();
		}
	}

	private static bool TryDecideStopLocked(
		PluginRuntimeEntry entry,
		PluginStopReason reason,
		out IPluginProcess? process,
		out string? launchId)
	{
		process = entry.Process;
		launchId = entry.LaunchId;

		if (process is not null)
		{
			entry.PendingIntent = reason;
			entry.State = PluginRuntimeState.Stopping;
		}
		else if (entry.LaunchInFlight
			|| entry.State is PluginRuntimeState.Starting or PluginRuntimeState.Running or PluginRuntimeState.Backoff)
		{
			entry.State = PluginRuntimeState.Stopped;
			entry.Health = PluginHealthState.Unknown;
			entry.NextRestartAt = null;
			entry.LastStopReason = reason;
		}
		else
		{
			return false;
		}

		entry.StopRequests++;
		entry.LaunchCancel?.Cancel();
		return true;
	}

	private PluginSupervisorResult StopOvertookLaunch()
	{
		return _hostShuttingDown || _sessionEnd.IsEnding
			? PluginSupervisorResult.Fail(PluginSupervisorError.HostShuttingDown)
			: PluginSupervisorResult.Fail(PluginSupervisorError.NotRunning);
	}

	private async Task EvaluateStarting(
		PluginRuntimeEntry entry,
		PluginSessionSnapshot? session,
		DateTimeOffset now,
		CancellationToken ct)
	{
		var attached = session is { State: PluginSessionState.Connected };
		var probedHealthy = await ProbeIfDue(entry, now, ct);

		if (attached || probedHealthy == true)
		{
			await entry.Gate.WaitAsync(ct);
			try
			{
				entry.State = PluginRuntimeState.Running;
				entry.RunningSince = now;
				entry.Health = PluginHealthState.Healthy;
				entry.ConsecutiveHealthFailures = 0;
				entry.StartupGraceRetried = false;
				if (session?.LastInboundAt is { } inboundAt)
				{
					entry.LastHeartbeatAt = inboundAt;
				}
			}
			finally
			{
				entry.Gate.Release();
			}

			return;
		}

		if (entry.StartedAt is { } startedAt && now - startedAt > _options.StartupGrace)
		{
			IPluginProcess? doomed;
			string? doomedLaunchId;

			await entry.Gate.WaitAsync(ct);
			try
			{
				doomed = entry.PendingIntent == PluginStopReason.None ? entry.Process : null;
				doomedLaunchId = entry.LaunchId;
				if (doomed is not null)
				{
					entry.PendingIntent = PluginStopReason.LaunchFailure;
					entry.State = PluginRuntimeState.Stopping;
				}
			}
			finally
			{
				entry.Gate.Release();
			}

			if (doomed is not null)
			{
				// Fire-and-forget: the grace-period wait must not stall the 1s reconcile tick behind
				// this one plugin - see the lock-discipline note on the class. The process is captured
				// above rather than re-read inside, so a relaunch that lands first is never the one killed.
				_ = TerminateInBackground(entry, doomed, doomedLaunchId, ct);
			}
		}
	}

	private async Task EvaluateRunning(
		PluginRuntimeEntry entry,
		PluginSessionSnapshot? session,
		DateTimeOffset now,
		CancellationToken ct)
	{
		await ProbeIfDue(entry, now, ct);

		var sessionConnected = session is { State: PluginSessionState.Connected };
		var heartbeatAt = session?.LastInboundAt ?? session?.ConnectedAt;
		var heartbeatFresh = heartbeatAt is { } at && now - at <= ProtocolTimeouts.KeepAliveTimeout;
		var sessionDroppedWithinResumeWindow
			= session is { State: PluginSessionState.Dropped, DroppedAt: { } droppedAt }
			&& now - droppedAt <= ProtocolTimeouts.SessionResumeWindow;

		PluginHealthState health;

		if (sessionConnected && heartbeatFresh)
		{
			health = entry.ConsecutiveHealthFailures == 0 ? PluginHealthState.Healthy : PluginHealthState.Degraded;
		}
		else if (sessionConnected || sessionDroppedWithinResumeWindow)
		{
			health = PluginHealthState.Degraded;
		}
		else if (entry.ConsecutiveHealthFailures >= (entry.HealthUnhealthyThreshold ?? _options.UnhealthyThreshold))
		{
			health = PluginHealthState.Unhealthy;
		}
		else if (entry.ConsecutiveHealthFailures > 0)
		{
			health = PluginHealthState.Degraded;
		}
		else
		{
			health = PluginHealthState.Unknown;
		}

		IPluginProcess? doomed;
		string? doomedLaunchId;

		await entry.Gate.WaitAsync(ct);
		try
		{
			entry.Health = health;
			if (session?.LastInboundAt is { } inboundAt)
			{
				entry.LastHeartbeatAt = inboundAt;
			}

			if (entry.RunningSince is { } since
				&& PluginRestartPolicy.IsRuntimeStable(now - since, _options)
				&& (entry.Attempt > 0 || entry.RestartTimestamps.Count > 0))
			{
				entry.Attempt = 0;
				entry.RestartTimestamps.Clear();
			}

			doomed = health == PluginHealthState.Unhealthy && entry.PendingIntent == PluginStopReason.None
				? entry.Process
				: null;
			doomedLaunchId = entry.LaunchId;
			if (doomed is not null)
			{
				entry.PendingIntent = PluginStopReason.HealthFailure;
				entry.State = PluginRuntimeState.Stopping;
			}
		}
		finally
		{
			entry.Gate.Release();
		}

		if (doomed is not null)
		{
			_ = TerminateInBackground(entry, doomed, doomedLaunchId, ct);
		}
	}

	private async Task StopLiveInstanceForTakeover(PluginRuntimeEntry entry, CancellationToken ct)
	{
		IPluginProcess? doomed;
		string? doomedLaunchId;

		await entry.Gate.WaitAsync(ct);
		try
		{
			doomed = entry.PendingIntent == PluginStopReason.None ? entry.Process : null;
			doomedLaunchId = entry.LaunchId;
			if (doomed is not null)
			{
				entry.PendingIntent = PluginStopReason.DevelopmentTakeover;
				entry.State = PluginRuntimeState.Stopping;
			}
			else if (entry.Process is null)
			{
				MarkStoppedForTakeoverLocked(entry);
			}
		}
		finally
		{
			entry.Gate.Release();
		}

		if (doomed is not null)
		{
			_ = TerminateForTakeoverInBackground(entry, doomed, doomedLaunchId);
		}
	}

	private async Task StopSwitchedOffInstance(PluginRuntimeEntry entry, CancellationToken ct)
	{
		IPluginProcess? doomed;
		string? doomedLaunchId;

		await entry.Gate.WaitAsync(ct);
		try
		{
			doomed = entry.PendingIntent == PluginStopReason.None ? entry.Process : null;
			doomedLaunchId = entry.LaunchId;
			if (doomed is not null)
			{
				entry.PendingIntent = PluginStopReason.IntegrationSwitchedOff;
				entry.State = PluginRuntimeState.Stopping;
			}
			else if (entry.Process is null)
			{
				entry.State = PluginRuntimeState.Stopped;
				entry.Health = PluginHealthState.Unknown;
				entry.NextRestartAt = null;
				entry.LastStopReason = PluginStopReason.IntegrationSwitchedOff;
			}
		}
		finally
		{
			entry.Gate.Release();
		}

		if (doomed is not null)
		{
			_ = TerminateInBackground(entry, doomed, doomedLaunchId, CancellationToken.None);
		}
	}

	private async Task TerminateForTakeoverInBackground(
		PluginRuntimeEntry entry,
		IPluginProcess process,
		string? launchId)
	{
		try
		{
			if (launchId is not null)
			{
				_launchTokenService.Discard(launchId);
			}

			await EndManagedSessions(entry.PluginId);
			await AwaitExitThenFinalize(entry, process, launchId, CancellationToken.None);
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.BackgroundTerminationFailed(_logger, entry.PluginId, ex);
		}
	}

	private async Task AwaitExitInBackground(PluginRuntimeEntry entry, IPluginProcess process, string? launchId)
	{
		try
		{
			await AwaitExitThenFinalize(entry, process, launchId, CancellationToken.None);
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.BackgroundTerminationFailed(_logger, entry.PluginId, ex);
		}
	}

	// Origin-filtered on purpose: during a takeover the id's development session must survive this.
	private async Task EndManagedSessions(string pluginId)
	{
		var hasManagedSession = _sessionRegistry.Snapshot()
			.Any(session => session.Origin == PluginSessionOrigin.Managed
				&& string.Equals(session.PluginId, pluginId, StringComparison.Ordinal));

		if (hasManagedSession)
		{
			try
			{
				await _sessionRegistry.SendToPlugin(pluginId, BuildGoodbyeEnvelope());
			}
			catch (Exception ex)
			{
				PluginInfrastructureLog.GoodbyeSendFailed(_logger, pluginId, ex);
			}
		}

		try
		{
			await _sessionRegistry.TerminateManagedForPlugin(pluginId,
				ProtocolCloseCodes.SupervisorShutdown,
				"The supervisor is stopping this plugin.");
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.SessionCloseFailed(_logger, pluginId, ex);
		}
	}

	private static void MarkStoppedForTakeoverLocked(PluginRuntimeEntry entry)
	{
		entry.State = PluginRuntimeState.Stopped;
		entry.Health = PluginHealthState.Unknown;
		entry.NextRestartAt = null;
		entry.LastStopReason = PluginStopReason.DevelopmentTakeover;
	}

	private async Task TerminateInBackground(
		PluginRuntimeEntry entry,
		IPluginProcess process,
		string? launchId,
		CancellationToken ct)
	{
		try
		{
			await TerminateAfterIntentSet(entry, ct, process, launchId);
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.BackgroundTerminationFailed(_logger, entry.PluginId, ex);
		}
	}

	private async Task<bool?> ProbeIfDue(PluginRuntimeEntry entry, DateTimeOffset now, CancellationToken ct)
	{
		var interval = entry.HealthIntervalSeconds is { } s ? TimeSpan.FromSeconds(s) : _options.HealthPollInterval;
		if (entry.LastHealthCheckAt is { } last && now - last < interval)
		{
			return null;
		}

		if (entry.HealthPort is not { } port)
		{
			return null;
		}

		var timeout = entry.HealthTimeoutSeconds is { } t ? TimeSpan.FromSeconds(t) : _options.HealthTimeout;
		// Mirrors MacroDeck.Plugin.Hosting.Endpoints.ReservedPaths.Health - the host does not (and
		// should not) reference that plugin-side SDK project, so the literal is duplicated here rather
		// than pulled in through a backwards project reference.
		var path = entry.HealthPath ?? "/_macrodeck/health";

		bool succeeded;
		try
		{
			succeeded = await _healthProbe.Probe(port, path, timeout, entry.PluginId, ct);
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.HealthProbeThrew(_logger, entry.PluginId, ex);
			succeeded = false;
		}

		await entry.Gate.WaitAsync(ct);
		try
		{
			entry.LastHealthCheckAt = now;
			entry.ConsecutiveHealthFailures = succeeded ? 0 : entry.ConsecutiveHealthFailures + 1;
		}
		finally
		{
			entry.Gate.Release();
		}

		return succeeded;
	}

	private async Task TerminateAfterIntentSet(
		PluginRuntimeEntry entry,
		CancellationToken ct,
		IPluginProcess? processOverride = null,
		string? launchIdOverride = null)
	{
		var process = processOverride ?? entry.Process;
		var launchId = launchIdOverride ?? entry.LaunchId;

		if (process is null)
		{
			return;
		}

		if (launchId is not null)
		{
			_launchTokenService.Discard(launchId);
		}

		PluginInfrastructureLog.StoppingPlugin(_logger, entry.PluginId, process.Id, entry.PendingIntent);

		try
		{
			await _sessionRegistry.SendToPlugin(entry.PluginId, BuildGoodbyeEnvelope(), ct);
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.GoodbyeSendFailed(_logger, entry.PluginId, ex);
		}

		try
		{
			await _sessionRegistry.TerminateForPlugin(entry.PluginId,
				ProtocolCloseCodes.SupervisorShutdown,
				"The supervisor is stopping this plugin.");
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.SessionCloseFailed(_logger, entry.PluginId, ex);
		}

		await AwaitExitThenFinalize(entry, process, launchId, ct);
	}

	private async Task AwaitExitThenFinalize(
		PluginRuntimeEntry entry,
		IPluginProcess process,
		string? launchId,
		CancellationToken ct)
	{
		var grace = entry.GracefulShutdownTimeout ?? _options.GracefulShutdownTimeout;
		var stopStarted = _timeProvider.GetTimestamp();

		if (!process.HasExited)
		{
			await Task.WhenAny(process.Exited, Task.Delay(grace, _timeProvider, ct));
		}

		if (process.HasExited)
		{
			PluginInfrastructureLog.PluginExitedAfterStop(_logger,
				entry.PluginId,
				process.Id,
				_timeProvider.GetElapsedTime(stopStarted));
		}
		else
		{
			PluginInfrastructureLog.PluginIgnoredStop(_logger, entry.PluginId, process.Id, grace);
			await process.KillTree(ct);
			// Deliberately not on the shutdown token: during host shutdown it is already cancelled, and a
			// zero length wait here would skip FinalizeExit and lose the exit accounting entirely.
			await Task.WhenAny(process.Exited, Task.Delay(_postKillWait, _timeProvider, CancellationToken.None));
		}

		if (!process.HasExited)
		{
			PluginInfrastructureLog.ProcessSurvivedKill(_logger, entry.PluginId, process.Id);
			return;
		}

		await FinalizeExit(entry, process, launchId);
	}

	private async Task FinalizeExit(PluginRuntimeEntry entry, IPluginProcess process, string? launchId)
	{
		await entry.Gate.WaitAsync();
		try
		{
			if (!ReferenceEquals(entry.Process, process))
			{
				return;
			}

			var now = _timeProvider.GetUtcNow();
			var pendingIntent = entry.PendingIntent;
			entry.PendingIntent = PluginStopReason.None;

			entry.LastExitCode = process.ExitCode;
			entry.LastExitAt = now;
			entry.LastBootstrapOutput = process.BootstrapOutput;
			entry.Process = null;
			entry.HealthPort = null;

			// Idempotent - TerminateAfterIntentSet already discarded it on the graceful-stop path, but a
			// crash reaches this method without ever going through there, and every exit path must
			// discard before the next Mint so a stale process cannot authenticate.
			if (launchId is not null)
			{
				_launchTokenService.Discard(launchId);
				// Under the gate: the exit watcher and a stop both finalize, and the loser returns early, so a
				// stop must not complete before the winner has cleared the journal.
				await _journal.Remove(launchId);
			}

			process.Dispose();

			// No PluginStopReason.SessionReplaced: after the enrollment-claim guard (PluginRegistrationService
			// refuses enrolling onto an installed id) and the launch latch (PluginSessionsController refuses a
			// registration-authenticated session while a launch for that id is live), a live managed process
			// can no longer be displaced at all - the graceful and health-failure paths both terminate the
			// session before any relaunch, and this handler only runs once the process has already exited. A
			// dedicated reason here would have no reachable production path.
			var stopReason = pendingIntent == PluginStopReason.None ? PluginStopReason.Crash : pendingIntent;
			entry.LastStopReason = stopReason;

			switch (stopReason)
			{
				case PluginStopReason.UserRequested:
				case PluginStopReason.HostShutdown:
				case PluginStopReason.Update:
				case PluginStopReason.ManualRestart:
				case PluginStopReason.DevelopmentTakeover:
				case PluginStopReason.IntegrationSwitchedOff:
					entry.State = PluginRuntimeState.Stopped;
					entry.Health = PluginHealthState.Unknown;
					entry.NextRestartAt = null;
					entry.StartupGraceRetried = false;
					break;

				default:
					entry.Health = PluginHealthState.Crashed;
					HandleAutomaticExitLocked(entry, now, true);
					break;
			}
		}
		finally
		{
			entry.Gate.Release();
		}
	}

	private void HandleAutomaticExitLocked(PluginRuntimeEntry entry, DateTimeOffset now, bool allowStartupGraceRetry)
	{
		var wasStarting = entry.State == PluginRuntimeState.Starting;
		var withinStartupGrace = entry.StartedAt is { } startedAt && now - startedAt <= _options.StartupGrace;

		if (allowStartupGraceRetry && wasStarting && withinStartupGrace && !entry.StartupGraceRetried)
		{
			entry.StartupGraceRetried = true;
			entry.State = PluginRuntimeState.Backoff;
			entry.NextRestartAt = now;
			return;
		}

		// StartupGraceRetried is deliberately left as-is here: it is consumed at most once per backoff
		// run (reset only on reaching Running, or on a manual Start/Restart), not once per crash.
		entry.RestartTimestamps.RemoveAll(timestamp => now - timestamp > _options.RestartWindow);

		if (PluginRestartPolicy.IsBudgetExhausted(entry.RestartTimestamps, now, _options))
		{
			entry.State = PluginRuntimeState.Failed;
			entry.Health = PluginHealthState.Failed;
			entry.LastError = $"Exceeded {_options.MaxRestarts} restarts within {_options.RestartWindow}.";
			entry.NextRestartAt = null;
			return;
		}

		entry.RestartTimestamps.Add(now);

		entry.State = PluginRuntimeState.Backoff;
		var delay = PluginRestartPolicy.DelayFor(entry.Attempt, _random.NextDouble());
		entry.Attempt++;
		entry.RestartCount++;
		entry.NextRestartAt = now + delay;
	}

	private static void TryCreateDataDirectory(string path)
	{
		try
		{
			Directory.CreateDirectory(path);
		}
		catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
		{
		}
	}

	private async Task SeedMetadataIfNeeded(PluginRuntimeEntry entry, InstalledPlugin installed, CancellationToken ct)
	{
		if (installed.ActiveVersion is not { } active
			|| string.Equals(entry.MetadataSeededForVersion, active.Version, StringComparison.Ordinal)
			|| entry.Process is not null)
		{
			return;
		}

		string? manifestName;
		try
		{
			var manifestResult = _manifestReader.Read(active.ManifestPath, entry.PluginId, active.Version);
			manifestName = manifestResult.Success ? manifestResult.Manifest!.Name : null;
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.MetadataSeedReadFailed(_logger, entry.PluginId, ex);
			manifestName = null;
		}

		await entry.Gate.WaitAsync(ct);
		try
		{
			if (entry.Process is null
				&& !string.Equals(entry.MetadataSeededForVersion, active.Version, StringComparison.Ordinal))
			{
				entry.DisplayName = manifestName ?? entry.PluginId;
				entry.Version = active.Version;
				entry.MetadataSeededForVersion = active.Version;
			}
		}
		finally
		{
			entry.Gate.Release();
		}
	}

	private async Task SyncIconPacksBeforeLaunch(string pluginId, CancellationToken ct)
	{
		if (_iconPackSync is null)
		{
			return;
		}

		try
		{
			await _iconPackSync.SyncAsync(pluginId, ct).WaitAsync(_iconPackSyncBound, _timeProvider, ct);
		}
		catch (TimeoutException)
		{
			_logger.Warning("Syncing the bundled icon packs of {PluginId} took too long; launching anyway", pluginId);
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			_logger.Warning(exception,
				"Syncing the bundled icon packs of {PluginId} failed; launching anyway",
				pluginId);
		}
	}

	// Terminal for this process lifetime like an integrity failure: reconcile would otherwise repeat the
	// whole attempt every tick. The flag lands first so a failed text lookup cannot undo that.
	private async Task<PluginSupervisorResult> RefuseLaunch(
		PluginRuntimeEntry entry,
		PluginSupervisorError error,
		LocalizedText reason,
		CancellationToken ct)
	{
		await entry.Gate.WaitAsync(ct);
		try
		{
			entry.State = PluginRuntimeState.Stopped;
			entry.TerminalLaunchFailure = true;
		}
		finally
		{
			entry.Gate.Release();
		}

		var message = await ActiveLocalization.Resolve(_scopeFactory, reason);

		await entry.Gate.WaitAsync(ct);
		try
		{
			entry.LastError = message;
		}
		finally
		{
			entry.Gate.Release();
		}

		return PluginSupervisorResult.Fail(error, message);
	}

	// Kestrel answers requests before ApplicationStarted publishes the port, so a plugin launched in
	// that gap would dial port 0 forever. A launch waits it out; Stop and shutdown cut the wait short.
	private async Task<PluginSupervisorResult?> AwaitHostPort(
		PluginRuntimeEntry entry,
		int stamp,
		CancellationToken launchCancelled,
		CancellationToken ct)
	{
		if (_hostListenerState.LoopbackPort is not null)
		{
			return null;
		}

		using var waiting = CancellationTokenSource.CreateLinkedTokenSource(ct, launchCancelled);
		try
		{
			await _hostListenerState.LoopbackPortKnown.WaitAsync(_hostPortBound, _timeProvider, waiting.Token);
			return null;
		}
		catch (TimeoutException)
		{
		}
		catch (OperationCanceledException) when (launchCancelled.IsCancellationRequested)
		{
		}

		await entry.Gate.WaitAsync(CancellationToken.None);
		try
		{
			return entry.StopRequests != stamp || _hostShuttingDown || _sessionEnd.IsEnding
				? StopOvertookLaunch()
				: PluginSupervisorResult.Fail(PluginSupervisorError.HostNotReady);
		}
		finally
		{
			entry.Gate.Release();
		}
	}

	private async Task<PluginSupervisorResult> AttemptLaunch(
		PluginRuntimeEntry entry,
		InstalledPlugin installed,
		int stamp,
		bool allowStartupGraceRetry,
		CancellationToken ct)
	{
		if (installed.ActiveVersion is not { } activeVersion)
		{
			return PluginSupervisorResult.Fail(PluginSupervisorError.NotInstalled);
		}

		if (_takeovers.IsActive(installed.PluginId))
		{
			return TakenOver();
		}

		if (!MayRun(installed.PluginId))
		{
			return SwitchedOff();
		}

		CancellationToken launchCancelled;
		await entry.Gate.WaitAsync(ct);
		try
		{
			if (entry.Process is not null)
			{
				return PluginSupervisorResult.Fail(PluginSupervisorError.AlreadyRunning);
			}

			if (entry.StopRequests != stamp)
			{
				return StopOvertookLaunch();
			}

			launchCancelled = entry.LaunchCancel?.Token ?? CancellationToken.None;
		}
		finally
		{
			entry.Gate.Release();
		}

		if (await AwaitHostPort(entry, stamp, launchCancelled, ct) is { } refused)
		{
			return refused;
		}

		var manifestResult
			= _manifestReader.Read(activeVersion.ManifestPath, installed.PluginId, activeVersion.Version);
		if (!manifestResult.Success)
		{
			PluginInfrastructureLog.ManifestUnreadable(_logger, entry.PluginId, manifestResult.ErrorMessage);
			return await RefuseLaunch(entry,
				PluginSupervisorError.ManifestInvalid,
				AppStrings.Errors.Plugins.ManifestUnreadable(),
				ct);
		}

		var manifest = manifestResult.Manifest!;

		var trust = await _trustEvaluator.EvaluateInstalledAsync(activeVersion.VersionDirectory,
			PluginRevocationCheck.Skip,
			ct);
		var trustDecision = await EvaluateTrustGate(installed.PluginId, activeVersion.Version, trust, ct);

		if (!trustDecision.Permitted)
		{
			await entry.Gate.WaitAsync(ct);
			try
			{
				entry.State = PluginRuntimeState.Stopped;
				entry.LastError = trustDecision.RefusalReason;
				// Terminal for this process lifetime, not a restart-budget consumer: Reconcile's Stopped
				// case must not keep relaunching a plugin whose integrity check just failed. A user-driven
				// Start/Restart re-runs this check from scratch and clears the flag on success, so it is
				// never a one-way lockout - just not something the automatic reconcile loop retries.
				entry.TerminalLaunchFailure = true;
			}
			finally
			{
				entry.Gate.Release();
			}

			PluginInfrastructureLog.IntegrityCheckFailed(_logger, installed.PluginId, trust.Verdict);
			return PluginSupervisorResult.Fail(PluginSupervisorError.IntegrityFailed, trustDecision.RefusalReason);
		}

		await ApplyTrustGateAction(installed.PluginId, activeVersion.Version, trustDecision.Action, trust);

		if (manifest.BundledIconPacks is { Count: > 0 })
		{
			await SyncIconPacksBeforeLaunch(installed.PluginId, ct);
		}

		var candidateEntrypoint = PluginRuntimeIdentifiers.CandidatesFor(PluginRuntimeIdentifiers.Current)
			.Select(rid => manifest.Entrypoints.GetValueOrDefault(rid))
			.FirstOrDefault(candidate => candidate is not null);

		if (candidateEntrypoint is null)
		{
			return await RefuseLaunch(entry,
				PluginSupervisorError.NoEntrypointForRuntime,
				AppStrings.Errors.Plugins.NoEntrypointForRuntime(),
				ct);
		}

		var versionDirectory = activeVersion.VersionDirectory;
		var executablePath = Path.GetFullPath(Path.Combine(versionDirectory, candidateEntrypoint.Executable));

		var launchExecutablePath = executablePath;
		var launchArguments = candidateEntrypoint.Arguments ?? [];

		if (candidateEntrypoint.Runtime?.Kind != PluginEntrypointRuntimeKind.FrameworkDependent)
		{
			PluginEntrypointPermissions.MakeExecutable(executablePath);
		}
		else
		{
			var manifestRequirement
				= DotnetFrameworkRequirement.ForNetCoreApp(candidateEntrypoint.Runtime.DotnetVersion!);
			var requirements = PluginRuntimeConfigReader.TryRead(executablePath) ?? [manifestRequirement];
			var selection = _muxerLocator.Locate(requirements);
			if (selection is null)
			{
				_muxerLocator.Invalidate();
				return await RefuseLaunch(entry,
					PluginSupervisorError.DotnetRuntimeMissing,
					AppStrings.Errors.Plugins.DotnetRuntimeNotFound(),
					ct);
			}

			if (selection.UnmetRequirement is { } unmet)
			{
				var required = unmet.Name == DotnetFrameworkRequirement.NetCoreAppFramework
					? unmet.Version.ToString(2)
					: $"{unmet.Name} {unmet.Version}";
				_muxerLocator.Invalidate();
				return await RefuseLaunch(entry,
					PluginSupervisorError.DotnetRuntimeMissing,
					AppStrings.Errors.Plugins.DotnetRuntimeVersionMissing(required),
					ct);
			}

			launchExecutablePath = selection.Muxer.ExecutablePath;
			launchArguments = [executablePath, .. candidateEntrypoint.Arguments ?? []];
		}

		var now = _timeProvider.GetUtcNow();

		// From here on no gate wait takes the caller's token: a cancelled wait would strand a Starting entry
		// without a process, or a spawned process that was never published and so never watched.
		await entry.Gate.WaitAsync(CancellationToken.None);
		try
		{
			if (entry.StopRequests != stamp)
			{
				return StopOvertookLaunch();
			}

			entry.DisplayName = manifest.Name;
			entry.Version = manifest.Version;
			entry.MetadataSeededForVersion = manifest.Version;
			entry.State = PluginRuntimeState.Starting;
			entry.Health = PluginHealthState.Unknown;
			entry.StartedAt = now;
			entry.NextRestartAt = null;
			entry.LastError = null;
			entry.TerminalLaunchFailure = false;
			entry.GracefulShutdownTimeout = manifest.Shutdown is { } s
				? TimeSpan.FromSeconds(s.GracefulTimeoutSeconds)
				: null;
			entry.HealthPath = manifest.Health?.Path;
			entry.HealthIntervalSeconds = manifest.Health?.IntervalSeconds;
			entry.HealthTimeoutSeconds = manifest.Health?.TimeoutSeconds;
			if (manifest.Health is { } h)
			{
				entry.HealthUnhealthyThreshold = h.UnhealthyThreshold;
			}
		}
		finally
		{
			entry.Gate.Release();
		}

		int healthPort;
		try
		{
			healthPort = BindEphemeralPort();
		}
		catch (Exception ex)
		{
			await entry.Gate.WaitAsync(CancellationToken.None);
			try
			{
				entry.LastError = ex.Message;
				if (entry.StopRequests == stamp)
				{
					HandleAutomaticExitLocked(entry, now, allowStartupGraceRetry);
				}
			}
			finally
			{
				entry.Gate.Release();
			}

			return PluginSupervisorResult.Fail(PluginSupervisorError.LaunchFailed, ex.Message);
		}

		var abortedForTakeover = false;
		var abortedForShutdown = false;
		var abortedForStop = false;
		await entry.Gate.WaitAsync(CancellationToken.None);
		try
		{
			if (_takeovers.IsActive(entry.PluginId))
			{
				MarkStoppedForTakeoverLocked(entry);
				abortedForTakeover = true;
			}
			else if (_hostShuttingDown || _sessionEnd.IsEnding)
			{
				entry.State = PluginRuntimeState.Stopped;
				abortedForShutdown = true;
			}
			else if (entry.StopRequests != stamp)
			{
				abortedForStop = true;
			}
		}
		finally
		{
			entry.Gate.Release();
		}

		if (abortedForTakeover)
		{
			return TakenOver();
		}

		if (abortedForShutdown)
		{
			return PluginSupervisorResult.Fail(PluginSupervisorError.HostShuttingDown);
		}

		if (abortedForStop)
		{
			return StopOvertookLaunch();
		}

		var launchId = Guid.CreateVersion7().ToString();
		// Uses this call's own local `manifest`, never entry.DisplayName/entry.Version: the gate that
		// wrote those was released above, AttemptLaunch is reentrant, and reading entry.* here would
		// race a concurrent relaunch that has since overwritten them.
		var secret = _launchTokenService.Mint(entry.PluginId, launchId, manifest.Name, manifest.Version);
		var hostPort = _hostListenerState.LoopbackPort!.Value;

		// Plugin-owned state lives beside versions/, never inside a version directory, so it survives
		// every update and rollback. The plugin is told where it is because it cannot derive the path -
		// the data root moves with the installation and in portable mode.
		var dataDirectory = Path.Combine(installed.PluginDirectory, PluginArtifactFiles.DataDirectoryName);
		TryCreateDataDirectory(dataDirectory);

		var environment = new Dictionary<string, string?>(StringComparer.Ordinal)
		{
			["MACRO_DECK_PLUGIN_MODE"] = "Managed",
			["MACRO_DECK_PLUGIN_HOST_URL"] = $"http://127.0.0.1:{hostPort}",
			["MACRO_DECK_PLUGIN_ID"] = entry.PluginId,
			["MACRO_DECK_PLUGIN_DATA_DIRECTORY"] = dataDirectory,
			["MACRO_DECK_PLUGIN_SECRET"] = secret,
			["MACRO_DECK_PLUGIN_INSTANCE_ID"] = Guid.CreateVersion7().ToString(),
			["MACRO_DECK_PLUGIN_LAUNCH_ID"] = launchId,
			["MACRO_DECK_PLUGIN_HOST_PROCESS_ID"] =
				HostProcessIdentity.ProcessId.ToString(CultureInfo.InvariantCulture),
			["MACRO_DECK_PLUGIN_HOST_STARTED_AT"] = HostProcessIdentity.StartedAtForLaunch()
				.ToString("O",
					CultureInfo.InvariantCulture),
			["ASPNETCORE_URLS"] = $"http://127.0.0.1:{healthPort}"
		};

		var request = new PluginProcessStartRequest
		{
			ExecutablePath = launchExecutablePath,
			WorkingDirectory = versionDirectory,
			Arguments = launchArguments,
			Environment = environment,
			BootstrapOutputMaxLines = _options.BootstrapOutputLines,
			BootstrapOutputMaxBytes = _options.BootstrapOutputBytes
		};

		IPluginProcess process;
		try
		{
			process = _launcher.Start(request);
		}
		catch (Exception ex)
		{
			_launchTokenService.Discard(launchId);

			await entry.Gate.WaitAsync(CancellationToken.None);
			try
			{
				entry.LastError = ex.Message;
				if (entry.StopRequests == stamp)
				{
					HandleAutomaticExitLocked(entry, _timeProvider.GetUtcNow(), false);
				}
			}
			finally
			{
				entry.Gate.Release();
			}

			return PluginSupervisorResult.Fail(PluginSupervisorError.LaunchFailed, ex.Message);
		}

		await _journal.Record(new PluginProcessJournalEntry
		{
			LaunchId = launchId,
			PluginId = entry.PluginId,
			ProcessId = process.Id,
			StartedAt = process.StartedAt
		});

		bool takenOverAfterStart;
		var stoppedAfterStart = false;
		await entry.Gate.WaitAsync(CancellationToken.None);
		try
		{
			entry.Process = process;
			entry.LaunchId = launchId;
			entry.HealthPort = healthPort;

			// Under the same gate that publishes entry.Process, so a suspend either sees this process
			// or this check sees its takeover.
			takenOverAfterStart = _takeovers.IsActive(entry.PluginId);
			if (takenOverAfterStart)
			{
				entry.PendingIntent = PluginStopReason.DevelopmentTakeover;
				entry.State = PluginRuntimeState.Stopping;
			}
			else if (entry.StopRequests != stamp || _hostShuttingDown || _sessionEnd.IsEnding)
			{
				// A stop that found no process yet recorded its reason in LastStopReason.
				entry.PendingIntent = entry.StopRequests != stamp
					? entry.LastStopReason
					: PluginStopReason.HostShutdown;
				entry.State = PluginRuntimeState.Stopping;
				stoppedAfterStart = true;
			}
		}
		finally
		{
			entry.Gate.Release();
		}

		_ = WatchForExit(entry, process, launchId);

		if (takenOverAfterStart)
		{
			_ = TerminateForTakeoverInBackground(entry, process, launchId);
			return TakenOver();
		}

		if (stoppedAfterStart)
		{
			_ = TerminateInBackground(entry, process, launchId, CancellationToken.None);
			return StopOvertookLaunch();
		}

		return PluginSupervisorResult.Ok();
	}

	private async Task WatchForExit(PluginRuntimeEntry entry, IPluginProcess process, string launchId)
	{
		try
		{
			await process.Exited;
			await FinalizeExit(entry, process, launchId);
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.ObserveExitFailed(_logger, entry.PluginId, ex);
		}
	}

	private static int BindEphemeralPort()
	{
		var listener = new TcpListener(IPAddress.Loopback, 0);
		try
		{
			listener.Start();
			return ((IPEndPoint)listener.LocalEndpoint).Port;
		}
		finally
		{
			listener.Stop();
		}
	}

	private static ProtocolEnvelope BuildGoodbyeEnvelope()
	{
		return new ProtocolEnvelope
		{
			Type = MessageTypes.SessionGoodbye,
			Id = Guid.CreateVersion7().ToString(),
			Payload = JsonSerializer.SerializeToElement(
				new SessionGoodbyePayload { Reason = "The supervisor is stopping this plugin." },
				PluginProtocolJson.Options)
		};
	}

	private static void ResetRestartBudget(PluginRuntimeEntry entry)
	{
		entry.Gate.Wait();
		try
		{
			entry.Attempt = 0;
			entry.RestartTimestamps.Clear();
			entry.StartupGraceRetried = false;
			entry.LastError = null;
		}
		finally
		{
			entry.Gate.Release();
		}
	}

	private static PluginSupervisorResult TakenOver()
	{
		return PluginSupervisorResult.Fail(PluginSupervisorError.TakenOverByDevelopmentBuild,
			"A development build has taken over this plugin id; it resumes when the takeover ends.");
	}

	private static PluginSupervisorResult SwitchedOff()
	{
		return PluginSupervisorResult.Fail(PluginSupervisorError.IntegrationSwitchedOff,
			"The plugin's integration is switched off; it starts when the integration is switched on.");
	}

	private PluginSupervisorResult NotSupervisable(string pluginId)
	{
		var selfRegistering = _sessionRegistry.Snapshot()
			.Any(session => session.Origin == PluginSessionOrigin.SelfRegistered
				&& string.Equals(session.PluginId, pluginId, StringComparison.Ordinal));

		return selfRegistering
			? PluginSupervisorResult.Fail(PluginSupervisorError.SelfRegistering,
				"This plugin registered itself with a Developer token; it manages its own process.")
			: PluginSupervisorResult.Fail(PluginSupervisorError.NotInstalled,
				"No installed version is active for this plugin id.");
	}


	private bool TryResolveInstalled(string pluginId, out InstalledPlugin? installed)
	{
		installed = SafeDiscover()
			.FirstOrDefault(p =>
				string.Equals(p.PluginId, pluginId, StringComparison.Ordinal) && p.ActiveVersion is not null);
		return installed is not null;
	}

	private IReadOnlyList<InstalledPlugin> SafeDiscover()
	{
		try
		{
			return [.. _catalog.Discover().Where(plugin => plugin.Versions.Count > 0)];
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.DiscoverFailed(_logger, ex);
			return [];
		}
	}

	private PluginRuntimeEntry GetOrCreateEntry(string pluginId)
	{
		lock (_entriesLock)
		{
			if (_entries.TryGetValue(pluginId, out var existing))
			{
				return existing;
			}

			var created = new PluginRuntimeEntry(pluginId);
			_entries[pluginId] = created;
			return created;
		}
	}

	private PluginRuntimeSnapshot BuildSnapshot(PluginRuntimeEntry entry, bool managed)
	{
		return new PluginRuntimeSnapshot
		{
			PluginId = entry.PluginId,
			DisplayName = string.IsNullOrEmpty(entry.DisplayName) ? entry.PluginId : entry.DisplayName,
			Version = string.IsNullOrEmpty(entry.Version) ? PluginRuntimeSnapshot.UnknownVersion : entry.Version,
			State = entry.State,
			Health = entry.Health,
			Managed = managed,
			ProcessId = entry.Process?.Id,
			LaunchId = entry.LaunchId,
			StartedAt = entry.StartedAt,
			LastExitCode = entry.LastExitCode,
			LastStopReason = entry.LastStopReason,
			LastExitAt = entry.LastExitAt,
			LastHeartbeatAt = entry.LastHeartbeatAt,
			LastHealthCheckAt = entry.LastHealthCheckAt,
			ConsecutiveHealthFailures = entry.ConsecutiveHealthFailures,
			RestartCount = entry.RestartCount,
			NextRestartAt = entry.NextRestartAt,
			LastError = entry.LastError,
			TakenOverByDevelopmentBuild = managed && _takeovers.IsActive(entry.PluginId),
			BootstrapOutput = entry.Process?.BootstrapOutput ?? entry.LastBootstrapOutput
		};
	}

	// Timestamps and captured output are excluded: they change on almost every tick for a healthy,
	// chatty plugin, which would turn the one-second tick into a one-hertz broadcast. Nothing is lost,
	// because output only becomes worth reading alongside a state, health or exit-code change.
	private static bool SnapshotEqualsIgnoringLiveness(PluginRuntimeSnapshot a, PluginRuntimeSnapshot b)
	{
		return a.PluginId == b.PluginId
			&& a.DisplayName == b.DisplayName
			&& a.Version == b.Version
			&& a.State == b.State
			&& a.Health == b.Health
			&& a.Managed == b.Managed
			&& a.ProcessId == b.ProcessId
			&& a.LaunchId == b.LaunchId
			&& a.StartedAt == b.StartedAt
			&& a.LastExitCode == b.LastExitCode
			&& a.LastStopReason == b.LastStopReason
			&& a.LastExitAt == b.LastExitAt
			&& a.ConsecutiveHealthFailures == b.ConsecutiveHealthFailures
			&& a.RestartCount == b.RestartCount
			&& a.NextRestartAt == b.NextRestartAt
			&& a.LastError == b.LastError
			&& a.TakenOverByDevelopmentBuild == b.TakenOverByDevelopmentBuild;
	}

	private async Task<PluginTrustGateDecision> EvaluateTrustGate(
		string pluginId,
		string version,
		PluginTrustResult onDisk,
		CancellationToken ct)
	{
		using var scope = _scopeFactory.CreateScope();
		var trustRecords = scope.ServiceProvider.GetRequiredService<IPluginTrustRecordRepository>();
		var baseline = scope.ServiceProvider.GetRequiredService<IPluginTrustBaseline>();

		var record = await trustRecords.GetVersion(pluginId, version);
		var baselineExists = await baseline.Exists(ct);

		return PluginTrustGate.Evaluate(PluginTrustRecordVerdicts.Parse(record?.AdmittedVerdict),
			record?.CertificateId,
			onDisk,
			baselineExists);
	}

	private async Task ApplyTrustGateAction(
		string pluginId,
		string version,
		PluginTrustGateAction action,
		PluginTrustResult onDisk)
	{
		if (action == PluginTrustGateAction.None)
		{
			return;
		}

		using var scope = _scopeFactory.CreateScope();
		var trustRecords = scope.ServiceProvider.GetRequiredService<IPluginTrustRecordRepository>();
		await trustRecords.Upsert(pluginId,
			version,
			PluginTrustRecordVerdicts.From(onDisk.Verdict),
			onDisk.CertificateId,
			onDisk.Signer,
			_timeProvider.GetUtcNow().UtcDateTime);
	}

	private async Task PublishRuntimeChanged(CancellationToken ct)
	{
		try
		{
			using var scope = _scopeFactory.CreateScope();
			var mediator = scope.ServiceProvider.GetRequiredService<IMediator>();
			await mediator.Publish(new PluginRuntimeChangedNotification(), ct);
		}
		catch (Exception ex)
		{
			PluginInfrastructureLog.PublishRuntimeChangedFailed(_logger, ex);
		}
	}

	private sealed class LaunchHold : IPluginLaunchHold
	{
		private readonly PluginSupervisor _supervisor;
		private readonly PluginRuntimeEntry _entry;
		private int _released;

		public LaunchHold(PluginSupervisor supervisor, PluginRuntimeEntry entry)
		{
			_supervisor = supervisor;
			_entry = entry;
		}

		public Task<PluginSupervisorResult> Start(CancellationToken cancellationToken = default)
		{
			ObjectDisposedException.ThrowIf(Volatile.Read(ref _released) != 0, this);
			return _supervisor.StartClaimed(_entry, cancellationToken);
		}

		public ValueTask DisposeAsync()
		{
			if (Interlocked.Exchange(ref _released, 1) == 0)
			{
				_entry.LaunchClaim.Release();
			}

			return ValueTask.CompletedTask;
		}
	}

	private sealed class PluginRuntimeEntry
	{
		public PluginRuntimeEntry(string pluginId)
		{
			PluginId = pluginId;
			DisplayName = pluginId;
		}

		public string PluginId { get; }

		public SemaphoreSlim Gate { get; } = new(1, 1);

		public SemaphoreSlim LaunchClaim { get; } = new(1, 1);

		public string DisplayName;
		public string Version = string.Empty;

		public string? MetadataSeededForVersion;

		public PluginRuntimeState State = PluginRuntimeState.Stopped;
		public PluginHealthState Health = PluginHealthState.Unknown;

		public IPluginProcess? Process;

		public IReadOnlyList<string> LastBootstrapOutput = [];

		public string? LaunchId;
		public int? HealthPort;
		public string? HealthPath;
		public int? HealthIntervalSeconds;
		public int? HealthTimeoutSeconds;
		public int? HealthUnhealthyThreshold;
		public TimeSpan? GracefulShutdownTimeout;

		public DateTimeOffset? StartedAt;
		public DateTimeOffset? RunningSince;
		public int? LastExitCode;
		public PluginStopReason LastStopReason = PluginStopReason.None;
		public DateTimeOffset? LastExitAt;
		public DateTimeOffset? LastHeartbeatAt;
		public DateTimeOffset? LastHealthCheckAt;
		public int ConsecutiveHealthFailures;
		public int RestartCount;
		public List<DateTimeOffset> RestartTimestamps { get; } = [];
		public int Attempt;
		public DateTimeOffset? NextRestartAt;
		public string? LastError;
		public bool StartupGraceRetried;
		public bool TerminalLaunchFailure;
		public bool LaunchInFlight;
		public CancellationTokenSource? LaunchCancel;
		public int StopRequests;

		public PluginStopReason PendingIntent = PluginStopReason.None;
	}
}
