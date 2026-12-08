namespace MacroDeckHost.Application.Ui.Transport.Messages.Backups;

public sealed class CreateBackupRequest
{
	public string? Note { get; set; }

	public bool Protected { get; set; }
}

public sealed class CreateBackupResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }

	public BackupSummary? Backup { get; set; }
}

public sealed class DeleteBackupRequest
{
	public Guid BackupId { get; set; }
}

public sealed class DeleteBackupResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }
}

public sealed class CancelBackupOperationRequest
{
	public Guid OperationId { get; set; }
}

public sealed class CancelBackupOperationResponse
{
	public bool Success { get; set; }
}

public sealed class ExportBackupRequest
{
	public string? RecoveryKey { get; set; }
}

public sealed class ExportBackupResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }

	public bool RecoveryKeyRequired { get; set; }
}

public sealed class DiscardBackupExportResponse
{
	public bool Success { get; set; }
}

public sealed class OpenBackupsFolderResponse
{
	public bool Success { get; set; }
}

public sealed class VerifyBackupRequest
{
	public string? RecoveryKey { get; set; }
}

public sealed class VerifyBackupResponse
{
	public bool Success { get; set; }

	public TransportError? Error { get; set; }

	public bool Healthy { get; set; }

	public int DamagedFiles { get; set; }

	public bool Unreadable { get; set; }
}
