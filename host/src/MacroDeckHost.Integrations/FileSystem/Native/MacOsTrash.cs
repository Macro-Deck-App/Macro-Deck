using System.Runtime.InteropServices;
using System.Runtime.Versioning;
using System.Text;

namespace MacroDeckHost.Integrations.FileSystem.Native;

[SupportedOSPlatform("macos")]
internal sealed class MacOsTrash : ITrash
{
	private const string LibObjC = "/usr/lib/libobjc.A.dylib";
	private const string Foundation = "/System/Library/Frameworks/Foundation.framework/Foundation";
	private const long NoSuchFileError = 4;
	private const long ReadNoPermissionError = 257;
	private const long WriteNoPermissionError = 513;

	private static readonly Lazy<bool> _foundationLoaded = new(() => NativeLibrary.TryLoad(Foundation, out _));

	public Task<TrashOutcome> MoveToTrashAsync(string path, CancellationToken cancellationToken)
	{
		return Task.Run(() => Move(path), cancellationToken);
	}

	private static TrashOutcome Move(string path)
	{
		if (!_foundationLoaded.Value)
		{
			return TrashOutcome.Unavailable;
		}

		var pool = objc_autoreleasePoolPush();
		try
		{
			var text = objc_msgSend_bytes(objc_getClass(Utf8("NSString")),
				sel_registerName(Utf8("stringWithUTF8String:")),
				Utf8(path));
			// A directory URL ends in a slash, and a trailing slash would make the move follow a link to its target.
			var url = objc_msgSend_url(objc_getClass(Utf8("NSURL")),
				sel_registerName(Utf8("fileURLWithPath:isDirectory:")),
				text,
				!PathIdentity.IsLink(path) && Directory.Exists(path));
			var manager = objc_msgSend(objc_getClass(Utf8("NSFileManager")), sel_registerName(Utf8("defaultManager")));
			var moved = objc_msgSend_trash(manager,
				sel_registerName(Utf8("trashItemAtURL:resultingItemURL:error:")),
				url,
				IntPtr.Zero,
				out var error);
			if (moved)
			{
				return TrashOutcome.Moved;
			}

			var code = error == IntPtr.Zero ? 0 : objc_msgSend_integer(error, sel_registerName(Utf8("code")));
			return code switch
			{
				NoSuchFileError => throw new FileNotFoundException(null, path),
				ReadNoPermissionError or WriteNoPermissionError => throw new UnauthorizedAccessException(),
				_ => TrashOutcome.Unavailable
			};
		}
		finally
		{
			objc_autoreleasePoolPop(pool);
		}
	}

	private static byte[] Utf8(string value)
	{
		var bytes = new byte[Encoding.UTF8.GetByteCount(value) + 1];
		Encoding.UTF8.GetBytes(value, bytes);
		return bytes;
	}

	[DllImport(LibObjC)]
	private static extern IntPtr objc_autoreleasePoolPush();

	[DllImport(LibObjC)]
	private static extern void objc_autoreleasePoolPop(IntPtr pool);

	[DllImport(LibObjC)]
	private static extern IntPtr objc_getClass(byte[] name);

	[DllImport(LibObjC)]
	private static extern IntPtr sel_registerName(byte[] name);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern IntPtr objc_msgSend(IntPtr receiver, IntPtr selector);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern IntPtr objc_msgSend_url(
		IntPtr receiver,
		IntPtr selector,
		IntPtr path,
		[MarshalAs(UnmanagedType.I1)] bool isDirectory);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern IntPtr objc_msgSend_bytes(IntPtr receiver, IntPtr selector, byte[] argument);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	private static extern long objc_msgSend_integer(IntPtr receiver, IntPtr selector);

	[DllImport(LibObjC, EntryPoint = "objc_msgSend")]
	[return: MarshalAs(UnmanagedType.I1)]
	private static extern bool objc_msgSend_trash(
		IntPtr receiver,
		IntPtr selector,
		IntPtr url,
		IntPtr resultingUrl,
		out IntPtr error);
}
