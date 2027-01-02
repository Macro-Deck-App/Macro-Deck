using MacroDeck.Localization;
using MacroDeckHost.Application.Security.KeyRing;
using MacroDeckHost.Application.Services;
using MacroDeckHost.Localization;

namespace MacroDeckHost.Application.Notifications;

public sealed class KeyRingReminderNotifier : IKeyRingReminderNotifier
{
	public const string DedupeKey = "backup.recoveryKeyNotSaved";

	private readonly IKeyRingProtectionService _keyRing;
	private readonly IUserNotificationStore _notifications;
	private readonly IAppPreferenceService _preferences;
	private readonly ILocalizationResolver _localization;

	public KeyRingReminderNotifier(
		IKeyRingProtectionService keyRing,
		IUserNotificationStore notifications,
		IAppPreferenceService preferences,
		ILocalizationResolver localization)
	{
		_keyRing = keyRing;
		_notifications = notifications;
		_preferences = preferences;
		_localization = localization;
	}

	public async Task RemindIfUnprotected(CancellationToken cancellationToken = default)
	{
		var culture = (await _preferences.GetLocalization()).Culture;

		if (_keyRing.Status is not
			{
				State: KeyRingProtectionState.Unprotected,
				UnprotectedReason: KeyRingUnprotectedReason.RecoveryKeyNotExported,
				RecoveryKeyExported: false
			})
		{
			return;
		}

		_notifications.Raise(new UserNotificationDraft
		{
			Severity = UserNotificationSeverity.Warning,
			Kind = UserNotificationKind.Security,
			Title = _localization.Resolve(AppStrings.Notifications.Backup.RecoveryKeyNotSaved(), culture),
			Message = _localization.Resolve(AppStrings.Notifications.Backup.RecoveryKeyNotSavedMessage(), culture),
			Action = new UserNotificationAction(UserNotificationActionKind.OpenBackupSettings, null),
			DedupeKey = DedupeKey
		});
	}
}
