import { AppStrings } from '@macro-deck/runtime';
import { LocalizationService, ToastService } from '@shared';
import { BackupVerifyOutcome } from '../../../../services/backup.service';

export function reportBackupVerifyOutcome(
  outcome: BackupVerifyOutcome,
  toastService: ToastService,
  localization: LocalizationService,
): void {
  const strings = AppStrings.Settings.Backups;
  if (outcome.status === 'healthy') {
    toastService.show(localization.translateKey(strings.VerifyHealthyToast), { variant: 'success' });
  } else if (outcome.status === 'damaged') {
    toastService.show(localization.translateKey(strings.VerifyDamagedToast), {
      detail: localization.translateKey(strings.VerifyDamagedDetail, { count: outcome.damagedFiles }),
      variant: 'error',
    });
  } else if (outcome.status === 'unreadable') {
    toastService.show(localization.translateKey(strings.VerifyDamagedToast), {
      detail: localization.translateKey(strings.UnreadableDetail),
      variant: 'error',
    });
  } else if (outcome.status === 'error') {
    toastService.show(outcome.message, { variant: 'error' });
  }
}
