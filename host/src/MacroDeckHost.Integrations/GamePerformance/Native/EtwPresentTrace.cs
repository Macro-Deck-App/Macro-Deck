using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Security.Principal;
using MacroDeck.Sdk.Logging;
using MacroDeckHost.Integrations.GamePerformance.State;
using Serilog;

namespace MacroDeckHost.Integrations.GamePerformance.Native;

[SupportedOSPlatform("windows")]
internal sealed class EtwPresentTrace : IPresentSource
{
	private const string SessionNamePrefix = "MacroDeck-GamePerformance-";

	private const int ErrorSuccess = 0;
	private const int ErrorAccessDenied = 5;
	private const int ErrorAlreadyExists = 183;
	private const int ErrorMoreData = 234;

	private const uint WnodeFlagTracedGuid = 0x00020000;
	private const uint EventTraceRealTimeMode = 0x00000100;
	private const uint EventTraceControlStop = 1;
	private const uint EventControlCodeEnableProvider = 1;
	private const byte TraceLevelVerbose = 5;
	private const uint ProcessTraceModeRealTime = 0x00000100;
	private const uint ProcessTraceModeRawTimestamp = 0x00001000;
	private const uint ProcessTraceModeEventRecord = 0x10000000;
	private const ulong InvalidProcessTraceHandle = ulong.MaxValue;
	private const uint EventFilterTypeEventId = 0x80000200;
	private const uint QueryPerformanceCounterClock = 1;
	private const uint BufferSizeKilobytes = 16;
	private const uint FlushTimerSeconds = 1;

	private const int PropertiesSize = 120;
	private const int MaxSessionNameChars = 1024;
	private const int PropertiesBufferSize = PropertiesSize + MaxSessionNameChars * 2;
	private const int WnodeBufferSizeOffset = 0;
	private const int WnodeClientContextOffset = 40;
	private const int WnodeFlagsOffset = 44;
	private const int BufferSizeOffset = 48;
	private const int LogFileModeOffset = 64;
	private const int FlushTimerOffset = 68;
	private const int LogFileNameOffsetOffset = 112;
	private const int LoggerNameOffsetOffset = 116;

	private const int MaxQueriedSessions = 64;
	private const int QueriedPropertiesSize = PropertiesBufferSize + MaxSessionNameChars * 2;

	private const int LogFileSize = 448;
	private const int LogFileLoggerNameOffset = 8;
	private const int LogFileProcessTraceModeOffset = 28;
	private const int LogFileEventCallbackOffset = 424;

	private const int EnableParametersSize = 48;
	private const int EnableParametersFilterOffset = 32;
	private const int EnableParametersFilterCountOffset = 40;
	private const uint EnableTraceParametersVersion2 = 2;
	private const int FilterDescriptorSize = 16;

	private const int RecordProcessIdOffset = 12;
	private const int RecordTimestampOffset = 16;
	private const int RecordProviderIdOffset = 24;
	private const int RecordEventIdOffset = 40;

	private const ushort DxgiPresentStart = 42;
	private const ushort D3D9PresentStart = 1;
	private const ushort DxgKrnlPresent = 184;
	private const ushort DxgKrnlPresentHistoryStart = 171;
	private const ulong RuntimePresentKeyword = 0x2;
	private const ulong DxgKrnlPresentKeyword = 0x8000000;
	private const int ErrorCancelled = 1223;

	private static readonly Guid _dxgi = new("ca11c036-0102-4a2d-a6ad-f03cfed5d3c9");
	private static readonly Guid _d3D9 = new("783aca0a-790e-4d7f-8451-aa850511c6b9");
	private static readonly Guid _dxgKrnl = new("802ec45a-1e99-4b83-9920-87c98277ba9d");

	private static readonly ILogger _logger
		= IntegrationLog.For<EtwPresentTrace>(GamePerformanceIntegration.IntegrationId);

	private readonly Lock _sync = new();

	private readonly EventRecordCallback _callback;

	// Session names are machine-wide, so each process gets its own and a second Macro Deck instance or
	// another signed-in user never stops this collector.
	private readonly string _userPrefix = CurrentUserPrefix();
	private readonly string _sessionName;

