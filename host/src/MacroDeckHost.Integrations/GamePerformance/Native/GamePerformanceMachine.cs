using System.Runtime.Versioning;
using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

internal enum PresentSourceStart
{
	Started,
	AccessDenied,
	Failed
}

internal interface IPresentSource : IDisposable
{
	bool IsRunning { get; }

	PresentSourceStart Start(PresentLog log);
}

internal sealed record GameProcess(
	int ProcessId,
	string ProcessName,
	string DisplayName,
	string? ExecutablePath,
	DateTime? StartTime);

internal interface IGameProcesses : IDisposable
{
	int OwnProcessId { get; }

	int? ForegroundProcessId();

	GameProcess? Describe(int processId);

	bool IsFullscreen(int processId);

	bool IsRunning(GameProcess process);

	GameProcess? FindByName(string processName);
}

internal sealed record ProcessUsage(double? CpuPercent, double? GpuPercent, long? RamBytes, long? VramBytes)
{
	public static readonly ProcessUsage None = new(null, null, null, null);
}

internal interface IProcessMetrics : IDisposable
{
	ProcessUsage Read(int processId);
}

internal enum PermissionGrant
{
	Added,
	Declined,
	Failed
}

internal interface IPerformanceLogUsers
{
	bool IsMemberOnRecord();

	Task<PermissionGrant> GrantAsync(CancellationToken cancellationToken);
}

internal interface IExecutableIcons
{
	byte[]? ReadPng(string executablePath);
}

internal sealed record GamePerformanceMachine(
	Func<IPresentSource> PresentSource,
	Func<IGameProcesses> Processes,
	Func<IProcessMetrics> Metrics,
	IPerformanceLogUsers PerformanceLogUsers,
	IExecutableIcons Icons)
{
	public static GamePerformanceMachine CreateDefault()
	{
		if (!OperatingSystem.IsWindows())
		{
			return Unsupported;
		}

		return CreateWindows();
	}

	[SupportedOSPlatform("windows")]
	private static GamePerformanceMachine CreateWindows()
	{
		return new GamePerformanceMachine(() => new EtwPresentTrace(),
			() => new WindowsGameProcesses(),
			() => new WindowsProcessMetrics(),
			new WindowsPerformanceLogUsers(),
			new WindowsExecutableIcons());
	}

	private static GamePerformanceMachine Unsupported
		=> new(() => new UnsupportedPresentSource(),
			() => new UnsupportedGameProcesses(),
			() => new UnsupportedProcessMetrics(),
			new UnsupportedPerformanceLogUsers(),
			new UnsupportedExecutableIcons());

	private sealed class UnsupportedPresentSource : IPresentSource
	{
		public bool IsRunning => false;

		public PresentSourceStart Start(PresentLog log)
		{
			return PresentSourceStart.Failed;
		}

		public void Dispose()
		{
		}
	}

	private sealed class UnsupportedGameProcesses : IGameProcesses
	{
		public int OwnProcessId => Environment.ProcessId;

		public int? ForegroundProcessId()
		{
			return null;
		}

		public GameProcess? Describe(int processId)
		{
			return null;
		}

		public bool IsFullscreen(int processId)
		{
			return false;
		}

		public bool IsRunning(GameProcess process)
		{
			return false;
		}

		public GameProcess? FindByName(string processName)
		{
			return null;
		}

		public void Dispose()
		{
		}
	}

	private sealed class UnsupportedProcessMetrics : IProcessMetrics
	{
		public ProcessUsage Read(int processId)
		{
			return ProcessUsage.None;
		}

		public void Dispose()
		{
		}
	}

	private sealed class UnsupportedPerformanceLogUsers : IPerformanceLogUsers
	{
		public bool IsMemberOnRecord()
		{
			return false;
		}

		public Task<PermissionGrant> GrantAsync(CancellationToken cancellationToken)
		{
			return Task.FromResult(PermissionGrant.Failed);
		}
	}

	private sealed class UnsupportedExecutableIcons : IExecutableIcons
	{
		public byte[]? ReadPng(string executablePath)
		{
			return null;
		}
	}
}
