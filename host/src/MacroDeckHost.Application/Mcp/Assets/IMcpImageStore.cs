namespace MacroDeckHost.Application.Mcp.Assets;

public sealed record McpImage(string Id, Guid TokenId, string Extension, long Size, DateTime ExpiresAt)
{
	public string FileName => Id + Extension;
}

public enum McpImageRejection
{
	TooLarge,
	Unreadable,
	TooManyPixels,
	TooSlow,
	StoreFull,
	NotStored
}

public sealed record McpImageResult(McpImage? Image, McpImageRejection? Rejection);

public sealed class McpImageUpload
{
	internal McpImageUpload(string id, string imageId, Guid tokenId, string clientName, DateTime expiresAt)
	{
		Id = id;
		ImageId = imageId;
		TokenId = tokenId;
		ClientName = clientName;
		ExpiresAt = expiresAt;
	}

	public string Id { get; }

	public string ImageId { get; }

	public Guid TokenId { get; }

	public string ClientName { get; }

	public DateTime ExpiresAt { get; }

	internal string? FormNonce { get; set; }

	internal bool Claimed { get; set; }
}

public interface IMcpImageStore
{
	Task<McpImageResult> Add(Guid tokenId, ReadOnlyMemory<byte> content, CancellationToken cancellationToken);

	McpImage? Find(Guid tokenId, string? imageId);

	byte[]? Read(Guid tokenId, string? imageId);

	bool AwaitsUpload(Guid tokenId, string? imageId);

	McpImageUpload CreateUpload(Guid tokenId, string clientName);

	McpImageUpload? FindUpload(string uploadId);

	string? IssueFormNonce(string uploadId);

	McpImageUpload? Claim(string uploadId);

	bool HasFormNonce(McpImageUpload upload, string? formNonce);

	void Release(McpImageUpload upload);

	Task<McpImageResult> Upload(
		McpImageUpload upload,
		ReadOnlyMemory<byte> content,
		CancellationToken cancellationToken);

	void Remove(Guid tokenId, IEnumerable<string> imageIds);

	void ForgetToken(Guid tokenId);
}