	private PresentLog? _log;
	private nint _properties;
	private nint _logFile;
	private nint _loggerName;
	private ulong _session;
	private ulong _trace = InvalidProcessTraceHandle;
	private Thread? _thread;
	private bool _running;

	public EtwPresentTrace()
		: this(CurrentOwner())
	{
	}

	internal EtwPresentTrace(TraceSessionOwner owner)
	{
		_sessionName = owner.SessionName(_userPrefix);
		_callback = OnEvent;
	}

	[UnmanagedFunctionPointer(CallingConvention.Winapi)]
	private delegate void EventRecordCallback(nint eventRecord);

	public bool IsRunning
	{
		get
		{
			lock (_sync)
			{
				return _running;
			}
		}
	}

	public PresentSourceStart Start(PresentLog log)
	{
		ArgumentNullException.ThrowIfNull(log);

		lock (_sync)
		{
			if (_running)
			{
				return PresentSourceStart.Started;
			}

			if (nint.Size != 8)
			{
				return PresentSourceStart.Failed;
			}

			_log = log;
			try
			{
				var started = StartCore();
				if (started != PresentSourceStart.Started)
				{
					Release();
				}

				return started;
			}
			catch (Exception exception) when (exception is not OutOfMemoryException)
			{
				Release();
				return PresentSourceStart.Failed;
			}
		}
	}

	public void Dispose()
	{
		Thread? thread;
		lock (_sync)
		{
			thread = _thread;
			Release();
		}

		thread?.Join(TimeSpan.FromSeconds(2));
	}

	private PresentSourceStart StartCore()
	{
		_properties = Marshal.AllocHGlobal(PropertiesBufferSize);
		StopAbandonedSessions();
		InitializeProperties(_properties);
		var status = StartTrace(out _session, _sessionName, _properties);
		if (status == ErrorAlreadyExists)
		{
			InitializeProperties(_properties);
			_ = ControlTrace(0, _sessionName, _properties, EventTraceControlStop);
			InitializeProperties(_properties);
			status = StartTrace(out _session, _sessionName, _properties);
		}

		if (status == ErrorAccessDenied)
		{
			return PresentSourceStart.AccessDenied;
		}

		if (status != ErrorSuccess)
		{
			return PresentSourceStart.Failed;
		}

		var runtime = Enable(_dxgi, RuntimePresentKeyword, [DxgiPresentStart]);
		var d3D9 = Enable(_d3D9, RuntimePresentKeyword, [D3D9PresentStart]);
		var kernel = Enable(_dxgKrnl, DxgKrnlPresentKeyword, [DxgKrnlPresent, DxgKrnlPresentHistoryStart]);
		if (runtime != ErrorSuccess && d3D9 != ErrorSuccess && kernel != ErrorSuccess)
		{
			return runtime == ErrorAccessDenied ? PresentSourceStart.AccessDenied : PresentSourceStart.Failed;
		}

		_logFile = Marshal.AllocHGlobal(LogFileSize);
		Clear(_logFile, LogFileSize);
		_loggerName = Marshal.StringToHGlobalUni(_sessionName);
		Marshal.WriteIntPtr(_logFile, LogFileLoggerNameOffset, _loggerName);
		Marshal.WriteInt32(_logFile,
			LogFileProcessTraceModeOffset,
			unchecked((int)(ProcessTraceModeRealTime | ProcessTraceModeEventRecord | ProcessTraceModeRawTimestamp)));
		Marshal.WriteIntPtr(_logFile, LogFileEventCallbackOffset, Marshal.GetFunctionPointerForDelegate(_callback));

		_trace = OpenTrace(_logFile);
		if (_trace == InvalidProcessTraceHandle)
		{
			return PresentSourceStart.Failed;
		}

		var trace = _trace;
		_thread = new Thread(() => Consume(trace))
		{
			IsBackground = true, Name = "Game performance ETW"
		};
		_thread.Start();
		_running = true;
		return PresentSourceStart.Started;
	}

	// A session survives a crashed host, and Windows only allows a limited number of them.
	private void StopAbandonedSessions()
	{
		foreach (var name in SessionNames())
		{
			if (TraceSessionOwner.FromSessionName(name, _userPrefix) is { } owner && !owner.IsRunning())
			{
				InitializeProperties(_properties);
				_ = ControlTrace(0, name, _properties, EventTraceControlStop);
			}
		}
	}

