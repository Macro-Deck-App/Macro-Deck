import { ChangeDetectionStrategy, Component, computed, inject } from '@angular/core';
import { AppStrings, BackupTrigger } from '@macro-deck/runtime';
import { LocalizationService, TranslatePipe } from '@shared';
import { BackupService } from '../../../../services/backup.service';
import { formatBytes } from '../../../../util/format-bytes';

const KIND_LABEL_KEYS: [BackupTrigger, string][] = [
  ['Manual', AppStrings.Settings.Backups.TriggerManual],
  ['Scheduled', AppStrings.Settings.Backups.TriggerScheduled],
  ['BeforeHostUpdate', AppStrings.Settings.Backups.TriggerBeforeHostUpdate],
  ['BeforePluginUpdate', AppStrings.Settings.Backups.TriggerBeforePluginUpdate],
  ['BeforeRestore', AppStrings.Settings.Backups.TriggerBeforeRestore],
  ['Imported', AppStrings.Settings.Backups.TriggerImported],
];

@Component({
  selector: 'app-backup-statistics',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './backup-statistics.component.html',
  styleUrls: ['./backup-statistics.component.scss'],
})
export class BackupStatisticsComponent {
  private readonly backupService = inject(BackupService);
  private readonly localization = inject(LocalizationService);

  protected readonly count = computed(() => this.backupService.backups().length);

  protected readonly usedLabel = computed(() => formatBytes(this.backupService.storageBytes()));

  protected readonly kinds = computed(() => {
    const counts = new Map<BackupTrigger, number>();
    for (const backup of this.backupService.backups()) {
      const kind = backup.imported ? 'Imported' : backup.trigger;
      counts.set(kind, (counts.get(kind) ?? 0) + 1);
    }
    return KIND_LABEL_KEYS
      .filter(([kind]) => counts.has(kind))
      .map(([kind, key]) => ({ kind, label: this.localization.translateKey(key), count: counts.get(kind)! }));
  });
}
