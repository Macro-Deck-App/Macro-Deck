using MacroDeck.Localization;
using MacroDeckHost.Application.Backups;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Application.Notifications;

public sealed class RecoveryKeyChangeNotifier : IRecoveryKeyChangeNotifier
{
	public const string DedupeKey = "backup.recoveryKeyChanged";

	private readonly IBackupRecoveryKeyService _recoveryKeys;
	private readonly IUserNotificationStore _notifications;
	private readonly IAppPreferenceService _preferences;
	private readonly ILocalizationResolver _localization;

	public RecoveryKeyChangeNotifier(
		IBackupRecoveryKeyService recoveryKeys,
		IUserNotificationStore notifications,
		IAppPreferenceService preferences,
		ILocalizationResolver localization)
	{
		_recoveryKeys = recoveryKeys;
		_notifications = notifications;
		_preferences = preferences;
		_localization = localization;
	}

	public async Task NotifyIfChanged(CancellationToken cancellationToken = default)
	{
		if (!(await _recoveryKeys.GetState(cancellationToken)).ChangedByRestore)
		{
			return;
		}

		var culture = (await _preferences.GetLocalization()).Culture;
		_notifications.Raise(new UserNotificationDraft
		{
			Severity = UserNotificationSeverity.Warning,
			Kind = UserNotificationKind.Security,
			Title = _localization.Resolve(AppStrings.Notifications.Backup.RecoveryKeyChanged(), culture),
			Message = _localization.Resolve(AppStrings.Notifications.Backup.RecoveryKeyChangedMessage(), culture),
			DedupeKey = DedupeKey
		});
	}
}
