import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { EMPTY } from 'rxjs';
import { BackupComponentGroup, BackupSummary } from '@macro-deck/runtime';
import { ApiService, AuthService, ToastService } from '@shared';
import { BackupRestoreModalComponent } from '../../../backup/backup-restore-modal/backup-restore-modal.component';
import { BackupService } from '../../../../services/backup.service';
import { BackupsSettingsComponent } from './backups-settings.component';

function backup(id: string, overrides: Partial<BackupSummary> = {}): BackupSummary {
  return {
    id,
    providerId: 'local',
    providerDisplayName: 'This computer',
    name: `Backup ${id}`,
    createdAt: '2026-08-17T03:00:00Z',
    trigger: 'Manual',
    macroDeckVersion: '3.0.0',
    sizeBytes: 1024,
    formatVersion: 1,
    isRemote: false,
    decryptableLocally: true,
    imported: false,
    damaged: false,
    unreadable: false,
    components: ['Profiles'],
    ...overrides,
  };
}

describe('BackupsSettingsComponent', () => {
  let fixture: ComponentFixture<BackupsSettingsComponent>;
  let api: jasmine.SpyObj<ApiService>;
  let toastSpy: jasmine.SpyObj<ToastService>;

  beforeEach(() => jasmine.clock().install());
  afterEach(() => jasmine.clock().uninstall());

  async function create(localConnection = true): Promise<ComponentFixture<BackupsSettingsComponent>> {
    api = jasmine.createSpyObj<ApiService>('ApiService', [
      'getBackups', 'createBackup', 'deleteBackup', 'downloadBackup',
      'prepareBackupExport', 'discardBackupExport', 'verifyBackup',
      'getDataDirectory', 'openBackupsFolder',
      'getBackupSettings', 'updateBackupSettings',
      'getBackupRecoveryKeyState', 'createBackupRecoveryKey', 'acknowledgeBackupRecoveryKey', 'revealBackupRecoveryKey',
      'getBackupStatus', 'inspectBackup', 'importBackup', 'prepareRestore', 'commitRestore', 'cancelRestore',
      'restartApplication',
      'onNotification',
    ]);
    api.onNotification.and.returnValue(EMPTY);
    api.getDataDirectory.and.resolveTo({ path: '/data', canOpen: localConnection });
    api.openBackupsFolder.and.resolveTo({ success: true });
    api.getBackups.and.resolveTo({ backups: [backup('a'), backup('b')], retentionKeepLatest: 7, storageBytes: 2048 });
    api.getBackupSettings.and.resolveTo({
      scheduleFrequency: 'off',
      scheduleTimeOfDay: '03:00',
      scheduleDayOfWeek: 'Sunday',
      scheduleDayOfMonth: 1,
      retentionPolicy: 'keep-latest',
      retentionKeepLatest: 7,
      beforeHostUpdate: false,
      beforePluginUpdate: false,
      preUpdateBackupSupported: true,
      minimumRetentionCount: 1,
      maximumRetentionCount: 100,
    });
    api.getBackupRecoveryKeyState.and.resolveTo({
      availability: 'Available', keyId: 'k1', createdAt: '2026-08-01T00:00:00Z', exportedAt: '2026-08-01T00:00:00Z',
    });
    api.getBackupStatus.and.resolveTo({ kind: 'Create', stage: 'Idle', trigger: 'Manual', updatedAt: '2026-08-17T03:00:00Z' });

    toastSpy = jasmine.createSpyObj<ToastService>('ToastService', ['show']);

    TestBed.configureTestingModule({
      imports: [BackupsSettingsComponent],
      providers: [
        provideZonelessChangeDetection(),
        { provide: ApiService, useValue: api },
        { provide: AuthService, useValue: { trusted: signal(true) } },
        { provide: ToastService, useValue: toastSpy },
      ],
    });

    const f = TestBed.createComponent(BackupsSettingsComponent);
    f.detectChanges();
    await f.whenStable();
    f.detectChanges();
    return f;
  }

  async function settle(): Promise<void> {
    for (let round = 0; round < 5; round++) {
      fixture.detectChanges();
      await fixture.whenStable();
      await Promise.resolve();
    }
    fixture.detectChanges();
  }

  function recoveryKeyPrompt(): HTMLElement | null {
    return fixture.nativeElement.querySelector('shared-recovery-key-prompt-modal .modal-overlay:not(.closing)');
  }

  async function submitRecoveryKey(key: string): Promise<void> {
    const input = recoveryKeyPrompt()!.querySelector('input') as HTMLInputElement;
    input.value = key;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    const continueButton = Array.from(recoveryKeyPrompt()!.querySelectorAll('shared-button button'))
      .find(el => (el as HTMLElement).textContent?.trim() === 'Continue') as HTMLButtonElement;
    expect(continueButton.disabled).withContext('Continue enabled after typing').toBeFalse();
    continueButton.click();
    await settle();
  }

  async function chooseImportFile(file: File): Promise<void> {
    const input = fixture.nativeElement.querySelector('input[type="file"]') as HTMLInputElement;
    const transfer = new DataTransfer();
    transfer.items.add(file);
    input.files = transfer.files;
    input.dispatchEvent(new Event('change'));
    await settle();
  }

  function confirmationButton(label: string): HTMLButtonElement {
    return Array.from(fixture.nativeElement.querySelectorAll('shared-confirmation-modal shared-button button'))
      .find(el => (el as HTMLElement).textContent?.trim() === label) as HTMLButtonElement;
  }

  describe('operation feedback', () => {
    async function pushStatus(stage: string): Promise<void> {
      const service = TestBed.inject(BackupService);
      service.operation.set({
        operationId: 'op1',
        kind: 'Create',
        stage: stage as never,
        trigger: 'Manual',
        updatedAt: '2026-08-17T03:00:00Z',
        errorMessage: stage === 'Failed' ? 'The disk is full' : undefined,
      });
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    }

    it('shows a running operation in a modal rather than inline in the pane', async () => {
      fixture = await create();

      await pushStatus('Encrypting');

      const modal = fixture.nativeElement.querySelector('shared-modal');
      expect(modal).toBeTruthy();
      expect(modal.textContent).toContain('Copying and encrypting your data');
    });

    async function closeModalWithX(): Promise<void> {
      (fixture.nativeElement.querySelector('shared-modal .modal-close-btn') as HTMLButtonElement).click();
      jasmine.clock().tick(150);
      fixture.detectChanges();
      await fixture.whenStable();
    }

    it('stays closed when its X is clicked while the backup keeps running', async () => {
      fixture = await create();
      await pushStatus('Saving');

      await closeModalWithX();
      await pushStatus('Validating');

      expect(fixture.nativeElement.querySelector('shared-modal')).toBeNull();
    });

    it('shows the running backup in the section while its dialog is closed, with a way back', async () => {
      fixture = await create();
      await pushStatus('Saving');
      await closeModalWithX();

      const running = fixture.nativeElement.querySelector('.bks-running') as HTMLElement;
      expect(running?.querySelector('shared-backup-progress-card')).toBeTruthy();

      const details = Array.from(running.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
        .find(button => button.textContent?.includes('Show details'));
      details!.click();
      fixture.detectChanges();
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('shared-modal shared-backup-progress-card')).toBeTruthy();
      expect(fixture.nativeElement.querySelector('.bks-running')).toBeNull();
    });

    it('comes back when the details are asked for again', async () => {
      fixture = await create();
      await pushStatus('Saving');
      await closeModalWithX();

      TestBed.inject(BackupService).showProgressDialog();
      fixture.detectChanges();
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('shared-modal shared-backup-progress-card')).toBeTruthy();
    });

    it('still shows a failure of a backup whose dialog was closed', async () => {
      fixture = await create();
      await pushStatus('Saving');
      await closeModalWithX();

      await pushStatus('Failed');

      expect(fixture.nativeElement.querySelector('shared-modal')?.textContent).toContain('The disk is full');
    });

    it('ends a cancelled backup quietly with a toast, not as a failure', async () => {
      fixture = await create();
      await pushStatus('Saving');
      const service = TestBed.inject(BackupService);

      service.operation.set({
        operationId: 'op1',
        kind: 'Create',
        stage: 'Failed',
        trigger: 'Manual',
        error: 'Cancelled',
        updatedAt: '2026-08-17T03:00:01Z',
      });
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('shared-modal')).toBeNull();
      expect(toastSpy.show).toHaveBeenCalledWith(jasmine.any(String), { variant: 'info' });
    });

    // The complaint that started this: a finished operation used to leave a large empty box behind.
    it('closes the modal on success and reports it as a toast instead', async () => {
      fixture = await create();
      await pushStatus('Encrypting');

      await pushStatus('Completed');

      expect(fixture.nativeElement.querySelector('shared-modal')).toBeNull();
      expect(toastSpy.show).toHaveBeenCalled();
      expect(TestBed.inject(BackupService).operation()).toBeNull();
    });

    it('keeps a failure on screen with its reason until it is dismissed', async () => {
      fixture = await create();

      await pushStatus('Failed');

      const modal = fixture.nativeElement.querySelector('shared-modal');
      expect(modal).toBeTruthy();
      expect(modal.textContent).toContain('The disk is full');
      expect(TestBed.inject(BackupService).operation()).not.toBeNull();
    });
  });

  describe('reading a backup', () => {
    async function pushStatus(kind: 'Export' | 'Verify', stage: string, error?: string): Promise<void> {
      TestBed.inject(BackupService).operation.set({
        operationId: 'op2',
        kind,
        stage: stage as never,
        trigger: 'Manual',
        updatedAt: '2026-08-17T03:00:00Z',
        error,
      });
      await settle();
    }

    it('shows a check while it runs and leaves its result to whoever asked', async () => {
      fixture = await create();

      await pushStatus('Verify', 'Validating');
      const running = fixture.nativeElement.querySelector('shared-modal')?.textContent as string;
      await pushStatus('Verify', 'Completed');

      expect(running).toContain('Checking the backup');
      expect(fixture.nativeElement.querySelector('shared-modal')).toBeNull();
      expect(toastSpy.show).not.toHaveBeenCalled();
    });

    it('does not announce a prepared download as a finished backup', async () => {
      fixture = await create();

      await pushStatus('Export', 'Saving');
      const running = fixture.nativeElement.querySelector('shared-modal')?.textContent as string;
      await pushStatus('Export', 'Completed');

      expect(running).toContain('Preparing download');
      expect(fixture.nativeElement.querySelector('shared-modal')).toBeNull();
      expect(toastSpy.show).not.toHaveBeenCalled();
    });

    it('asks for the recovery key of an older backup, keeps asking after a wrong one, then downloads', async () => {
      fixture = await create();
      api.getBackups.and.resolveTo({
        backups: [backup('old', { decryptableLocally: false })], retentionKeepLatest: 7, storageBytes: 2048,
      });
      await TestBed.inject(BackupService).loadBackups();
      api.prepareBackupExport.and.callFake(async (_id, request) => request?.recoveryKey === 'RIGHT'
        ? { success: true, recoveryKeyRequired: false }
        : {
            success: false,
            recoveryKeyRequired: !request?.recoveryKey,
            error: { code: request?.recoveryKey ? 'RecoveryKeyInvalid' : 'RecoveryKeyRequired', message: 'no' },
          });
      api.downloadBackup.and.resolveTo({ blob: new Blob(['x']), fileName: 'old.macroDeckBackup' });
      spyOn(HTMLAnchorElement.prototype, 'click');
      await settle();

      const list = fixture.debugElement.query(By.css('app-backup-list')).componentInstance;
      await list.download(list.backups()[0]);
      await settle();
      expect(recoveryKeyPrompt()).withContext('asks for the key').not.toBeNull();

      const input = recoveryKeyPrompt()!.querySelector('input') as HTMLInputElement;
      input.value = 'WRONG';
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      await fixture.componentInstance.onDownloadKeySubmitted('WRONG');
      await settle();
      expect(recoveryKeyPrompt()).withContext('keeps asking').not.toBeNull();
      expect(api.downloadBackup).not.toHaveBeenCalled();

      await fixture.componentInstance.onDownloadKeySubmitted('RIGHT');
      await settle();

      expect(api.prepareBackupExport.calls.mostRecent().args).toEqual(['old', { recoveryKey: 'RIGHT' }]);
      expect(api.downloadBackup).toHaveBeenCalledOnceWith('old');
      expect(recoveryKeyPrompt()).toBeNull();
    });

    it('asks for the recovery key of an older backup before checking it, and keeps asking after a wrong one', async () => {
      fixture = await create();
      api.getBackups.and.resolveTo({
        backups: [backup('old', { decryptableLocally: false })], retentionKeepLatest: 7, storageBytes: 2048,
      });
      await TestBed.inject(BackupService).loadBackups();
      api.verifyBackup.and.callFake(async (_id, request) => request?.recoveryKey === 'RIGHT'
        ? { success: true, healthy: true, damagedFiles: 0, unreadable: false }
        : {
            success: false,
            healthy: false,
            damagedFiles: 0,
            unreadable: false,
            error: { code: request?.recoveryKey ? 'RecoveryKeyInvalid' : 'RecoveryKeyRequired', message: 'no' },
          });
      await settle();

      const list = fixture.debugElement.query(By.css('app-backup-list')).componentInstance;
      await list.verify(list.backups()[0]);
      await settle();
      expect(recoveryKeyPrompt()).withContext('asks for the key').not.toBeNull();
      expect(toastSpy.show).not.toHaveBeenCalled();

      await fixture.componentInstance.onVerifyKeySubmitted('WRONG');
      await settle();
      expect(recoveryKeyPrompt()).withContext('keeps asking').not.toBeNull();

      await fixture.componentInstance.onVerifyKeySubmitted('RIGHT');
      await settle();

      expect(api.verifyBackup.calls.mostRecent().args).toEqual(['old', { recoveryKey: 'RIGHT' }]);
      expect(recoveryKeyPrompt()).toBeNull();
      expect(toastSpy.show).toHaveBeenCalledWith('The backup is intact', { variant: 'success' });
    });
  });

  describe('delete (issue #36, spec 1)', () => {
    it('calls the API only after confirmation, once with the second backup\'s id, and never after cancelling', async () => {
      fixture = await create();
      api.deleteBackup.and.resolveTo({ success: true });

      const secondBackup = backup('b');
      fixture.componentInstance.onDeleteRequested(secondBackup);
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('shared-confirmation-modal')).toBeTruthy();
      expect(api.deleteBackup).not.toHaveBeenCalled();

      confirmationButton('Delete').click();
      fixture.detectChanges();
      jasmine.clock().tick(150);
      await fixture.whenStable();

      expect(api.deleteBackup).toHaveBeenCalledOnceWith('b');
    });

    it('never calls the API when the confirmation is cancelled', async () => {
      fixture = await create();

      fixture.componentInstance.onDeleteRequested(backup('a'));
      fixture.detectChanges();

      confirmationButton('Cancel').click();
      fixture.detectChanges();
      jasmine.clock().tick(150);
      await fixture.whenStable();

      expect(api.deleteBackup).not.toHaveBeenCalled();
    });
  });

  describe('restore (issue #36, spec 2)', () => {
    it('requires the group modal and then the danger confirmation, and passes only the selected groups', async () => {
      fixture = await create();
      api.inspectBackup.and.resolveTo({
        success: true,
        backup: backup('a'),
        recoveryKeyRequired: false,
        components: [],
        catalog: [
          { id: 'Profiles', requires: [] },
          { id: 'Icons', requires: [] },
        ],
      });
      api.prepareRestore.and.resolveTo({
        success: true,
        restoreId: 'r1',
        backupId: 'a',
        effective: ['Icons'],
        autoSelected: [],
        warnings: [],
        recoveryKeyRequired: false,
        safetyBackupCreated: true,
        catalog: [],
      });

      await fixture.componentInstance.onRestoreRequested(backup('a'));
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      const pickModal = fixture.debugElement.query(By.directive(BackupRestoreModalComponent));
      expect(pickModal).toBeTruthy();
      expect(fixture.nativeElement.querySelector('shared-confirmation-modal')).toBeNull();
      expect(api.prepareRestore).not.toHaveBeenCalled();

      // Group picker's own "Continue" only advances to the danger confirmation - it never restores by itself.
      (pickModal.componentInstance as BackupRestoreModalComponent).confirmed.emit(['Icons']);
      fixture.detectChanges();

      expect(fixture.debugElement.query(By.directive(BackupRestoreModalComponent))).toBeNull();
      expect(fixture.nativeElement.querySelector('shared-confirmation-modal')).toBeTruthy();
      expect(confirmationButton('Restore')).toBeTruthy();
      expect(api.prepareRestore).not.toHaveBeenCalled();

      confirmationButton('Restore').click();
      fixture.detectChanges();
      jasmine.clock().tick(150);
      await fixture.whenStable();

      expect(api.prepareRestore).toHaveBeenCalledOnceWith({ backupId: 'a', components: ['Icons'], recoveryKey: undefined });
    });

    it('never calls prepareRestore when the danger confirmation is cancelled', async () => {
      fixture = await create();
      api.inspectBackup.and.resolveTo({
        success: true,
        backup: backup('a'),
        recoveryKeyRequired: false,
        components: [],
        catalog: [{ id: 'Profiles', requires: [] }],
      });

      await fixture.componentInstance.onRestoreRequested(backup('a'));
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      const pickModal = fixture.debugElement.query(By.directive(BackupRestoreModalComponent));
      (pickModal.componentInstance as BackupRestoreModalComponent).confirmed.emit(['Profiles']);
      fixture.detectChanges();

      confirmationButton('Cancel').click();
      fixture.detectChanges();
      jasmine.clock().tick(150);
      await fixture.whenStable();

      expect(api.prepareRestore).not.toHaveBeenCalled();
    });
  });
  describe('restore from another installation', () => {
    const foreign = backup('f', { decryptableLocally: false, imported: true });
    const catalog = [
      { id: 'Integrations' as const, requires: [] },
      { id: 'Plugins' as const, requires: ['Integrations' as const] },
      { id: 'Profiles' as const, requires: [] },
    ];

    function answerInspect(): void {
      api.inspectBackup.and.callFake(async (_id: string, key?: string) => {
        if (!key) {
          return { success: true, backup: foreign, recoveryKeyRequired: true, components: [], catalog };
        }
        if (key !== 'the-right-key') {
          return {
            success: false,
            error: { code: 'RecoveryKeyInvalid', message: 'x' },
            recoveryKeyRequired: false,
            components: [],
            catalog: [],
          };
        }
        return { success: true, backup: foreign, recoveryKeyRequired: true, components: [], catalog };
      });
    }

    it('asks for the recovery key, keeps asking after a wrong one, and restores with the right one', async () => {
      fixture = await create();
      answerInspect();
      api.prepareRestore.and.resolveTo({
        success: true, restoreId: 'r1', backupId: 'f', effective: ['Plugins', 'Integrations'], autoSelected: [],
        warnings: [], recoveryKeyRequired: true, safetyBackupCreated: true, catalog: [],
      });

      await fixture.componentInstance.onRestoreRequested(foreign);
      await settle();

      expect(recoveryKeyPrompt()).withContext('the prompt is the only way in').toBeTruthy();
      expect(fixture.debugElement.query(By.directive(BackupRestoreModalComponent))).toBeNull();

      await submitRecoveryKey('a-wrong-key');

      expect(recoveryKeyPrompt()).withContext('a rejected key must leave the prompt on screen').toBeTruthy();
      expect(recoveryKeyPrompt()!.textContent).toContain('That recovery key was not accepted');

      await submitRecoveryKey('the-right-key');

      const pickModal = fixture.debugElement.query(By.directive(BackupRestoreModalComponent));
      expect(pickModal).toBeTruthy();
      (pickModal.componentInstance as BackupRestoreModalComponent).confirmed.emit(['Plugins', 'Integrations']);
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('shared-confirmation-modal').textContent)
        .toContain('Macro Deck uses the recovery key you just entered');

      confirmationButton('Restore').click();
      fixture.detectChanges();
      jasmine.clock().tick(150);
      await fixture.whenStable();

      expect(api.prepareRestore).toHaveBeenCalledOnceWith({
        backupId: 'f', components: ['Plugins', 'Integrations'], recoveryKey: 'the-right-key',
      });
    });

    for (const { components, signsOut } of [
      { components: ['Accounts', 'Profiles'] as BackupComponentGroup[], signsOut: true },
      { components: ['Profiles'] as BackupComponentGroup[], signsOut: false },
    ]) {
      it(`${signsOut ? 'warns' : 'does not warn'} that everyone is signed out when restoring ${components.join(', ')}`, async () => {
        fixture = await create();
        answerInspect();

        await fixture.componentInstance.onRestoreRequested(foreign);
        await settle();
        await submitRecoveryKey('the-right-key');

        const pickModal = fixture.debugElement.query(By.directive(BackupRestoreModalComponent));
        (pickModal.componentInstance as BackupRestoreModalComponent).confirmed.emit(components);
        fixture.detectChanges();

        const text = fixture.nativeElement.querySelector('shared-confirmation-modal').textContent as string;
        expect(text.includes('Every device and browser is signed out')).toBe(signsOut);
      });
    }

    it('does not claim the recovery key changes when the restore leaves the secrets alone', async () => {
      fixture = await create();
      answerInspect();

      await fixture.componentInstance.onRestoreRequested(foreign);
      await settle();
      await submitRecoveryKey('the-right-key');

      const pickModal = fixture.debugElement.query(By.directive(BackupRestoreModalComponent));
      (pickModal.componentInstance as BackupRestoreModalComponent).confirmed.emit(['Profiles']);
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('shared-confirmation-modal').textContent)
        .not.toContain('Macro Deck uses the recovery key you just entered');
    });

    it('does not claim the recovery key changes when integrations were unchecked', async () => {
      fixture = await create();
      answerInspect();

      await fixture.componentInstance.onRestoreRequested(foreign);
      await settle();
      await submitRecoveryKey('the-right-key');

      const pickModal = fixture.debugElement.query(By.directive(BackupRestoreModalComponent));
      (pickModal.componentInstance as BackupRestoreModalComponent).confirmed.emit(['Plugins']);
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('shared-confirmation-modal').textContent)
        .not.toContain('Macro Deck uses the recovery key you just entered');
    });

    it('imports a chosen backup file and goes straight on to restoring it', async () => {
      fixture = await create();
      answerInspect();
      api.importBackup.and.resolveTo({ success: true, backup: foreign });

      await chooseImportFile(new File(['archive'], 'other.macroDeckBackup'));

      expect(api.importBackup).toHaveBeenCalledTimes(1);
      expect(toastSpy.show).toHaveBeenCalledWith('Backup imported', jasmine.objectContaining({ variant: 'success' }));
      expect(api.inspectBackup).toHaveBeenCalledWith('f', undefined);
      expect(recoveryKeyPrompt()).toBeTruthy();
    });

    it('explains a rejected import in the user\'s language', async () => {
      fixture = await create();
      api.importBackup.and.resolveTo({
        success: false,
        error: {
          code: 'InvalidArchive',
          message: { $localized: { scope: 'macrodeck.app', key: 'Errors.Backup.InvalidArchive' } } as never,
        },
      });

      await chooseImportFile(new File(['not a backup'], 'notes.macroDeckBackup'));

      expect(toastSpy.show).toHaveBeenCalledWith(
        'The file is not a valid Macro Deck backup', jasmine.objectContaining({ variant: 'error' }));
      expect(api.inspectBackup).not.toHaveBeenCalled();
    });

    it('reports an import that never reached the host without leaking transport details', async () => {
      fixture = await create();
      api.importBackup.and.rejectWith(new Error('Payload Too Large'));

      await chooseImportFile(new File(['archive'], 'big.macroDeckBackup'));

      expect(toastSpy.show).toHaveBeenCalledWith(
        'The backup could not be imported', jasmine.objectContaining({ variant: 'error' }));
    });
  });

  describe('opening the backups folder', () => {
    function openFolderButton(): HTMLButtonElement | null {
      return fixture.nativeElement.querySelector('[data-testid="backups-open-folder"] button');
    }

    it('opens the folder on the computer Macro Deck runs on', async () => {
      fixture = await create();
      await settle();

      openFolderButton()!.click();
      await settle();

      expect(api.openBackupsFolder).toHaveBeenCalledTimes(1);
      expect(toastSpy.show).not.toHaveBeenCalled();
    });

    it('says so when the folder could not be opened', async () => {
      fixture = await create();
      await settle();
      api.openBackupsFolder.and.resolveTo({ success: false });

      openFolderButton()!.click();
      await settle();

      expect(toastSpy.show).toHaveBeenCalledWith(
        'The backups folder could not be opened.', jasmine.objectContaining({ variant: 'error' }));
    });

    it('is not offered to a connection from another computer', async () => {
      fixture = await create(false);
      await settle();

      expect(openFolderButton()).toBeNull();
    });
  });
});