	private static List<string> SessionNames()
	{
		var buffer = Marshal.AllocHGlobal(MaxQueriedSessions * QueriedPropertiesSize);
		try
		{
			Clear(buffer, MaxQueriedSessions * QueriedPropertiesSize);
			var sessions = new nint[MaxQueriedSessions];
			for (var index = 0; index < sessions.Length; index++)
			{
				var properties = buffer + index * QueriedPropertiesSize;
				Marshal.WriteInt32(properties, WnodeBufferSizeOffset, QueriedPropertiesSize);
				Marshal.WriteInt32(properties, LoggerNameOffsetOffset, PropertiesSize);
				Marshal.WriteInt32(properties, LogFileNameOffsetOffset, PropertiesBufferSize);
				sessions[index] = properties;
			}

			var status = QueryAllTraces(sessions, MaxQueriedSessions, out var count);
			return status is ErrorSuccess or ErrorMoreData
				? sessions.Take((int)Math.Min(count, MaxQueriedSessions))
					.Select(properties => Marshal.PtrToStringUni(properties + PropertiesSize) ?? string.Empty)
					.ToList()
				: [];
		}
		finally
		{
			Marshal.FreeHGlobal(buffer);
		}
	}

	private int Enable(Guid provider, ulong keyword, ushort[] eventIds)
	{
		var filter = Marshal.AllocHGlobal(4 + eventIds.Length * 2);
		var descriptor = Marshal.AllocHGlobal(FilterDescriptorSize);
		var parameters = Marshal.AllocHGlobal(EnableParametersSize);
		try
		{
			Marshal.WriteByte(filter, 0, 1);
			Marshal.WriteByte(filter, 1, 0);
			Marshal.WriteInt16(filter, 2, (short)eventIds.Length);
			for (var index = 0; index < eventIds.Length; index++)
			{
				Marshal.WriteInt16(filter, 4 + index * 2, (short)eventIds[index]);
			}

			Marshal.WriteInt64(descriptor, 0, filter);
			Marshal.WriteInt32(descriptor, 8, 4 + eventIds.Length * 2);
			Marshal.WriteInt32(descriptor, 12, unchecked((int)EventFilterTypeEventId));

			Clear(parameters, EnableParametersSize);
			Marshal.WriteInt32(parameters, 0, (int)EnableTraceParametersVersion2);
			Marshal.WriteIntPtr(parameters, EnableParametersFilterOffset, descriptor);
			Marshal.WriteInt32(parameters, EnableParametersFilterCountOffset, 1);

			var status = EnableTraceEx2(_session,
				provider,
				EventControlCodeEnableProvider,
				TraceLevelVerbose,
				keyword,
				0,
				0,
				parameters);

			// Older Windows builds reject the event id filter; the keyword alone still works there.
			if (status is not (ErrorSuccess or ErrorAccessDenied))
			{
				status = EnableTraceEx2(_session,
					provider,
					EventControlCodeEnableProvider,
					TraceLevelVerbose,
					keyword,
					0,
					0,
					nint.Zero);
			}

			return status;
		}
		finally
		{
			Marshal.FreeHGlobal(parameters);
			Marshal.FreeHGlobal(descriptor);
			Marshal.FreeHGlobal(filter);
		}
	}

	private void Consume(ulong trace)
	{
		var status = ProcessTrace([trace], 1, nint.Zero, nint.Zero);
		if (status is not 0 and not ErrorCancelled)
		{
			_logger.Warning("Game performance event tracing stopped with error {Status}", status);
		}

		lock (_sync)
		{
			if (_trace == trace)
			{
				_logger.Warning("Game performance event tracing ended unexpectedly");
				Release();
			}
		}
	}

