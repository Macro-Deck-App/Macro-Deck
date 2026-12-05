using System.Runtime.InteropServices;
using System.Runtime.Versioning;

namespace MacroDeckHost.Integrations.FileSystem.Native;

[SupportedOSPlatform("windows")]
internal sealed class WindowsTrash : ITrash
{
	private const uint FofSilent = 0x0004;
	private const uint FofNoConfirmation = 0x0010;
	private const uint FofAllowUndo = 0x0040;
	private const uint FofNoErrorUi = 0x0400;
	private const uint FofxRecycleOnDelete = 0x00080000;

	private static readonly Guid _fileOperationClassId = new("3AD05575-8857-4850-9277-11B85BDB8E09");
	private static readonly Guid _shellItemId = new("43826D1E-E718-42EE-BC55-A1E261C37BFE");

	public Task<TrashOutcome> MoveToTrashAsync(string path, CancellationToken cancellationToken)
	{
		var completion = new TaskCompletionSource<TrashOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
		var thread = new Thread(() =>
		{
			try
			{
				completion.SetResult(Move(path));
			}
			catch (Exception exception)
			{
				completion.SetException(exception);
			}
		})
		{
			IsBackground = true,
			Name = "File System trash"
		};

		// IFileOperation is an apartment-threaded shell object; the thread pool is MTA.
		thread.SetApartmentState(ApartmentState.STA);
		thread.Start();
		return completion.Task.WaitAsync(cancellationToken);
	}

	private static TrashOutcome Move(string path)
	{
		var type = Type.GetTypeFromCLSID(_fileOperationClassId, true)!;
		var operation = (IFileOperation)Activator.CreateInstance(type)!;
		try
		{
			var itemId = _shellItemId;
			Marshal.ThrowExceptionForHR(SHCreateItemFromParsingName(path, IntPtr.Zero, ref itemId, out var item));
			var sink = new RecycleOnlySink();
			Marshal.ThrowExceptionForHR(operation.SetOperationFlags(FofSilent
				| FofNoConfirmation
				| FofAllowUndo
				| FofNoErrorUi
				| FofxRecycleOnDelete));
			Marshal.ThrowExceptionForHR(operation.DeleteItem(item, sink));
			var result = operation.PerformOperations();
			if (sink.RecycleRefused)
			{
				return TrashOutcome.Unavailable;
			}

			Marshal.ThrowExceptionForHR(result);
			Marshal.ThrowExceptionForHR(operation.GetAnyOperationsAborted(out var aborted));
			return aborted || File.Exists(path) || Directory.Exists(path)
				? TrashOutcome.Unavailable
				: TrashOutcome.Moved;
		}
		finally
		{
			Marshal.ReleaseComObject(operation);
		}
	}

	[DllImport("shell32.dll", CharSet = CharSet.Unicode)]
	private static extern int SHCreateItemFromParsingName(
		string path,
		IntPtr bindContext,
		ref Guid riid,
		out IShellItem item);

