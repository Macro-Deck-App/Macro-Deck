namespace MacroDeckHost.Application.Mcp.Assets;

public interface IMcpAssetChanges
{
	bool Covers(string entity);

	Task Validate(string op, McpChange change, McpValidationContext context);

	Task<McpAssetOutcome> Apply(McpAssetBatch batch, int index, McpChange change);

	Task<McpProblem?> Settle(McpAssetBatch batch);

	Task<string?> Fingerprint(McpJournalItem item);

	Task<McpRestoreResult> Restore(McpJournalItem item);
}

public sealed record McpAssetOutcome(IReadOnlyList<McpJournalItem> Items, string? CreatedId, McpProblem? Problem)
{
	public static McpAssetOutcome Failed(int index, string code, string message, string path = "")
	{
		return new McpAssetOutcome([], null, new McpProblem(index, path, code, message));
	}
}

public sealed class McpAssetBatch
{
	public McpAssetBatch(Guid tokenId)
	{
		TokenId = tokenId;
	}

	public Guid TokenId { get; }

	public Dictionary<Guid, int> UnsettledIcons { get; } = [];

	public TimeSpan SettledFor { get; set; }

	public List<McpReusedIcon> Reused { get; } = [];

	public HashSet<string> UsedImages { get; } = new(StringComparer.Ordinal);
}
