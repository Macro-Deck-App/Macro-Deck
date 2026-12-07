using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MacroDeckHost.Platform.Lock;

[SupportedOSPlatform("windows")]
public sealed class WindowsLockStateReader : ILockStateReader
{
	private const uint DesktopSwitchDesktop = 0x0100;
	private const int WtsCurrentSession = -1;
	private const int WtsSessionInfoEx = 25;
	private const int WtsSessionStateLock = 0;
	private const int WtsSessionStateUnlock = 1;

	private readonly Func<bool?> _sessionLocked;
	private readonly Func<bool> _inputDesktopUnavailable;

	public WindowsLockStateReader()
		: this(ReadSessionLocked, ReadInputDesktopUnavailable)
	{
	}

	internal WindowsLockStateReader(Func<bool?> sessionLocked, Func<bool> inputDesktopUnavailable)
	{
		_sessionLocked = sessionLocked;
		_inputDesktopUnavailable = inputDesktopUnavailable;
	}

	public bool IsSupported => OperatingSystem.IsWindows();

	public string? UnsupportedReason => null;

	public bool? IsLocked()
	{
		try
		{
			// The session flag covers the lock screen shown before the sign-in prompt. The secure desktop
			// check also reads a UAC prompt as locked: deliberate, it only ever blocks more, never less.
			return _sessionLocked() == true || _inputDesktopUnavailable();
		}
		catch
		{
			return null;
		}
	}

	internal static bool? ReadSessionLocked()
	{
		if (!WTSQuerySessionInformationW(IntPtr.Zero,
			WtsCurrentSession,
			WtsSessionInfoEx,
			out var buffer,
			out var bytes))
		{
			return null;
		}

		try
		{
			if (bytes < Marshal.SizeOf<WtsInfoEx>())
			{
				return null;
			}

			var info = Marshal.PtrToStructure<WtsInfoEx>(buffer);
			if (info.Level != 1)
			{
				return null;
			}

			return info.SessionFlags switch
			{
				WtsSessionStateLock => true,
				WtsSessionStateUnlock => false,
				_ => null
			};
		}
		finally
		{
			WTSFreeMemory(buffer);
		}
	}

	internal static bool ReadInputDesktopUnavailable()
	{
		var desktop = OpenInputDesktop(0, false, DesktopSwitchDesktop);
		if (desktop == IntPtr.Zero)
		{
			return true;
		}

		CloseDesktop(desktop);
		return false;
	}

	// WTSINFOEXW: the level 1 data is a union aligned to 8 bytes, so it starts at offset 8, not 4.
	// SessionFlags follows SessionId and SessionState there. The same offsets hold on x86 and ARM64.
	[StructLayout(LayoutKind.Explicit)]
	private struct WtsInfoEx
	{
		[FieldOffset(0)]
		public int Level;

		[FieldOffset(16)]
		public int SessionFlags;
	}

	[DllImport("user32.dll", SetLastError = true)]
	private static extern IntPtr OpenInputDesktop(
		uint flags,
		[MarshalAs(UnmanagedType.Bool)] bool inherit,
		uint desiredAccess);

	[DllImport("user32.dll")]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool CloseDesktop(IntPtr handle);

	[DllImport("wtsapi32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool WTSQuerySessionInformationW(
		IntPtr server,
		int sessionId,
		int infoClass,
		out IntPtr buffer,
		out int bytesReturned);

	[DllImport("wtsapi32.dll")]
	private static extern void WTSFreeMemory(IntPtr memory);
}
