import { untracked, effect, computed, ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import { AppStrings, BackupComponentCatalogEntry, BackupComponentGroup, BackupComponentGroupInfo, BackupSummary, GetBackupStatusResponse } from '@macro-deck/runtime';
import { ButtonComponent, LocalizationService, ModalComponent, SettingsSectionComponent, ToastService, TranslatePipe } from '@shared';
import { BackupPreviewModalComponent } from '../../../backup/backup-preview-modal/backup-preview-modal.component';
import { BackupProgressCardComponent } from '../../../backup/backup-progress-card/backup-progress-card.component';
import { BackupRestoreModalComponent } from '../../../backup/backup-restore-modal/backup-restore-modal.component';
import { RecoveryKeyPromptModalComponent } from '../../../backup/recovery-key-prompt-modal/recovery-key-prompt-modal.component';
import { ConfirmationModalComponent } from '../../../overlay/confirmation-modal/confirmation-modal.component';
import { BackupService } from '../../../../services/backup.service';
import { DataDirectoryService } from '../../../../services/data-directory.service';
import { isActiveBackupStage, isTerminalBackupStage } from '../../../../util/backup-progress-display';
import { BackupListComponent } from './backup-list.component';
import { BackupStatisticsComponent } from './backup-statistics.component';
import { reportBackupVerifyOutcome } from './backup-verify-outcome';
import { BackupRecoveryKeySettingsComponent } from './backup-recovery-key-settings.component';
import { BackupScheduleSettingsComponent } from './backup-schedule-settings.component';

type BackupsModalState =
  | { kind: 'none' }
  | { kind: 'preview'; backup: BackupSummary }
  | { kind: 'deleteConfirm'; backup: BackupSummary }
  | { kind: 'recoveryKeyPrompt'; backup: BackupSummary; invalid: boolean }
  | { kind: 'downloadKeyPrompt'; backup: BackupSummary; invalid: boolean }
  | { kind: 'verifyKeyPrompt'; backup: BackupSummary; invalid: boolean }
  | {
      kind: 'restorePick';
      backup: BackupSummary;
      catalog: BackupComponentCatalogEntry[];
      components: BackupComponentGroupInfo[];
      recoveryKey?: string;
    }
  | {
      kind: 'restoreConfirm';
      backup: BackupSummary;
      components: BackupComponentGroup[];
      recoveryKey?: string;
      adoptsRecoveryKey: boolean;
    };

@Component({
  selector: 'app-backups-settings',
  standalone: true,
  imports: [
    SettingsSectionComponent,
    ButtonComponent,
    ConfirmationModalComponent,
    BackupPreviewModalComponent,
    BackupProgressCardComponent,
    ModalComponent,
    BackupRestoreModalComponent,
    RecoveryKeyPromptModalComponent,
    BackupListComponent,
    BackupStatisticsComponent,
    BackupScheduleSettingsComponent,
    BackupRecoveryKeySettingsComponent,
    TranslatePipe,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './backups-settings.component.html',
  styleUrls: ['./backups-settings.component.scss'],
})
export class BackupsSettingsComponent {
  private readonly backupService = inject(BackupService);
  private readonly toastService = inject(ToastService);
  private readonly localization = inject(LocalizationService);
  private readonly dataDirectory = inject(DataDirectoryService);

  readonly canMutate = this.backupService.canMutate;
  readonly creating = signal(false);
  readonly importing = signal(false);
  readonly inspecting = signal(false);
  readonly openingFolder = signal(false);
  protected readonly canOpenFolder = this.dataDirectory.canOpen;
  readonly modal = signal<BackupsModalState>({ kind: 'none' });

  protected readonly operation = this.backupService.operation;
  protected readonly inlineOperation = computed(() => {
    const op = this.operation();
    return op && this.backupService.progressDialogHidden() && isActiveBackupStage(op.stage) ? op : null;
  });

  protected readonly visibleOperation = computed(() => {
    const op = this.operation();
    return op && this.backupService.progressDialogHidden() && isActiveBackupStage(op.stage) ? null : op;
  });

  protected readonly operationFailed = computed(() => {
    const op = this.operation();
    return op?.stage === 'Failed' && op.error !== 'Cancelled';
  });

  protected dismissOperation(): void {
    const op = this.operation();
    if (op && isActiveBackupStage(op.stage)) {
      this.backupService.hideProgressDialog();
      return;
    }
    this.backupService.dismissOperation();
  }

  protected showOperationDetails(): void {
    this.backupService.showProgressDialog();
  }

  protected cancelOperation(operation: GetBackupStatusResponse): void {
    if (operation.operationId) {
      void this.backupService.cancelOperation(operation.operationId);
    }
  }

  private readonly clearFinishedOperation = effect(() => {
    const op = this.operation();
    if (op && (op.kind === 'Export' || op.kind === 'Verify') && isTerminalBackupStage(op.stage)) {
      untracked(() => this.backupService.dismissOperation());
      return;
    }
    if (op?.stage === 'Failed' && op.error === 'Cancelled') {
      untracked(() => {
        this.toastService.show(this.localization.translateKey(op.kind === 'Restore'
          ? AppStrings.Backup.Progress.RestoreCancelledToast
          : AppStrings.Backup.Progress.CancelledToast), { variant: 'info' });
        this.backupService.dismissOperation();
      });
      return;
    }
    if (op?.stage !== 'Completed') {
      return;
    }

    untracked(() => {
      this.toastService.show(this.localization.translateKey(AppStrings.Settings.Backups.CompletedToast), { variant: 'success' });
      this.backupService.dismissOperation();
    });
  });

  constructor() {
    void this.backupService.load();
    void this.dataDirectory.refresh();
  }

  async createBackup(): Promise<void> {
    this.creating.set(true);
    try {
      const result = await this.backupService.createBackup();
      if (!result.ok && !result.cancelled) {
        this.toastService.show(result.error, { variant: 'error' });
      }
    } finally {
      this.creating.set(false);
    }
  }

  async onImportFileSelected(event: Event): Promise<void> {
    const input = event.target as HTMLInputElement;
    const file = input.files?.[0] ?? null;
    input.value = '';
    if (!file) {
      return;
    }

    this.importing.set(true);
    try {
      const result = await this.backupService.importBackup(file);
      if (!result.ok) {
        this.toastService.show(result.error, { variant: 'error' });
        return;
      }
      this.toastService.show(this.localization.translateKey(AppStrings.Settings.Backups.ImportSucceeded), { variant: 'success' });
      await this.inspectForRestore(result.backup);
    } finally {
      this.importing.set(false);
    }
  }

  onPreview(backup: BackupSummary): void {
    this.modal.set({ kind: 'preview', backup });
  }

  onDownloadKeyRequested(backup: BackupSummary): void {
    this.modal.set({ kind: 'downloadKeyPrompt', backup, invalid: false });
  }

  async onDownloadKeySubmitted(key: string): Promise<void> {
    const state = this.modal();
    if (state.kind !== 'downloadKeyPrompt') {
      return;
    }
    this.inspecting.set(true);
    try {
      const outcome = await this.backupService.downloadBackup(state.backup, key);
      if (outcome.status === 'recoveryKeyRequired' || outcome.status === 'recoveryKeyInvalid') {
        this.modal.set({ kind: 'downloadKeyPrompt', backup: state.backup, invalid: true });
        return;
      }
      this.modal.set({ kind: 'none' });
      if (outcome.status === 'error') {
        this.toastService.show(outcome.message, { variant: 'error' });
      } else if (outcome.status === 'saved' && outcome.path) {
        this.toastService.show(
          this.localization.translateKey(AppStrings.Settings.Backups.DownloadSaved),
          { detail: outcome.path, variant: 'success' });
      }
    } finally {
      this.inspecting.set(false);
    }
  }

  onVerifyKeyRequested(backup: BackupSummary): void {
    this.modal.set({ kind: 'verifyKeyPrompt', backup, invalid: false });
  }

  async openFolder(): Promise<void> {
    if (this.openingFolder()) {
      return;
    }
    this.openingFolder.set(true);
    try {
      if (!(await this.backupService.openFolder())) {
        this.toastService.show(this.localization.translateKey(AppStrings.Settings.Backups.OpenFolderFailed), { variant: 'error' });
      }
    } finally {
      this.openingFolder.set(false);
    }
  }

  async onVerifyKeySubmitted(key: string): Promise<void> {
    const state = this.modal();
    if (state.kind !== 'verifyKeyPrompt') {
      return;
    }
    this.inspecting.set(true);
    try {
      const outcome = await this.backupService.verifyBackup(state.backup.id, key);
      if (outcome.status === 'recoveryKeyRequired' || outcome.status === 'recoveryKeyInvalid') {
        this.modal.set({ kind: 'verifyKeyPrompt', backup: state.backup, invalid: true });
        return;
      }
      this.modal.set({ kind: 'none' });
      reportBackupVerifyOutcome(outcome, this.toastService, this.localization);
    } finally {
      this.inspecting.set(false);
    }
  }

  onDeleteRequested(backup: BackupSummary): void {
    this.modal.set({ kind: 'deleteConfirm', backup });
  }

  async confirmDelete(): Promise<void> {
    const state = this.modal();
    if (state.kind !== 'deleteConfirm') {
      return;
    }
    this.modal.set({ kind: 'none' });
    const result = await this.backupService.deleteBackup(state.backup.id);
    if (!result.ok) {
      this.toastService.show(result.error, { variant: 'error' });
    }
  }

  async onRestoreRequested(backup: BackupSummary): Promise<void> {
    await this.inspectForRestore(backup);
  }

  async onRecoveryKeySubmitted(key: string): Promise<void> {
    const state = this.modal();
    if (state.kind !== 'recoveryKeyPrompt') {
      return;
    }
    this.modal.set({ ...state, invalid: false });
    this.inspecting.set(true);
    try {
      await this.inspectForRestore(state.backup, key);
    } finally {
      this.inspecting.set(false);
    }
  }

  onRestorePicked(components: BackupComponentGroup[]): void {
    const state = this.modal();
    if (state.kind !== 'restorePick') {
      return;
    }
    this.modal.set({
      kind: 'restoreConfirm',
      backup: state.backup,
      components,
      recoveryKey: state.recoveryKey,
      adoptsRecoveryKey: !state.backup.decryptableLocally && components.includes('Integrations'),
    });
  }

  async confirmRestore(): Promise<void> {
    const state = this.modal();
    if (state.kind !== 'restoreConfirm') {
      return;
    }
    this.modal.set({ kind: 'none' });
    const outcome = await this.backupService.prepareRestore(state.backup.id, state.components, state.recoveryKey);
    if (outcome.status === 'error') {
      this.toastService.show(outcome.message, { variant: 'error' });
    } else if (outcome.status !== 'staged' && outcome.status !== 'cancelled') {
      this.toastService.show(this.localization.translateKey(AppStrings.Settings.Backups.RecoveryKeyRequiredToast), { variant: 'error' });
    }
  }

  closeModal(): void {
    this.modal.set({ kind: 'none' });
  }

  private async inspectForRestore(backup: BackupSummary, recoveryKey?: string): Promise<void> {
    const outcome = await this.backupService.inspectBackup(backup.id, recoveryKey);
    const current = this.modal();
    if (recoveryKey && (current.kind !== 'recoveryKeyPrompt' || current.backup.id !== backup.id)) {
      return;
    }
    if (outcome.status === 'success') {
      this.modal.set({
        kind: 'restorePick',
        backup,
        catalog: outcome.catalog,
        components: outcome.components,
        recoveryKey,
      });
      return;
    }
    if (outcome.status === 'recoveryKeyRequired') {
      this.modal.set({ kind: 'recoveryKeyPrompt', backup, invalid: false });
      return;
    }
    if (outcome.status === 'recoveryKeyInvalid') {
      this.modal.set({ kind: 'recoveryKeyPrompt', backup, invalid: true });
      return;
    }
    this.modal.set({ kind: 'none' });
    this.toastService.show(outcome.message, { variant: 'error' });
  }
}
