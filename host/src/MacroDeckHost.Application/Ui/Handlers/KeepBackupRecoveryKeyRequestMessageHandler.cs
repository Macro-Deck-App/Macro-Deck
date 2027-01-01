using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Notifications;
using MacroDeckHost.Application.Ui.Transport;
using MacroDeckHost.Application.Ui.Transport.Messages.Backups;

namespace MacroDeckHost.Application.Ui.Handlers;

public sealed class KeepBackupRecoveryKeyRequestMessageHandler
	: IUiTransportMessageHandler<KeepBackupRecoveryKeyRequest, BackupRecoveryKeyResponse>
{
	private readonly IBackupRecoveryKeyService _recoveryKeyService;
	private readonly IUserNotificationStore _notifications;

	public KeepBackupRecoveryKeyRequestMessageHandler(
		IBackupRecoveryKeyService recoveryKeyService,
		IUserNotificationStore notifications)
	{
		_recoveryKeyService = recoveryKeyService;
		_notifications = notifications;
	}

	public async ValueTask<BackupRecoveryKeyResponse> Handle(
		KeepBackupRecoveryKeyRequest request,
		CancellationToken cancellationToken)
	{
		var result = await _recoveryKeyService.Keep(cancellationToken);
		if (!result.Success)
		{
			return BackupDtoMapper.ToRecoveryKeyFailure(result.Error!.Value, result.ErrorMessage);
		}

		_notifications.DismissByKey(RecoveryKeyChangeNotifier.DedupeKey);

		var state = await _recoveryKeyService.GetState(cancellationToken);
		return BackupDtoMapper.ToRecoveryKeyResponse(state, null);
	}
}
