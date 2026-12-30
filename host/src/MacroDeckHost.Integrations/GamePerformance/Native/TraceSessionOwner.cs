using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

internal sealed record TraceSessionOwner(int ProcessId, long StartTicks)
{
	public static TraceSessionOwner Of(Process process)
	{
		ArgumentNullException.ThrowIfNull(process);

		return new TraceSessionOwner(process.Id, process.StartTime.ToUniversalTime().Ticks);
	}

	public static TraceSessionOwner? FromSessionName(string sessionName, string userPrefix)
	{
		if (!sessionName.StartsWith(userPrefix, StringComparison.Ordinal))
		{
			return null;
		}

		var parts = sessionName[userPrefix.Length..].Split('-');
		return parts.Length == 2
			&& int.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out var processId)
			&& long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out var startTicks)
				? new TraceSessionOwner(processId, startTicks)
				: null;
	}

	public string SessionName(string userPrefix)
	{
		return string.Create(CultureInfo.InvariantCulture, $"{userPrefix}{ProcessId}-{StartTicks}");
	}

	public bool IsRunning()
	{
		try
		{
			using var process = Process.GetProcessById(ProcessId);
			return Of(process) == this;
		}
		catch (Win32Exception)
		{
			// An elevated process hides its start time, so it counts as the owner rather than losing its session.
			return true;
		}
		catch (Exception exception) when (exception is ArgumentException or InvalidOperationException)
		{
			return false;
		}
	}
}
