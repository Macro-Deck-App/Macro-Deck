using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using MacroDeckHost.Platform.Native;

namespace MacroDeckHost.Platform.Keyboard;

[SupportedOSPlatform("linux")]
internal sealed class LinuxKeyboardLayoutWatcher : IKeyboardLayoutWatcher
{
	private const string LibX11 = "libX11.so.6";
	private const string LibC = "libc";
	private const uint XkbUseCoreKbd = 0x0100;
	private const int XkbNewKeyboardNotify = 0;
	private const int XkbMapNotify = 1;
	private const int XkbStateNotify = 2;
	private const uint XkbNewKeyboardNotifyMask = 1 << 0;
	private const uint XkbMapNotifyMask = 1 << 1;
	private const nuint XkbGroupStateMask = 1 << 4;
	private const int XkbGroupShift = 13;
	private const int EvdevToXkbOffset = 8;
	private const int PollTimeoutMilliseconds = 500;
	private const short PollIn = 0x001;
	private const short PollErr = 0x008;
	private const short PollHup = 0x010;
	private const short PollNval = 0x020;

	// An XEvent is a union padded to 24 longs.
	private static readonly int _eventSize = 24 * IntPtr.Size;
	private static readonly TimeSpan _joinTimeout = TimeSpan.FromSeconds(2);

	private readonly X11Connection _connection;
	private readonly ManualResetEventSlim _stop = new();
	private readonly global::System.Threading.Lock _gate = new();

	private Thread? _thread;
	private int _connectionFd = -1;
	private int _eventBase;

	public LinuxKeyboardLayoutWatcher(string? displayName = null)
	{
		_connection = new X11Connection(Attach,
			() => new InvalidOperationException("The X server is not available."),
			displayName);
	}

	public static bool IsAvailable => NativeLibrary.TryLoad(LibX11, out _);

	public bool IsSupported => true;

	public event Action? Changed;

	public void Start()
	{
		lock (_gate)
		{
			if (_stop.IsSet || _thread is not null)
			{
				return;
			}

			_thread = new Thread(Run) { IsBackground = true, Name = "Macro Deck X11 keyboard layout watch" };
			_thread.Start();
		}
	}

	public IReadOnlyDictionary<int, uint>? Read(IReadOnlyList<int> evdevCodes)
	{
		Dictionary<int, uint>? keysyms = null;
		var connected = _connection.TryRun(display => keysyms = ReadKeysyms(display, evdevCodes));
		return connected ? keysyms : null;
	}

	public void Dispose()
	{
		Thread? thread;
		lock (_gate)
		{
			if (_stop.IsSet)
			{
				return;
			}

			_stop.Set();
			thread = _thread;
		}

		if (thread is not null && thread != Thread.CurrentThread)
		{
			_ = thread.Join(_joinTimeout);
		}

		_connection.Dispose();
	}

	private static Dictionary<int, uint>? ReadKeysyms(IntPtr display, IReadOnlyList<int> evdevCodes)
	{
		X11Windows.ThrowIfLost(display);
		if (XkbGetState(display, XkbUseCoreKbd, out var state) != 0)
		{
			return null;
		}

		var modifiers = (uint)(state.Group & 3) << XkbGroupShift;
		var keysyms = new Dictionary<int, uint>(evdevCodes.Count);
		foreach (var evdevCode in evdevCodes)
		{
			var keycode = evdevCode + EvdevToXkbOffset;
			if (keycode is < 0 or > byte.MaxValue)
			{
				continue;
			}

			if (XkbLookupKeySym(display, (byte)keycode, modifiers, out _, out var keysym)
				&& keysym is > 0 and <= uint.MaxValue)
			{
				keysyms[evdevCode] = (uint)keysym;
			}
		}

		return keysyms;
	}

	private void Run()
	{
		var buffer = Marshal.AllocHGlobal(_eventSize);
		var wasConnected = false;
		try
		{
			while (!_stop.IsSet)
			{
				var connected = _connection.IsAvailable;
				if (connected != wasConnected)
				{
					wasConnected = connected;
					Changed?.Invoke();
				}

				if (!connected)
				{
					_ = _stop.Wait(PollTimeoutMilliseconds);
					continue;
				}

				var generation = _connection.Generation;
				var revents = Poll(Volatile.Read(ref _connectionFd), PollTimeoutMilliseconds);
				if (_stop.IsSet)
				{
					return;
				}

				var changes = 0;
				var alive = _connection.TryRun(display => changes = Drain(display, buffer), generation);
				if (changes > 0 && !_stop.IsSet)
				{
					Changed?.Invoke();
				}

				if (!alive || (revents & (PollErr | PollHup | PollNval)) != 0 && changes == 0)
				{
					_ = _stop.Wait(PollTimeoutMilliseconds);
				}
			}
		}
		finally
		{
			Marshal.FreeHGlobal(buffer);
		}
	}