	private void OnEvent(nint record)
	{
		if (_log is not { } log)
		{
			return;
		}

		var provider = Marshal.PtrToStructure<Guid>(record + RecordProviderIdOffset);
		var eventId = (ushort)Marshal.ReadInt16(record, RecordEventIdOffset);
		PresentApi api;
		if (provider == _dxgi && eventId == DxgiPresentStart || provider == _d3D9 && eventId == D3D9PresentStart)
		{
			api = PresentApi.Runtime;
		}
		else if (provider == _dxgKrnl && eventId is DxgKrnlPresent or DxgKrnlPresentHistoryStart)
		{
			api = PresentApi.Kernel;
		}
		else
		{
			return;
		}

		log.Record(Marshal.ReadInt32(record, RecordProcessIdOffset),
			Marshal.ReadInt64(record, RecordTimestampOffset),
			api,
			eventId);
	}

	private void Release()
	{
		_running = false;
		if (_trace != InvalidProcessTraceHandle)
		{
			_ = CloseTrace(_trace);
			_trace = InvalidProcessTraceHandle;
		}

		if (_properties != nint.Zero)
		{
			if (_session != 0)
			{
				InitializeProperties(_properties);
				// Windows reuses the handle of a session somebody else stopped, so stopping by handle could
				// end a session of another owner.
				_ = ControlTrace(0, _sessionName, _properties, EventTraceControlStop);
				_session = 0;
			}

			Marshal.FreeHGlobal(_properties);
			_properties = nint.Zero;
		}

		if (_logFile != nint.Zero)
		{
			Marshal.FreeHGlobal(_logFile);
			_logFile = nint.Zero;
		}

		if (_loggerName != nint.Zero)
		{
			Marshal.FreeHGlobal(_loggerName);
			_loggerName = nint.Zero;
		}

		_thread = null;
	}

	private static string CurrentUserPrefix()
	{
		using var identity = WindowsIdentity.GetCurrent();
		return $"{SessionNamePrefix}{identity.User?.Value}-";
	}

	private static TraceSessionOwner CurrentOwner()
	{
		using var process = Process.GetCurrentProcess();
		return TraceSessionOwner.Of(process);
	}

	private static void InitializeProperties(nint properties)
	{
		Clear(properties, PropertiesBufferSize);
		Marshal.WriteInt32(properties, WnodeBufferSizeOffset, PropertiesBufferSize);
		Marshal.WriteInt32(properties, WnodeClientContextOffset, (int)QueryPerformanceCounterClock);
		Marshal.WriteInt32(properties, WnodeFlagsOffset, (int)WnodeFlagTracedGuid);
		Marshal.WriteInt32(properties, BufferSizeOffset, (int)BufferSizeKilobytes);
		Marshal.WriteInt32(properties, LogFileModeOffset, (int)EventTraceRealTimeMode);
		Marshal.WriteInt32(properties, FlushTimerOffset, (int)FlushTimerSeconds);
		Marshal.WriteInt32(properties, LoggerNameOffsetOffset, PropertiesSize);
	}

	private static void Clear(nint buffer, int size)
	{
		for (var offset = 0; offset < size; offset += 8)
		{
			Marshal.WriteInt64(buffer, offset, 0);
		}
	}

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "StartTraceW")]
	private static extern int StartTrace(out ulong sessionHandle, string sessionName, nint properties);

	[DllImport("advapi32.dll", CharSet = CharSet.Unicode, EntryPoint = "ControlTraceW")]
	private static extern int ControlTrace(ulong sessionHandle, string? sessionName, nint properties, uint controlCode);

	[DllImport("advapi32.dll", EntryPoint = "QueryAllTracesW")]
	private static extern int QueryAllTraces([In] nint[] properties, uint propertiesCount, out uint sessionCount);

	[DllImport("advapi32.dll")]
	private static extern int EnableTraceEx2(
		ulong sessionHandle,
		in Guid providerId,
		uint controlCode,
		byte level,
		ulong matchAnyKeyword,
		ulong matchAllKeyword,
		uint timeout,
		nint enableParameters);

	[DllImport("advapi32.dll", EntryPoint = "OpenTraceW")]
	private static extern ulong OpenTrace(nint logFile);

	[DllImport("advapi32.dll")]
	private static extern int ProcessTrace(ulong[] handleArray, uint handleCount, nint startTime, nint endTime);

	[DllImport("advapi32.dll")]
	private static extern int CloseTrace(ulong traceHandle);
}
