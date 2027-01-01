using System.Security.Cryptography;
using System.Text;
using MacroDeckHost.Application.Paths;
using Serilog;

namespace MacroDeckHost.Application.Mcp.Assets;

public sealed class McpImageStore : IMcpImageStore
{
	public const int MaxImageBytes = 64 * 1024 * 1024;
	public const int MaxImagesPerToken = 100;
	public const long MaxBytesPerToken = 256L * 1024 * 1024;
	public const int MaxPendingUploadsPerToken = 20;

	public static readonly TimeSpan ImageLifetime = TimeSpan.FromHours(1);
	public static readonly TimeSpan UploadLifetime = TimeSpan.FromMinutes(10);

	private readonly Dictionary<string, McpImage> _images = new(StringComparer.Ordinal);
	private readonly Dictionary<string, McpImageUpload> _uploads = new(StringComparer.Ordinal);
	private readonly Lock _gate = new();
	private readonly string _directory;
	private readonly IMcpPictureReader _pictures;
	private readonly TimeProvider _timeProvider;
	private readonly ILogger _logger;

	public McpImageStore(
		IMacroDeckPaths paths,
		IMcpPictureReader pictures,
		TimeProvider timeProvider,
		ILogger logger)
	{
		_directory = Path.Combine(McpDataDirectory.Of(paths), "images");
		_pictures = pictures;
		_timeProvider = timeProvider;
		_logger = logger.ForContext<McpImageStore>();
		DeleteLeftovers();
	}

	public Task<McpImageResult> Add(
		Guid tokenId,
		ReadOnlyMemory<byte> content,
		CancellationToken cancellationToken)
	{
		return Store(tokenId, NewId(), content, null, cancellationToken);
	}

	public McpImage? Find(Guid tokenId, string? imageId)
	{
		lock (_gate)
		{
			return imageId is not null
				&& _images.TryGetValue(imageId, out var image)
				&& image.TokenId == tokenId
				&& image.ExpiresAt > Now()
					? image
					: null;
		}
	}

