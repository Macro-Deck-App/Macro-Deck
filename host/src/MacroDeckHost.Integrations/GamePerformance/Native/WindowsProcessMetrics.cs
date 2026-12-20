using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.Versioning;
using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

[SupportedOSPlatform("windows")]
internal sealed class WindowsProcessMetrics : IProcessMetrics
{
	private const string GpuEnginePath = @"\GPU Engine(*)\Utilization Percentage";
	private const string GpuMemoryPath = @"\GPU Process Memory(*)\Dedicated Usage";

	private readonly PdhCounterArray _engines = new(GpuEnginePath);
	private readonly PdhCounterArray _memory = new(GpuMemoryPath);

	private int _processId;
	private TimeSpan? _cpuTime;
	private long _cpuTimestamp;

	public ProcessUsage Read(int processId)
	{
		var engines = _engines.Read();
		var memory = _memory.Read();

		double? cpu = null;
		long? ram = null;
		try
		{
			using var process = Process.GetProcessById(processId);
			ram = process.WorkingSet64;
			cpu = CpuPercent(processId, process.TotalProcessorTime);
		}
		catch (Exception exception) when (exception is ArgumentException
			or InvalidOperationException
			or Win32Exception
			or NotSupportedException)
		{
			_cpuTime = null;
		}

		return new ProcessUsage(cpu,
			engines is null ? null : GpuCounterAggregation.Utilization(engines, processId),
			ram,
			memory is null ? null : GpuCounterAggregation.DedicatedMemory(memory, processId));
	}

	public void Dispose()
	{
		_engines.Dispose();
		_memory.Dispose();
	}

	private double? CpuPercent(int processId, TimeSpan cpuTime)
	{
		var now = Stopwatch.GetTimestamp();
		var previous = processId == _processId ? _cpuTime : null;
		var elapsed = Stopwatch.GetElapsedTime(_cpuTimestamp, now);
		_processId = processId;
		_cpuTime = cpuTime;
		_cpuTimestamp = now;

		if (previous is not { } before || elapsed <= TimeSpan.Zero)
		{
			return null;
		}

		var used = (cpuTime - before).TotalMilliseconds / (elapsed.TotalMilliseconds * Environment.ProcessorCount);
		return Math.Clamp(used * 100, 0, 100);
	}
}
