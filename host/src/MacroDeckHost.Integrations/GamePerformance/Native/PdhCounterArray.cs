using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using MacroDeckHost.Integrations.GamePerformance.State;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

[SupportedOSPlatform("windows")]
internal sealed class PdhCounterArray : IDisposable
{
	private const uint PdhFmtDouble = 0x00000200;
	private const uint PdhFmtNoCap100 = 0x00008000;
	private const int PdhMoreData = unchecked((int)0x800007D2);
	private const int PdhCStatusValidData = 0x00000000;
	private const int PdhCStatusNewData = 0x00000001;

	private readonly string _path;

	private nint _query;
	private nint _counter;
	private bool _failed;
	private bool _primed;
	private bool _disposed;

	public PdhCounterArray(string path)
	{
		_path = path;
	}

	~PdhCounterArray()
	{
		Close();
	}

	public IReadOnlyList<CounterSample>? Read()
	{
		try
		{
			return ReadCore();
		}
		catch (Exception exception) when (exception is not OutOfMemoryException)
		{
			return null;
		}
	}

	public void Dispose()
	{
		Close();
		GC.SuppressFinalize(this);
	}

	private List<CounterSample>? ReadCore()
	{
		if (_disposed || _failed || _query == 0 && !Open())
		{
			return null;
		}

		if (PdhCollectQueryData(_query) != 0)
		{
			return null;
		}

		// The first collect of a rate counter spans no interval.
		if (!_primed)
		{
			_primed = true;
			return null;
		}

		return Format();
	}

	private bool Open()
	{
		if (PdhOpenQuery(null, nint.Zero, out var query) != 0)
		{
			_failed = true;
			return false;
		}

		// The English path, because counter set names are localized.
		if (PdhAddEnglishCounter(query, _path, nint.Zero, out var counter) != 0)
		{
			_ = PdhCloseQuery(query);
			_failed = true;
			return false;
		}

		_query = query;
		_counter = counter;
		return true;
	}

	private List<CounterSample> Format()
	{
		var bufferSize = 0u;
		if (PdhGetFormattedCounterArray(_counter,
				PdhFmtDouble | PdhFmtNoCap100,
				ref bufferSize,
				out _,
				nint.Zero)
			!= PdhMoreData
			|| bufferSize == 0)
		{
			return [];
		}

		var buffer = Marshal.AllocHGlobal((int)bufferSize);
		try
		{
			if (PdhGetFormattedCounterArray(_counter,
					PdhFmtDouble | PdhFmtNoCap100,
					ref bufferSize,
					out var itemCount,
					buffer)
				!= 0)
			{
				return [];
			}

			var samples = new List<CounterSample>((int)itemCount);
			var itemSize = Marshal.SizeOf<PdhFmtCounterValueItem>();
			for (var index = 0; index < itemCount; index++)
			{
				var item = Marshal.PtrToStructure<PdhFmtCounterValueItem>(buffer + index * itemSize);
				if (item.CStatus is not (PdhCStatusValidData or PdhCStatusNewData) || item.Name == nint.Zero)
				{
					continue;
				}

				if (Marshal.PtrToStringUni(item.Name) is { Length: > 0 } name)
				{
					samples.Add(new CounterSample(name, item.DoubleValue));
				}
			}

			return samples;
		}
		finally
		{
			Marshal.FreeHGlobal(buffer);
		}
	}

	private void Close()
	{
		if (_disposed)
		{
			return;
		}

		_disposed = true;
		if (_query != 0)
		{
			_ = PdhCloseQuery(_query);
			_query = 0;
		}
	}

	[DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhOpenQueryW")]
	private static extern int PdhOpenQuery(string? dataSource, nint userData, out nint query);

	[DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhAddEnglishCounterW")]
	private static extern int PdhAddEnglishCounter(nint query, string counterPath, nint userData, out nint counter);

	[DllImport("pdh.dll")]
	private static extern int PdhCollectQueryData(nint query);

	[DllImport("pdh.dll", CharSet = CharSet.Unicode, EntryPoint = "PdhGetFormattedCounterArrayW")]
	private static extern int PdhGetFormattedCounterArray(
		nint counter,
		uint format,
		ref uint bufferSize,
		out uint itemCount,
		nint items);

	[DllImport("pdh.dll")]
	private static extern int PdhCloseQuery(nint query);

	[StructLayout(LayoutKind.Sequential)]
	private struct PdhFmtCounterValueItem
	{
		public nint Name;
		public int CStatus;
		private readonly int _padding;
		public double DoubleValue;
	}
}
