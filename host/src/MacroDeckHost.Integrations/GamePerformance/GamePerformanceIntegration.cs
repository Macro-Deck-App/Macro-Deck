using MacroDeck.Localization;
using MacroDeck.Sdk;
using MacroDeck.Sdk.Actions;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Logging;
using MacroDeck.Sdk.Variables;
using MacroDeckHost.Integrations.GamePerformance.Configuration;
using MacroDeckHost.Integrations.GamePerformance.Native;
using MacroDeckHost.Integrations.GamePerformance.State;
using MacroDeckHost.Integrations.GamePerformance.Variables;
using MacroDeckHost.Integrations.GamePerformance.Widgets;
using Serilog;
using Strings = MacroDeckHost.Localization.AppStrings.Integrations.GamePerformance;

namespace MacroDeckHost.Integrations.GamePerformance;

[MacroDeckIntegration(Platforms = MacroDeckPlatform.Windows, EnabledByDefault = false)]
public sealed partial class GamePerformanceIntegration
	: IIntegration,
		IConfigFlowProvider,
		IIntegrationIconProvider,
		IDisposable
{
	public const string IntegrationId = "app.macro-deck.game-performance";

	internal static readonly TimeSpan TickInterval = TimeSpan.FromMilliseconds(500);

	internal static readonly TimeSpan CollectorRetry = TimeSpan.FromSeconds(10);

	private const string GameIconResource = "game-icon";
	private const string PngMediaType = "image/png";

	private static readonly ILogger _logger = IntegrationLog.For<GamePerformanceIntegration>(IntegrationId);

	private static readonly byte[] _icon = LoadIcon();

	private static readonly TimeSpan _historyRetry = TimeSpan.FromSeconds(5);

	private readonly GamePerformanceMachine _machine;
	private readonly TimeProvider _time;
	private readonly GamePerformanceHub _hub = new();
	private readonly SemaphoreSlim _lifecycle = new(1, 1);
	private readonly Lock _collectorSync = new();

	private IIntegrationContext? _context;
	private GamePerformanceSettings _settings = GamePerformanceSettings.Automatic;
	private PresentLog? _log;
	private IPresentSource? _source;
	private IGameProcesses? _processes;
	private IProcessMetrics? _metrics;
	private GameTracker? _tracker;
	private CollectorAccess _access = CollectorAccess.Unavailable;
	private bool _granted;
	private long? _collectorAttempt;
	private IVariableHistoryWindow? _fpsHistory;
	private IVariableHistoryWindow? _frameTimeHistory;
	private long? _historyAttempt;
	private string? _iconPath;
	private (bool IsRunning, int ProcessId) _published;
	private CancellationTokenSource? _stop;
	private Task? _loop;

	public GamePerformanceIntegration()
		: this(GamePerformanceMachine.CreateDefault(), TimeProvider.System)
	{
	}

	internal GamePerformanceIntegration(GamePerformanceMachine machine, TimeProvider time)
	{
		_machine = machine;
		_time = time;
		_ui = new GamePerformanceUiProvider(_hub);
	}

	private enum CollectorAccess
	{
		Ready,
		PermissionMissing,
		SignOutPending,
		Unavailable
	}

	public string Id => IntegrationId;

	public LocalizedText Name => Strings.Name();

	public string Version => "1.0.0";

	public bool IsInitialized { get; private set; }

	public IReadOnlyList<IActionDefinition> Actions => [];

	public string IconMimeType => "image/svg+xml";

	public bool AllowsMultipleConfigurations => false;

	public bool RequiresConfiguration => false;

	public void Dispose()
	{
		ShutdownAsync().GetAwaiter().GetResult();
		_lifecycle.Dispose();
	}

	public byte[] GetIcon()
	{
		return _icon;
	}

	public IConfigFlow CreateConfigFlow()
	{
		return new GamePerformanceConfigFlow(LoadSettingsAsync, SaveSettingsAsync);
	}

	public async Task InitializeAsync(IIntegrationContext context)
	{
		ArgumentNullException.ThrowIfNull(context);

		await _lifecycle.WaitAsync().ConfigureAwait(false);
		try
		{
			await StopAsync().ConfigureAwait(false);

			_context = context;
			_settings = await GamePerformanceSettingsStore.ReadAsync(context.Storage, _logger).ConfigureAwait(false);
			_log = new PresentLog(_time.TimestampFrequency);
			_source = _machine.PresentSource();
			_processes = _machine.Processes();
			_metrics = _machine.Metrics();
			_tracker = new GameTracker(_log, _processes, _metrics, _time);
			_tracker.Configure(_settings);
			var access = StartCollector();
			_logger.Information("Game performance collector: {Access}", access);

			_stop = new CancellationTokenSource();
			var token = _stop.Token;
			_loop = Task.Run(() => LoopAsync(token), CancellationToken.None);
			IsInitialized = true;
		}
		finally
		{
			_lifecycle.Release();
		}
	}

	public async Task ShutdownAsync()
	{
		await _lifecycle.WaitAsync().ConfigureAwait(false);
		try
		{
			await StopAsync().ConfigureAwait(false);
		}
		finally
		{
			_lifecycle.Release();
		}
	}

	internal async Task TickAsync(CancellationToken cancellationToken)
	{
		if (_tracker is not { } tracker || _context is not { } context)
		{
			return;
		}

		RecoverCollector();
		var snapshot = tracker.Tick();
		_hub.Update(snapshot);
		await UpdateIconAsync(context, snapshot, cancellationToken).ConfigureAwait(false);
		await EnsureHistoryAsync(context, cancellationToken).ConfigureAwait(false);

		if (_published != (snapshot.IsRunning, snapshot.ProcessId))
		{
			_published = (snapshot.IsRunning, snapshot.ProcessId);
			_ = context.Variables.RequestRefreshAsync(cancellationToken);
		}
	}

	private CollectorAccess StartCollector()
	{
		lock (_collectorSync)
		{
			if (_source is not { } source || _log is not { } log)
			{
				return CollectorAccess.Unavailable;
			}

			_collectorAttempt = _time.GetTimestamp();
			_access = source.Start(log) switch
			{
				PresentSourceStart.Started => CollectorAccess.Ready,
				PresentSourceStart.AccessDenied when _granted || _machine.PerformanceLogUsers.IsMemberOnRecord()
					=> CollectorAccess.SignOutPending,
				PresentSourceStart.AccessDenied => CollectorAccess.PermissionMissing,
				_ => CollectorAccess.Unavailable
			};
			return _access;
		}
	}

	private void RecoverCollector()
	{
		lock (_collectorSync)
		{
			if (_source is not { IsRunning: false }
				|| _access is not (CollectorAccess.Ready or CollectorAccess.Unavailable)
				|| _collectorAttempt is { } attempt && _time.GetElapsedTime(attempt) < CollectorRetry)
			{
				return;
			}

			if (StartCollector() == CollectorAccess.Ready)
			{
				_logger.Information("Game performance collector restarted");
			}
		}
	}

	private async Task LoopAsync(CancellationToken cancellationToken)
	{
		using var timer = new PeriodicTimer(TickInterval, _time);
		try
		{
			while (await timer.WaitForNextTickAsync(cancellationToken).ConfigureAwait(false))
			{
				try
				{
					await TickAsync(cancellationToken).ConfigureAwait(false);
				}
				catch (Exception exception) when (exception is not OperationCanceledException)
				{
					_logger.Warning(exception, "Reading game performance failed");
				}
			}
		}
		catch (OperationCanceledException)
		{
		}
	}

	private async Task UpdateIconAsync(
		IIntegrationContext context,
		GamePerformanceSnapshot snapshot,
		CancellationToken cancellationToken)
	{
		if (snapshot.ExecutablePath == _iconPath)
		{
			return;
		}

		_iconPath = snapshot.ExecutablePath;
		if (_iconPath is null || _machine.Icons.ReadPng(_iconPath) is not { } png)
		{
			_hub.SetIcon(null);
			return;
		}

		try
		{
			// One fixed name, so each game replaces the previous icon instead of filling the resource quota.
			_hub.SetIcon(await context.UiResources.RegisterAsync(GameIconResource,
					png,
					PngMediaType,
					cancellationToken)
				.ConfigureAwait(false));
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			_logger.Debug(exception, "The game icon could not be registered");
			_hub.SetIcon(null);
		}
	}

	private async Task EnsureHistoryAsync(IIntegrationContext context, CancellationToken cancellationToken)
	{
		if (_fpsHistory is not null && _frameTimeHistory is not null)
		{
			return;
		}

		var now = _time.GetTimestamp();
		if (_historyAttempt is { } attempt && _time.GetElapsedTime(attempt, now) < _historyRetry)
		{
			return;
		}

		_historyAttempt = now;
		_fpsHistory ??= await OpenHistoryAsync(context, GamePerformanceVariables.Fps, cancellationToken)
			.ConfigureAwait(false);
		_frameTimeHistory ??= await OpenHistoryAsync(context, GamePerformanceVariables.FrameTimeMax, cancellationToken)
			.ConfigureAwait(false);
		_hub.SetHistory(_fpsHistory?.Values, _frameTimeHistory?.Values);
	}

	private async Task<IVariableHistoryWindow?> OpenHistoryAsync(
		IIntegrationContext context,
		string variableName,
		CancellationToken cancellationToken)
	{
		try
		{
			var window = await context.Variables
				.OpenHistoryAsync(variableName, GamePerformanceHub.HistoryCapacity, cancellationToken)
				.ConfigureAwait(false);
			window.Changed += OnHistoryChanged;
			return window;
		}
		catch (VariableHistoryException exception)
		{
			_logger.Debug(exception, "The history of {Variable} is not available yet", variableName);
			return null;
		}
	}

	private void OnHistoryChanged(object? sender, EventArgs args)
	{
		_hub.SetHistory(_fpsHistory?.Values, _frameTimeHistory?.Values);
	}

	private async Task StopAsync()
	{
		IsInitialized = false;
		if (_stop is { } stop)
		{
			await stop.CancelAsync().ConfigureAwait(false);
			if (_loop is { } loop)
			{
				await loop.ConfigureAwait(false);
			}

			stop.Dispose();
		}

		_stop = null;
		_loop = null;

		foreach (var window in new[] { _fpsHistory, _frameTimeHistory })
		{
			if (window is not null)
			{
				window.Changed -= OnHistoryChanged;
				await window.DisposeAsync().ConfigureAwait(false);
			}
		}

		_fpsHistory = null;
		_frameTimeHistory = null;
		_historyAttempt = null;

		lock (_collectorSync)
		{
			_source?.Dispose();
			_source = null;
			_access = CollectorAccess.Unavailable;
			_collectorAttempt = null;
		}

		_processes?.Dispose();
		_metrics?.Dispose();
		_processes = null;
		_metrics = null;
		_tracker = null;
		_log = null;
		_iconPath = null;
		_published = default;
		_hub.Reset();
	}

	private Task<GamePerformanceSettings?> LoadSettingsAsync(CancellationToken cancellationToken)
	{
		return Task.FromResult(IsInitialized ? _settings : null);
	}

	private async Task SaveSettingsAsync(GamePerformanceSettings settings, CancellationToken cancellationToken)
	{
		if (_context is not { } context)
		{
			return;
		}

		await GamePerformanceSettingsStore.WriteAsync(context.Storage, settings, cancellationToken)
			.ConfigureAwait(false);
		_settings = settings;
		if (_tracker is { } tracker)
		{
			tracker.Configure(settings);
		}
	}

	private static byte[] LoadIcon()
	{
		var assembly = typeof(GamePerformanceIntegration).Assembly;
		using var stream = assembly.GetManifestResourceStream(
			$"{typeof(GamePerformanceIntegration).Namespace}.Icons.game-performance-icon.svg")!;
		using var memory = new MemoryStream();
		stream.CopyTo(memory);
		return memory.ToArray();
	}
}
