using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;

namespace MacroDeckHost.Integrations.FileSystem.Native;

internal readonly record struct FileIdentity(uint Volume, ulong Index);

internal static class WindowsFileIdentity
{
	private const uint FileShareAll = 0x1 | 0x2 | 0x4;
	private const uint OpenExisting = 3;
	private const uint FileFlagBackupSemantics = 0x02000000;

	public static bool TryGet(string path, out FileIdentity identity)
	{
		identity = default;
		if (!OperatingSystem.IsWindows())
		{
			return false;
		}

		using var handle = CreateFileW(path,
			0,
			FileShareAll,
			IntPtr.Zero,
			OpenExisting,
			FileFlagBackupSemantics,
			IntPtr.Zero);
		if (handle.IsInvalid || !GetFileInformationByHandle(handle, out var information))
		{
			return false;
		}

		identity = new FileIdentity(information.VolumeSerialNumber,
			(ulong)information.FileIndexHigh << 32 | information.FileIndexLow);
		return true;
	}

	[DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
	private static extern SafeFileHandle CreateFileW(
		string fileName,
		uint desiredAccess,
		uint shareMode,
		IntPtr securityAttributes,
		uint creationDisposition,
		uint flagsAndAttributes,
		IntPtr templateFile);

	[DllImport("kernel32.dll", SetLastError = true)]
	[return: MarshalAs(UnmanagedType.Bool)]
	private static extern bool GetFileInformationByHandle(SafeFileHandle file, out ByHandleFileInformation information);

	[StructLayout(LayoutKind.Sequential)]
	private struct ByHandleFileInformation
	{
		public uint FileAttributes;
		public uint CreationTimeLow;
		public uint CreationTimeHigh;
		public uint LastAccessTimeLow;
		public uint LastAccessTimeHigh;
		public uint LastWriteTimeLow;
		public uint LastWriteTimeHigh;
		public uint VolumeSerialNumber;
		public uint FileSizeHigh;
		public uint FileSizeLow;
		public uint NumberOfLinks;
		public uint FileIndexHigh;
		public uint FileIndexLow;
	}
}
