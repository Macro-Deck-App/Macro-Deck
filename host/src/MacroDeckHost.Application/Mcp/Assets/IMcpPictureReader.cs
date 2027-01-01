namespace MacroDeckHost.Application.Mcp.Assets;

public interface IMcpPictureReader
{
	Task<McpPictureProblem?> Check(ReadOnlyMemory<byte> content, CancellationToken cancellationToken);
}

public enum McpPictureProblem
{
	Unreadable,
	TooManyPixels,
	TooSlow
}
