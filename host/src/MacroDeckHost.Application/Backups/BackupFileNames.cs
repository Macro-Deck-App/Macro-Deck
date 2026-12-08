namespace MacroDeckHost.Application.Backups;

public static class BackupFileNames
{
	public const string Extension = ".macroDeckBackup";

	public const string IncompleteExtension = ".macroDeckBackup.part";

	public const string SnapshotExtension = ".macroDeckSnapshot";

	public const string StorePrefix = "store/";

	public const string StoreDocumentName = "store.json";

	public const string StoreDocumentCopyName = "store.json.bak";

	public const string StoreObjectsFolder = "objects/";

	public const string StoreSnapshotsFolder = "snapshots/";

	public const string ManifestEntry = "manifest.json";

	public const string PayloadEntry = "payload.enc";

	public const string ContentIndexEntry = "content.json";

	public const string DatabaseEntry = "db/database.db";

	public const string FilesPrefix = "files/";
}