	[ComImport]
	[Guid("43826D1E-E718-42EE-BC55-A1E261C37BFE")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IShellItem
	{
	}

	[ComImport]
	[Guid("947AAB5F-0A5C-4C13-B4D6-4BF7836FC9F8")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IFileOperation
	{
		[PreserveSig]
		int Advise(IFileOperationProgressSink sink, out uint cookie);

		[PreserveSig]
		int Unadvise(uint cookie);

		[PreserveSig]
		int SetOperationFlags(uint flags);

		[PreserveSig]
		int SetProgressMessage([MarshalAs(UnmanagedType.LPWStr)] string message);

		[PreserveSig]
		int SetProgressDialog(IntPtr dialog);

		[PreserveSig]
		int SetProperties(IntPtr properties);

		[PreserveSig]
		int SetOwnerWindow(IntPtr owner);

		[PreserveSig]
		int ApplyPropertiesToItem(IShellItem item);

		[PreserveSig]
		int ApplyPropertiesToItems(IntPtr items);

		[PreserveSig]
		int RenameItem(IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string newName, IntPtr sink);

		[PreserveSig]
		int RenameItems(IntPtr items, [MarshalAs(UnmanagedType.LPWStr)] string newName);

		[PreserveSig]
		int MoveItem(
			IShellItem item,
			IShellItem destination,
			[MarshalAs(UnmanagedType.LPWStr)] string newName,
			IntPtr sink);

		[PreserveSig]
		int MoveItems(IntPtr items, IShellItem destination);

		[PreserveSig]
		int CopyItem(
			IShellItem item,
			IShellItem destination,
			[MarshalAs(UnmanagedType.LPWStr)] string newName,
			IntPtr sink);

		[PreserveSig]
		int CopyItems(IntPtr items, IShellItem destination);

		[PreserveSig]
		int DeleteItem(IShellItem item, IFileOperationProgressSink sink);

		[PreserveSig]
		int DeleteItems(IntPtr items);

		[PreserveSig]
		int NewItem(
			IShellItem folder,
			uint attributes,
			[MarshalAs(UnmanagedType.LPWStr)] string name,
			[MarshalAs(UnmanagedType.LPWStr)] string template,
			IntPtr sink);

		[PreserveSig]
		int PerformOperations();

		[PreserveSig]
		int GetAnyOperationsAborted([MarshalAs(UnmanagedType.Bool)] out bool aborted);
	}

	[ComImport]
	[Guid("04B0F1A7-9490-44BC-96E1-4296A31252E2")]
	[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
	private interface IFileOperationProgressSink
	{
		[PreserveSig]
		int StartOperations();

		[PreserveSig]
		int FinishOperations(int result);

		[PreserveSig]
		int PreRenameItem(uint flags, IShellItem item, [MarshalAs(UnmanagedType.LPWStr)] string newName);

		[PreserveSig]
		int PostRenameItem(
			uint flags,
			IShellItem item,
			[MarshalAs(UnmanagedType.LPWStr)] string newName,
			int result,
			IShellItem created);

		[PreserveSig]
		int PreMoveItem(
			uint flags,
			IShellItem item,
			IShellItem destination,
			[MarshalAs(UnmanagedType.LPWStr)] string newName);

		[PreserveSig]
		int PostMoveItem(
			uint flags,
			IShellItem item,
			IShellItem destination,
			[MarshalAs(UnmanagedType.LPWStr)] string newName,
			int result,
			IShellItem created);

		[PreserveSig]
		int PreCopyItem(
			uint flags,
			IShellItem item,
			IShellItem destination,
			[MarshalAs(UnmanagedType.LPWStr)] string newName);

		[PreserveSig]
		int PostCopyItem(
			uint flags,
			IShellItem item,
			IShellItem destination,
			[MarshalAs(UnmanagedType.LPWStr)] string newName,
			int result,
			IShellItem created);

		[PreserveSig]
		int PreDeleteItem(uint flags, IShellItem item);

		[PreserveSig]
		int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem created);

		[PreserveSig]
		int PreNewItem(uint flags, IShellItem folder, [MarshalAs(UnmanagedType.LPWStr)] string name);

		[PreserveSig]
		int PostNewItem(
			uint flags,
			IShellItem folder,
			[MarshalAs(UnmanagedType.LPWStr)] string name,
			[MarshalAs(UnmanagedType.LPWStr)] string template,
			uint attributes,
			int result,
			IShellItem created);

		[PreserveSig]
		int UpdateProgress(uint total, uint sofar);

		[PreserveSig]
		int ResetTimer();

		[PreserveSig]
		int PauseTimer();

		[PreserveSig]
		int ResumeTimer();
	}

	// The shell deletes permanently when an item cannot be recycled (no bin, too large, or the drive
	// is set to delete immediately); aborting here is the only way to refuse that silently.
	[ComVisible(true)]
	private sealed class RecycleOnlySink : IFileOperationProgressSink
	{
		private const int Ok = 0;
		private const int Abort = unchecked((int)0x80004004);
		private const uint RecycleIfPossible = 0x0080;

		public bool RecycleRefused { get; private set; }

		public int PreDeleteItem(uint flags, IShellItem item)
		{
			if ((flags & RecycleIfPossible) != 0)
			{
				return Ok;
			}

			RecycleRefused = true;
			return Abort;
		}

		public int StartOperations()
		{
			return Ok;
		}

		public int FinishOperations(int result)
		{
			return Ok;
		}

		public int PreRenameItem(uint flags, IShellItem item, string newName)
		{
			return Ok;
		}

		public int PostRenameItem(uint flags, IShellItem item, string newName, int result, IShellItem created)
		{
			return Ok;
		}

		public int PreMoveItem(uint flags, IShellItem item, IShellItem destination, string newName)
		{
			return Ok;
		}

		public int PostMoveItem(
			uint flags,
			IShellItem item,
			IShellItem destination,
			string newName,
			int result,
			IShellItem created)
		{
			return Ok;
		}

		public int PreCopyItem(uint flags, IShellItem item, IShellItem destination, string newName)
		{
			return Ok;
		}

		public int PostCopyItem(
			uint flags,
			IShellItem item,
			IShellItem destination,
			string newName,
			int result,
			IShellItem created)
		{
			return Ok;
		}

		public int PostDeleteItem(uint flags, IShellItem item, int result, IShellItem created)
		{
			return Ok;
		}

		public int PreNewItem(uint flags, IShellItem folder, string name)
		{
			return Ok;
		}

		public int PostNewItem(
			uint flags,
			IShellItem folder,
			string name,
			string template,
			uint attributes,
			int result,
			IShellItem created)
		{
			return Ok;
		}

		public int UpdateProgress(uint total, uint sofar)
		{
			return Ok;
		}

		public int ResetTimer()
		{
			return Ok;
		}

		public int PauseTimer()
		{
			return Ok;
		}

		public int ResumeTimer()
		{
			return Ok;
		}
	}
}