	public byte[]? Read(Guid tokenId, string? imageId)
	{
		if (Find(tokenId, imageId) is not { } image)
		{
			return null;
		}

		try
		{
			return File.ReadAllBytes(PathOf(image));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "A picture sent by an AI client cannot be read");
			return null;
		}
	}

	public bool AwaitsUpload(Guid tokenId, string? imageId)
	{
		lock (_gate)
		{
			return imageId is not null
				&& _uploads.Values.Any(upload => upload.ImageId == imageId
					&& upload.TokenId == tokenId
					&& upload.ExpiresAt > Now());
		}
	}

	public McpImageUpload CreateUpload(Guid tokenId, string clientName)
	{
		lock (_gate)
		{
			Prune();
			foreach (var stale in _uploads.Values.Where(upload => upload.TokenId == tokenId && !upload.Claimed)
				.OrderBy(upload => upload.ExpiresAt)
				.SkipLast(MaxPendingUploadsPerToken - 1)
				.ToList())
			{
				_uploads.Remove(stale.Id);
			}

			var created = new McpImageUpload(NewId(), NewId(), tokenId, clientName, Now() + UploadLifetime);
			_uploads[created.Id] = created;
			return created;
		}
	}

	public McpImageUpload? FindUpload(string uploadId)
	{
		lock (_gate)
		{
			return Available(uploadId);
		}
	}

	public string? IssueFormNonce(string uploadId)
	{
		lock (_gate)
		{
			if (Available(uploadId) is not { } upload)
			{
				return null;
			}

			upload.FormNonce = NewId();
			return upload.FormNonce;
		}
	}

	public McpImageUpload? Claim(string uploadId)
	{
		lock (_gate)
		{
			if (Available(uploadId) is not { } upload)
			{
				return null;
			}

			upload.Claimed = true;
			return upload;
		}
	}

	public bool HasFormNonce(McpImageUpload upload, string? formNonce)
	{
		lock (_gate)
		{
			return upload.FormNonce is { } expected
				&& formNonce is not null
				&& CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(expected),
					Encoding.UTF8.GetBytes(formNonce));
		}
	}

	public void Release(McpImageUpload upload)
	{
		lock (_gate)
		{
			upload.Claimed = false;
		}
	}

	public Task<McpImageResult> Upload(
		McpImageUpload upload,
		ReadOnlyMemory<byte> content,
		CancellationToken cancellationToken)
	{
		return Store(upload.TokenId, upload.ImageId, content, upload, cancellationToken);
	}

	public void Remove(Guid tokenId, IEnumerable<string> imageIds)
	{
		lock (_gate)
		{
			foreach (var id in imageIds)
			{
				if (_images.TryGetValue(id, out var image) && image.TokenId == tokenId)
				{
					Drop(image);
				}
			}
		}
	}

	public void ForgetToken(Guid tokenId)
	{
		lock (_gate)
		{
			foreach (var upload in _uploads.Values.Where(upload => upload.TokenId == tokenId).ToList())
			{
				_uploads.Remove(upload.Id);
			}

			foreach (var image in _images.Values.Where(image => image.TokenId == tokenId).ToList())
			{
				Drop(image);
			}
		}
	}

	private async Task<McpImageResult> Store(
		Guid tokenId,
		string imageId,
		ReadOnlyMemory<byte> content,
		McpImageUpload? upload,
		CancellationToken cancellationToken)
	{
		if (content.Length > MaxImageBytes)
		{
			return Rejected(McpImageRejection.TooLarge);
		}

		if (McpPictureFormat.ExtensionOf(content.Span) is not { } extension)
		{
			return Rejected(McpImageRejection.Unreadable);
		}

		if (await _pictures.Check(content, cancellationToken) is { } problem)
		{
			return Rejected(Describe(problem));
		}

		lock (_gate)
		{
			Prune();
			// The token may have been revoked while the picture was read.
			if (upload is not null && !_uploads.ContainsKey(upload.Id))
			{
				return Rejected(McpImageRejection.NotStored);
			}

			var held = _images.Values.Where(image => image.TokenId == tokenId).ToList();
			if (held.Count >= MaxImagesPerToken || held.Sum(image => image.Size) + content.Length > MaxBytesPerToken)
			{
				return Rejected(McpImageRejection.StoreFull);
			}

			var stored = new McpImage(imageId, tokenId, extension, content.Length, Now() + ImageLifetime);
			try
			{
				Directory.CreateDirectory(_directory);
				File.WriteAllBytes(PathOf(stored), content.Span);
			}
			catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
			{
				_logger.Warning(exception, "A picture sent by an AI client could not be stored");
				return Rejected(McpImageRejection.NotStored);
			}

			_images[stored.Id] = stored;
			if (upload is not null)
			{
				_uploads.Remove(upload.Id);
			}

			return new McpImageResult(stored, null);
		}
	}

	private static McpImageRejection Describe(McpPictureProblem problem)
	{
		return problem switch
		{
			McpPictureProblem.TooManyPixels => McpImageRejection.TooManyPixels,
			McpPictureProblem.TooSlow => McpImageRejection.TooSlow,
			_ => McpImageRejection.Unreadable
		};
	}

	private static McpImageResult Rejected(McpImageRejection rejection)
	{
		return new McpImageResult(null, rejection);
	}

	private McpImageUpload? Available(string uploadId)
	{
		return _uploads.TryGetValue(uploadId, out var upload) && !upload.Claimed && upload.ExpiresAt > Now()
			? upload
			: null;
	}

	private void Prune()
	{
		var now = Now();
		foreach (var upload in _uploads.Values.Where(upload => upload.ExpiresAt <= now && !upload.Claimed).ToList())
		{
			_uploads.Remove(upload.Id);
		}

		foreach (var image in _images.Values.Where(image => image.ExpiresAt <= now).ToList())
		{
			Drop(image);
		}
	}

	private void Drop(McpImage image)
	{
		_images.Remove(image.Id);
		try
		{
			File.Delete(PathOf(image));
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "A picture sent by an AI client could not be deleted");
		}
	}

	private void DeleteLeftovers()
	{
		try
		{
			if (Directory.Exists(_directory))
			{
				Directory.Delete(_directory, true);
			}
		}
		catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
		{
			_logger.Warning(exception, "Pictures left over from the last run could not be deleted");
		}
	}

	private string PathOf(McpImage image)
	{
		return Path.Combine(_directory, image.Id);
	}

	private DateTime Now()
	{
		return _timeProvider.GetUtcNow().UtcDateTime;
	}

	private static string NewId()
	{
		return Convert.ToHexStringLower(RandomNumberGenerator.GetBytes(16));
	}
}
