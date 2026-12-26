namespace MacroDeckHost.Infrastructure.Reset;

public sealed class PendingResetDocument
{
	public const string FileName = "pending-reset.json";

	public Guid ResetId { get; set; }

	public string KeystoreService { get; set; } = string.Empty;

	public string KeystoreAccount { get; set; } = string.Empty;

	public List<Guid> McpTokenIds { get; set; } = [];
}
