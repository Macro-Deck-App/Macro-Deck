using System.Globalization;

namespace MacroDeckHost.Integrations.GamePerformance.State;

internal readonly record struct CounterSample(string InstanceName, double Value);

internal static class GpuCounterAggregation
{
	// Each engine instance summed, then the busiest engine, which is the figure Task Manager shows per process.
	public static double? Utilization(IReadOnlyList<CounterSample> samples, int processId)
	{
		ArgumentNullException.ThrowIfNull(samples);

		var perEngine = new Dictionary<string, double>(StringComparer.Ordinal);
		foreach (var sample in ForProcess(samples, processId))
		{
			perEngine[sample.Engine] = perEngine.GetValueOrDefault(sample.Engine) + sample.Value;
		}

		return perEngine.Count == 0 ? null : Math.Clamp(perEngine.Values.Max(), 0, 100);
	}

	public static long? DedicatedMemory(IReadOnlyList<CounterSample> samples, int processId)
	{
		ArgumentNullException.ThrowIfNull(samples);

		var found = false;
		var total = 0d;
		foreach (var sample in ForProcess(samples, processId))
		{
			found = true;
			total += sample.Value;
		}

		return found ? (long)total : null;
	}

	private static IEnumerable<(string Engine, double Value)> ForProcess(
		IReadOnlyList<CounterSample> samples,
		int processId)
	{
		var prefix = string.Create(CultureInfo.InvariantCulture, $"pid_{processId}_");
		foreach (var sample in samples)
		{
			if (sample.InstanceName.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)
				&& double.IsFinite(sample.Value))
			{
				yield return (sample.InstanceName[prefix.Length..], sample.Value);
			}
		}
	}
}