	private bool Attach(IntPtr display)
	{
		var major = 1;
		var minor = 0;
		if (!XkbQueryExtension(display, out _, out var eventBase, out _, ref major, ref minor))
		{
			return false;
		}

		var mapMasks = XkbNewKeyboardNotifyMask | XkbMapNotifyMask;
		if (!XkbSelectEvents(display, XkbUseCoreKbd, mapMasks, mapMasks)
			|| !XkbSelectEventDetails(display, XkbUseCoreKbd, XkbStateNotify, XkbGroupStateMask, XkbGroupStateMask))
		{
			return false;
		}

		X11Windows.Flush(display);
		_eventBase = eventBase;
		Volatile.Write(ref _connectionFd, XConnectionNumber(display));
		return true;
	}

	private int Drain(IntPtr display, IntPtr buffer)
	{
		var changes = 0;
		while (XPending(display) > 0)
		{
			X11Windows.ThrowIfLost(display);
			_ = XNextEvent(display, buffer);
			var any = Marshal.PtrToStructure<XkbAnyEvent>(buffer);
			if (any.Type != _eventBase)
			{
				continue;
			}

			// Xlib answers lookups from its own copy of the keymap, which a map change leaves stale.
			if (any.XkbType is XkbNewKeyboardNotify or XkbMapNotify)
			{
				_ = XkbRefreshKeyboardMapping(buffer);
			}

			if (any.XkbType is XkbNewKeyboardNotify or XkbMapNotify or XkbStateNotify)
			{
				changes++;
			}
		}

		return changes;
	}

	private static short Poll(int fd, int timeoutMilliseconds)
	{
		if (fd < 0)
		{
			Thread.Sleep(timeoutMilliseconds);
			return 0;
		}

		var descriptor = new PollFd { Fd = fd, Events = PollIn };
		return poll(ref descriptor, 1, timeoutMilliseconds) > 0 ? descriptor.Revents : (short)0;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct XkbAnyEvent
	{
		public int Type;
		public nuint Serial;
		public int SendEvent;
		public IntPtr Display;
		public nuint Time;
		public int XkbType;
		public uint Device;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct XkbState
	{
		public byte Group;
		public byte LockedGroup;
		public ushort BaseGroup;
		public ushort LatchedGroup;
		public byte Mods;
		public byte BaseMods;
		public byte LatchedMods;
		public byte LockedMods;
		public byte CompatState;
		public byte GrabMods;
		public byte CompatGrabMods;
		public byte LookupMods;
		public byte CompatLookupMods;
		public ushort PtrButtons;
	}

	[StructLayout(LayoutKind.Sequential)]
	private struct PollFd
	{
		public int Fd;
		public short Events;
		public short Revents;
	}

	[DllImport(LibX11)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool XkbQueryExtension(
		IntPtr display,
		out int opcode,
		out int eventBase,
		out int errorBase,
		ref int major,
		ref int minor);

	[DllImport(LibX11)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool XkbSelectEvents(IntPtr display, uint deviceSpec, uint affect, uint values);

	[DllImport(LibX11)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool XkbSelectEventDetails(
		IntPtr display,
		uint deviceSpec,
		uint eventType,
		nuint affect,
		nuint details);

	[DllImport(LibX11)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool XkbRefreshKeyboardMapping(IntPtr mapNotifyEvent);

	[DllImport(LibX11)]
	private static extern int XkbGetState(IntPtr display, uint deviceSpec, out XkbState state);

	[DllImport(LibX11)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool XkbLookupKeySym(
		IntPtr display,
		byte keycode,
		uint modifiers,
		out uint modifiersReturn,
		out nuint keysymReturn);

	[DllImport(LibX11)]
	private static extern int XConnectionNumber(IntPtr display);

	[DllImport(LibX11)]
	private static extern int XPending(IntPtr display);

	[DllImport(LibX11)]
	private static extern int XNextEvent(IntPtr display, IntPtr eventReturn);

	[DllImport(LibC, SetLastError = true)]
	private static extern int poll(ref PollFd descriptors, nuint count, int timeout);
}
