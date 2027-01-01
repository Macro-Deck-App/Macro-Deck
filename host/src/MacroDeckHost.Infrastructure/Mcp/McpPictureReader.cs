using MacroDeckHost.Application.Mcp.Assets;
using MacroDeckHost.Infrastructure.Icons;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;

namespace MacroDeckHost.Infrastructure.Mcp;

public sealed class McpPictureReader : IMcpPictureReader, IDisposable
{
	private const long MaxFramePixels = 50_000_000;
	private const long MaxTotalPixels = 200_000_000;

	// The largest edge a theme or an icon is ever drawn at, so a drawing that passes here passes there too.
	private const int VectorEdge = 2048;

	private static readonly TimeSpan _defaultBudget = TimeSpan.FromSeconds(5);

	private static readonly DecoderOptions _firstFrame = new()
	{
		Configuration = ImageSharpDecoding.Configuration,
		MaxFrames = 1
	};

	private readonly SemaphoreSlim _gate = new(1, 1);
	private readonly TimeProvider _timeProvider;
	private readonly TimeSpan _budget;
	private readonly Func<byte[], McpPictureProblem?> _read;

	public McpPictureReader()
		: this(TimeProvider.System, _defaultBudget, Read)
	{
	}

	internal McpPictureReader(TimeProvider timeProvider, TimeSpan budget, Func<byte[], McpPictureProblem?> read)
	{
		_timeProvider = timeProvider;
		_budget = budget;
		_read = read;
	}

	// One picture at a time, and the gate opens only when a picture is really finished: one that overruns
	// its budget is refused, but no client can leave more than one running behind.
	public async Task<McpPictureProblem?> Check(ReadOnlyMemory<byte> content, CancellationToken cancellationToken)
	{
		var entered = await _gate.WaitAsync(_budget, cancellationToken);
		if (!entered)
		{
			return McpPictureProblem.TooSlow;
		}

		var bytes = content.ToArray();
		var work = Task.Factory.StartNew(() => _read(bytes),
			CancellationToken.None,
			TaskCreationOptions.LongRunning,
			TaskScheduler.Default);
		_ = work.ContinueWith(_ => _gate.Release(),
			CancellationToken.None,
			TaskContinuationOptions.ExecuteSynchronously,
			TaskScheduler.Default);
		try
		{
			return await work.WaitAsync(_budget, _timeProvider, cancellationToken);
		}
		catch (TimeoutException)
		{
			return McpPictureProblem.TooSlow;
		}
		catch (Exception exception) when (exception is not OperationCanceledException)
		{
			return McpPictureProblem.Unreadable;
		}
	}

	private static McpPictureProblem? Read(byte[] content)
	{
		if (McpPictureFormat.ExtensionOf(content) == McpPictureFormat.Svg)
		{
			return SvgRasterizer.CanRasterize(content, VectorEdge) ? null : McpPictureProblem.Unreadable;
		}

		var info = Image.Identify(ImageSharpDecoding.Options, content);
		var pixels = (long)info.Width * info.Height;
		if (pixels > MaxFramePixels || pixels * Math.Max(1, info.FrameMetadataCollection.Count) > MaxTotalPixels)
		{
			return McpPictureProblem.TooManyPixels;
		}

		using var image = Image.Load(_firstFrame, content);
		return null;
	}

	public void Dispose()
	{
		_gate.Dispose();
	}
}
