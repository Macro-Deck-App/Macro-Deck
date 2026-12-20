using MacroDeck.Sdk;
using MacroDeck.Sdk.ConfigFlow;
using MacroDeck.Sdk.Decks;
using MacroDeck.Sdk.Events;
using MacroDeck.Sdk.Notifications;
using MacroDeck.Sdk.Scripts;
using MacroDeck.Sdk.Storage;
using MacroDeck.Sdk.Ui;
using MacroDeck.Sdk.Variables;
using MacroDeck.Sdk.Widgets;
using MacroDeckHost.Application.Ui.Resources;
using MacroDeckHost.Integrations.GamePerformance;
using MacroDeckHost.Integrations.GamePerformance.Native;
using MacroDeckHost.Integrations.GamePerformance.State;
using MacroDeckHost.Tests.UnitTests.AutoHotkey;
using MacroDeckHost.Tests.UnitTests.Ping;

namespace MacroDeckHost.Tests.UnitTests.GamePerformance;

internal sealed class FakeGameProcesses : IGameProcesses
{
	public int OwnProcessId { get; set; } = 1;

	public int? Foreground { get; set; }

	public Dictionary<int, GameProcess> Running { get; } = [];

	public HashSet<int> Fullscreen { get; } = [];

	public GameProcess Start(int processId, string processName, bool fullscreen = true)
	{
		var process = new GameProcess(processId,
			processName,
			processName + " Game",
			$@"C:\Games\{processName}.exe",
			new DateTime(2026, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(processId));
		Running[processId] = process;
		if (fullscreen)
		{
			Fullscreen.Add(processId);
		}

		return process;
	}

	public void Exit(int processId)
	{
		Running.Remove(processId);
		Fullscreen.Remove(processId);
	}

	public int? ForegroundProcessId()
	{
		return Foreground;
	}

	public GameProcess? Describe(int processId)
	{
		return Running.GetValueOrDefault(processId);
	}

	public bool IsFullscreen(int processId)
	{
		return Fullscreen.Contains(processId);
	}

	public bool IsRunning(GameProcess process)
	{
		return Running.TryGetValue(process.ProcessId, out var running) && running == process;
	}

	public GameProcess? FindByName(string processName)
	{
		return Running.Values.FirstOrDefault(process
			=> string.Equals(process.ProcessName, processName, StringComparison.OrdinalIgnoreCase));
	}

	public void Dispose()
	{
	}
}

internal sealed class FakeProcessMetrics : IProcessMetrics
{
	public ProcessUsage Usage { get; set; } = new(25, 80, 4L * 1024 * 1024 * 1024, 3L * 1024 * 1024 * 1024);

	public int Reads { get; private set; }

	public ProcessUsage Read(int processId)
	{
		Reads++;
		return Usage;
	}

	public void Dispose()
	{
	}
}

internal sealed class FakePresentSource : IPresentSource
{
	private readonly Queue<PresentSourceStart> _results;

	public FakePresentSource(params PresentSourceStart[] results)
	{
		_results = new Queue<PresentSourceStart>(results);
	}

	public PresentLog? Log { get; private set; }

	public int Starts { get; private set; }

	public bool IsRunning { get; set; }

	public PresentSourceStart Start(PresentLog log)
	{
		Log = log;
		Starts++;
		var result = _results.Count > 1 ? _results.Dequeue() : _results.Peek();
		IsRunning = result == PresentSourceStart.Started;
		return result;
	}

	public void Dispose()
	{
	}
}

internal sealed class FakePerformanceLogUsers : IPerformanceLogUsers
{
	public bool Member { get; set; }

	public PermissionGrant Grant { get; set; } = PermissionGrant.Added;

	public int Grants { get; private set; }

	public bool IsMemberOnRecord()
	{
		return Member;
	}

	public Task<PermissionGrant> GrantAsync(CancellationToken cancellationToken)
	{
		Grants++;
		if (Grant == PermissionGrant.Added)
		{
			Member = true;
		}

		return Task.FromResult(Grant);
	}
}

internal sealed class FakeExecutableIcons : IExecutableIcons
{
	public byte[]? ReadPng(string executablePath)
	{
		return null;
	}
}

internal sealed class FakeGamePerformanceContext : IIntegrationContext
{
	public FakePingVariables OwnVariables { get; } = new();

	public InMemoryStorage OwnStorage { get; } = new();

	public IVariableApi Variables => OwnVariables;

	public IIntegrationStorage Storage => OwnStorage;

	public IUiResourceRegistry UiResources { get; } = new BuiltInUiResources(GamePerformanceIntegration.IntegrationId,
		new UiResourceStore(),
		typeof(GamePerformanceIntegration));

	public IUserVariableApi UserVariables => throw new NotSupportedException();

	public IIntegrationConfig Config => throw new NotSupportedException();

	public IDeckNavigator Deck => throw new NotSupportedException();

	public IScriptApi Scripts => throw new NotSupportedException();

	public IWidgetApi Widgets => throw new NotSupportedException();

	public IEventPublisher Events => throw new NotSupportedException();

	public IUserNotifier Notifications => throw new NotSupportedException();
}

internal sealed class GameClock : TimeProvider
{
	private long _ticks;

	public override long TimestampFrequency => TimeSpan.TicksPerSecond;

	public override long GetTimestamp()
	{
		return Interlocked.Read(ref _ticks);
	}

	public void Advance(TimeSpan delta)
	{
		Interlocked.Add(ref _ticks, delta.Ticks);
	}

	public override ITimer CreateTimer(TimerCallback callback, object? state, TimeSpan dueTime, TimeSpan period)
	{
		return new StoppedTimer();
	}

	private sealed class StoppedTimer : ITimer
	{
		public bool Change(TimeSpan dueTime, TimeSpan period)
		{
			return true;
		}

		public void Dispose()
		{
		}

		public ValueTask DisposeAsync()
		{
			return ValueTask.CompletedTask;
		}
	}
}

internal sealed class GamePerformanceRig
{
	public GamePerformanceRig(params PresentSourceStart[] starts)
	{
		Source = new FakePresentSource(starts.Length == 0 ? [PresentSourceStart.Started] : starts);
		Integration = new GamePerformanceIntegration(new GamePerformanceMachine(() => Source,
				() => Processes,
				() => Metrics,
				Permission,
				new FakeExecutableIcons()),
			Time);
	}

	public GameClock Time { get; } = new();

	public FakePresentSource Source { get; }

	public FakeGameProcesses Processes { get; } = new();

	public FakeProcessMetrics Metrics { get; } = new();

	public FakePerformanceLogUsers Permission { get; } = new();

	public FakeGamePerformanceContext Context { get; } = new();

	public GamePerformanceIntegration Integration { get; }

	public PresentLog Log => Source.Log!;

	public Task StartAsync()
	{
		return Integration.InitializeAsync(Context);
	}

	public void Present(int processId, int frames, TimeSpan interval)
	{
		for (var frame = 0; frame < frames; frame++)
		{
			Time.Advance(interval);
			Log.Record(processId, Time.GetTimestamp(), PresentApi.Runtime, 42);
		}
	}
}
