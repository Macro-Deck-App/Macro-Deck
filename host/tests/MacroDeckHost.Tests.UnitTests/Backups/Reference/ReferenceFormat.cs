namespace MacroDeckHost.Tests.UnitTests.Backups.Reference;

internal static class ReferenceFormat
{
	public const string StoreDocumentName = "store.json";

	public const string StoreDocumentCopyName = "store.json.bak";

	public const string ManifestEntry = "manifest.json";

	public const string PayloadEntry = "payload.enc";

	public const string ContentIndexEntry = "content.json";

	public const string FilesPrefix = "files/";

	public const int MaxOuterEntries = 8;

	public const int MaxManifestBytes = 256 * 1024;

	public const long MaxPayloadBytes = 32L << 30;
}
