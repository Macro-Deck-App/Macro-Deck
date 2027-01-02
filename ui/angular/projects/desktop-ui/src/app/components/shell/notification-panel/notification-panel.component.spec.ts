import { Component, computed, provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';

import { CompanionAppStatus, UpdateAdbSettingsResponse, UserNotification, UserNotificationAction } from '@macro-deck/runtime';
import { ApiService } from '@shared';
import { BackupService } from '../../../services/backup.service';
import { ExternalLinkService } from '../../../services/external-link.service';
import { IconPackService } from '../../../services/icon-pack.service';
import { NotificationCenterService } from '../../../services/notification-center.service';
import { RestartNoticeService, SettingsModalService, UpdateModalService, UpdateService } from '../../../services';
import { NotificationPanelComponent } from './notification-panel.component';
import { LIBRARY_CONTENT_TYPES } from '../../../domain/library-content-type';
import { provideLocalizationTesting } from '../../../../testing/localization-test-support';

@Component({
  standalone: true,
  imports: [NotificationPanelComponent],
  template: `
    <div style="position: fixed; top: 0; left: 0; width: 1000px; height: 400px">
      <app-notification-panel [isOpen]="true" />
    </div>
  `,
})
class WideNotificationHostComponent {}

describe('NotificationPanelComponent', () => {
  let fixture: ComponentFixture<NotificationPanelComponent>;
  let notifications: ReturnType<typeof signal<UserNotification[]>>;
  let dismissAllSpy: jasmine.Spy;
  let dismissSpy: jasmine.Spy;
  let resolveLocallySpy: jasmine.Spy;
  let markReadSpy: jasmine.Spy;
  let markAllReadSpy: jasmine.Spy;
  let navigateSpy: jasmine.Spy;
  let settingsOpenSpy: jasmine.Spy;
  let cancelBatchSpy: jasmine.Spy;
  let restartSpy: jasmine.Spy;
  let refreshSpy: jasmine.Spy;
  let restartRequired: ReturnType<typeof signal<boolean>>;
  let updateModalOpenSpy: jasmine.Spy;
  let updateInstallSpy: jasmine.Spy;
  let updateCancelSpy: jasmine.Spy;
  let backupCancelSpy: jasmine.Spy;
  let backupShowSpy: jasmine.Spy;
  let updateAdbSettingsSpy: jasmine.Spy;
  let openExternalSpy: jasmine.Spy;

  function fireAction(notification: UserNotification, action: UserNotificationAction): void {
    fixture.componentInstance.onAction({ notification, action });
  }

  function expectResolvedLocally(kind: UserNotificationAction['kind'], otherConsent: UserNotificationAction['kind']): void {
    expect(resolveLocallySpy).toHaveBeenCalledTimes(1);
    const matches = resolveLocallySpy.calls.mostRecent().args[0] as (entry: UserNotification) => boolean;
    expect(matches(notification({ id: 'request', actions: [{ kind }] }))).toBeTrue();
    expect(matches(notification({ id: 'other-consent', actions: [{ kind: otherConsent }] }))).toBeFalse();
    expect(matches(notification({ id: 'unrelated', actions: [{ kind: 'OpenLogs' }] }))).toBeFalse();
  }

  function notification(overrides: Partial<UserNotification> = {}): UserNotification {
    return {
      id: 'n1',
      sequence: 1,
      timestamp: '2026-07-28T10:00:00+00:00',
      severity: 'Info',
      kind: 'General',
      title: 'Something happened',
      ...overrides,
    };
  }

  async function open(): Promise<void> {
    fixture.componentRef.setInput('isOpen', true);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function menuTrigger(): HTMLButtonElement | null {
    return fixture.nativeElement.querySelector('.np-menu .dropdown-trigger');
  }

  async function openMenu(): Promise<void> {
    menuTrigger()!.click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function menuItem(selector: string): HTMLButtonElement {
    return document.body.querySelector(selector) as HTMLButtonElement;
  }

  beforeEach(async () => {
    notifications = signal<UserNotification[]>([]);
    restartRequired = signal(true);
    dismissAllSpy = jasmine.createSpy('dismissAll');
    dismissSpy = jasmine.createSpy('dismiss');
    resolveLocallySpy = jasmine.createSpy('resolveLocally');
    markReadSpy = jasmine.createSpy('markRead');
    markAllReadSpy = jasmine.createSpy('markAllRead');
    navigateSpy = jasmine.createSpy('navigate').and.resolveTo(true);
    settingsOpenSpy = jasmine.createSpy('open');
    cancelBatchSpy = jasmine.createSpy('cancelBatch').and.resolveTo(true);
    restartSpy = jasmine.createSpy('restartNow').and.resolveTo(undefined);
    refreshSpy = jasmine.createSpy('refresh').and.resolveTo(undefined);
    updateModalOpenSpy = jasmine.createSpy('open');
    updateInstallSpy = jasmine.createSpy('install').and.returnValue(new Promise<void>(() => {}));
    updateCancelSpy = jasmine.createSpy('cancelDownload').and.resolveTo(undefined);
    backupCancelSpy = jasmine.createSpy('cancelOperation').and.resolveTo(undefined);
    backupShowSpy = jasmine.createSpy('showProgressDialog');
    openExternalSpy = jasmine.createSpy('open');

    await TestBed.configureTestingModule({
      imports: [NotificationPanelComponent],
      providers: [
        provideZonelessChangeDetection(),
        ...provideLocalizationTesting(),
        {
          provide: NotificationCenterService,
          useValue: {
            notifications,
            count: computed(() => notifications().length),
            hasNotifications: computed(() => notifications().length > 0),
            hasActiveProgress: computed(() => notifications().some(n => !!n.progress)),
            hasDismissable: computed(() => notifications().some(n => !n.progress)),
            hasUnread: computed(() => notifications().some(n => n.read === false)),
            badgeText: computed(() => `${notifications().length}`),
            dismissAll: dismissAllSpy,
            dismiss: dismissSpy,
            resolveLocally: resolveLocallySpy,
            markRead: markReadSpy,
            markAllRead: markAllReadSpy,
          },
        },
        { provide: Router, useValue: { navigate: navigateSpy } },
        { provide: SettingsModalService, useValue: { open: settingsOpenSpy } },
        { provide: UpdateModalService, useValue: { open: updateModalOpenSpy } },
        { provide: UpdateService, useValue: { install: updateInstallSpy, cancelDownload: updateCancelSpy } },
        { provide: IconPackService, useValue: { cancelBatch: cancelBatchSpy } },
        { provide: BackupService, useValue: { operation: signal(null), cancelOperation: backupCancelSpy, showProgressDialog: backupShowSpy } },
        { provide: ExternalLinkService, useValue: { open: openExternalSpy } },
        {
          provide: RestartNoticeService,
          useValue: { required: restartRequired, restartNow: restartSpy, refresh: refreshSpy },
        },
      ],
    }).compileComponents();

    updateAdbSettingsSpy = spyOn(TestBed.inject(ApiService), 'updateAdbSettings')
      .and.resolveTo({ success: true, error: null, resolvedExecutablePath: 'C:/platform-tools/adb.exe' } as UpdateAdbSettingsResponse);

    fixture = TestBed.createComponent(NotificationPanelComponent);
    fixture.detectChanges();
  });

  it('stays mounted while closed so the shell can animate it shut', () => {
    const panel = fixture.nativeElement.querySelector('.sp-panel') as HTMLElement;
    expect(panel).not.toBeNull();
    expect(panel.classList).not.toContain('sp-panel-open');
    expect(panel.hasAttribute('inert')).toBeTrue();
  });

  it('opens 25rem wide, compact rather than filling the window', async () => {
    const host = TestBed.createComponent(WideNotificationHostComponent);
    host.detectChanges();
    await host.whenStable();

    const panel = host.nativeElement.querySelector('.sp-panel') as HTMLElement;
    panel.getAnimations().forEach(animation => animation.finish());
    const rootFontSizePx = parseFloat(getComputedStyle(document.documentElement).fontSize);

    expect(panel.getBoundingClientRect().width).toBeCloseTo(25 * rootFontSizePx, 0);
  });

  it('shows the empty state when there is nothing to report', async () => {
    await open();

    expect(fixture.nativeElement.querySelector('shared-empty-state')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('app-notification-item')).toBeNull();
  });

  it('keeps row order stable across successive progress-only snapshots', async () => {
    notifications.set([
      notification({ id: 'a', title: 'First', progress: { processed: 1, total: 10 } }),
      notification({ id: 'b', title: 'Second' }),
    ]);
    await open();

    notifications.set([
      notification({ id: 'a', title: 'First', progress: { processed: 5, total: 10 } }),
      notification({ id: 'b', title: 'Second' }),
    ]);
    fixture.detectChanges();

    const titles = Array.from(fixture.nativeElement.querySelectorAll('.ni-title')).map(
      element => (element as HTMLElement).textContent?.trim(),
    );
    expect(titles).toEqual(['First', 'Second']);
  });

  it('lists one row per notification', async () => {
    notifications.set([notification({ id: 'a' }), notification({ id: 'b' })]);
    await open();

    expect(fixture.nativeElement.querySelectorAll('app-notification-item').length).toBe(2);
  });

  it('offers no bulk actions while the only entry is still running and already read', async () => {
    notifications.set([notification({ read: true, progress: { processed: 1, total: 10 } })]);
    await open();

    expect(menuTrigger()).toBeNull();
  });

  it('clears everything from the overflow menu', async () => {
    notifications.set([notification()]);
    await open();
    await openMenu();

    menuItem('.np-clear-all').click();

    expect(dismissAllSpy).toHaveBeenCalled();
  });

  describe('closing once the user has emptied it', () => {
    let closedSpy: jasmine.Spy;

    beforeEach(() => {
      dismissSpy.and.callFake((id: string) => notifications.update(list => list.filter(n => n.id !== id)));
      dismissAllSpy.and.callFake(() => notifications.update(list => list.filter(n => !!n.progress)));
      closedSpy = jasmine.createSpy('closed');
      fixture.componentInstance.closed.subscribe(closedSpy);
    });

    it('closes after clear all removed everything', async () => {
      notifications.set([notification({ id: 'a' }), notification({ id: 'b' })]);
      await open();
      await openMenu();

      menuItem('.np-clear-all').click();

      expect(closedSpy).toHaveBeenCalledTimes(1);
    });

    it('closes when the last entry is dismissed, and only then', async () => {
      notifications.set([notification({ id: 'a' }), notification({ id: 'b' })]);
      await open();

      fixture.componentInstance.onDismiss('a');
      expect(closedSpy).not.toHaveBeenCalled();

      fixture.componentInstance.onDismiss('b');
      expect(closedSpy).toHaveBeenCalledTimes(1);
    });

    it('closes when a DismissNotification action removes the last entry', async () => {
      const update = notification({ id: 'update-1', kind: 'Update' });
      notifications.set([update]);
      await open();

      fireAction(update, { kind: 'DismissNotification' });

      expect(closedSpy).toHaveBeenCalledTimes(1);
    });

    it('stays open while running work is left after clear all', async () => {
      notifications.set([notification({ id: 'a' }), notification({ id: 'run', progress: { processed: 1, total: 4 } })]);
      await open();
      await openMenu();

      menuItem('.np-clear-all').click();

      expect(closedSpy).not.toHaveBeenCalled();
    });

    it('does not close by itself when the host empties the list or it opens empty', async () => {
      notifications.set([notification({ id: 'a' })]);
      await open();

      notifications.set([]);
      fixture.detectChanges();

      expect(closedSpy).not.toHaveBeenCalled();
      expect(fixture.nativeElement.querySelector('shared-empty-state')).not.toBeNull();
    });
  });

  it('offers mark-all-as-read only while something is unread', async () => {
    notifications.set([notification({ read: true })]);
    await open();
    await openMenu();

    expect(menuItem('.np-mark-all-read').disabled).toBeTrue();
    expect(menuItem('.np-clear-all').disabled).toBeFalse();

    notifications.set([notification({ read: false })]);
    fixture.detectChanges();

    expect(menuItem('.np-mark-all-read').disabled).toBeFalse();
  });

  it('marks everything read from the overflow menu', async () => {
    notifications.set([notification({ id: 'a', read: false }), notification({ id: 'b', read: false })]);
    await open();
    await openMenu();

    menuItem('.np-mark-all-read').click();

    expect(markAllReadSpy).toHaveBeenCalled();
  });

  it('names the overflow menu for assistive technology', async () => {
    notifications.set([notification({ read: false })]);
    await open();

    expect(menuTrigger()!.getAttribute('aria-label')).toBe('More notification actions');
  });

  it('heads the list with what needs the user only when there is something else below it', async () => {
    const update = notification({ id: 'update', kind: 'Update', actions: [{ kind: 'InstallUpdate' }] });
    const headings = () => Array.from(fixture.nativeElement.querySelectorAll('.np-section'))
      .map(element => (element as HTMLElement).textContent?.trim());
    const titles = () => Array.from(fixture.nativeElement.querySelectorAll('app-notification-item'))
      .map(element => (element as HTMLElement).querySelector('.ni-title')?.textContent?.trim());

    notifications.set([notification({ id: 'other', title: 'Other' }), { ...update, title: 'Update' }]);
    await open();

    expect(headings()).toEqual(['Requires attention', 'Earlier']);
    expect(titles()).toEqual(['Update', 'Other']);

    notifications.set([{ ...update, title: 'Update' }]);
    fixture.detectChanges();
    expect(headings()).toEqual([]);

    notifications.set([notification({ id: 'other', title: 'Other' })]);
    fixture.detectChanges();
    expect(headings()).toEqual([]);
  });

  it('shows a consent request as pending while the host has not answered, and keeps the panel open', async () => {
    let answer!: (value: UpdateAdbSettingsResponse) => void;
    updateAdbSettingsSpy.and.returnValue(new Promise<UpdateAdbSettingsResponse>(resolve => (answer = resolve)));
    const request = notification({ id: 'adb-1', severity: 'Warning', actions: [{ kind: 'EnablePluginAdb' }] });
    notifications.set([request]);
    await open();
    const closedSpy = jasmine.createSpy('closed');
    fixture.componentInstance.closed.subscribe(closedSpy);

    fireAction(request, { kind: 'EnablePluginAdb' });
    fireAction(request, { kind: 'EnablePluginAdb' });
    fixture.detectChanges();

    const allow = fixture.nativeElement.querySelector('.ni-action button') as HTMLButtonElement;
    expect(allow.disabled).toBeTrue();
    expect(updateAdbSettingsSpy).toHaveBeenCalledTimes(1);
    expect(resolveLocallySpy).not.toHaveBeenCalled();
    expect(closedSpy).not.toHaveBeenCalled();

    answer({ success: true, error: null, resolvedExecutablePath: 'C:/platform-tools/adb.exe' } as UpdateAdbSettingsResponse);
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();

    expectResolvedLocally('EnablePluginAdb', 'EnablePluginCompanionDevices');
    expect((fixture.nativeElement.querySelector('.ni-action button') as HTMLButtonElement).disabled).toBeFalse();
  });

  it('marks one entry read from its own button and leaves read entries without one', async () => {
    notifications.set([notification({ id: 'a', read: false }), notification({ id: 'b', read: true })]);
    await open();

    const buttons = fixture.nativeElement.querySelectorAll('.ni-mark-read button') as NodeListOf<HTMLButtonElement>;
    expect(buttons.length).toBe(1);

    buttons[0].click();

    expect(markReadSpy).toHaveBeenCalledOnceWith('a');
  });

  it('closes on the close button', async () => {
    await open();
    const closedSpy = jasmine.createSpy('closed');
    fixture.componentInstance.closed.subscribe(closedSpy);

    (fixture.nativeElement.querySelector('.sp-close') as HTMLButtonElement).click();

    expect(closedSpy).toHaveBeenCalled();
  });

  it('opens the download page in the browser for a damaged installation', () => {
    fireAction(notification(), { kind: 'OpenDownloadPage' });

    expect(openExternalSpy).toHaveBeenCalledOnceWith('https://macro-deck.app/download');
    expect(navigateSpy).not.toHaveBeenCalled();
  });

  it('opens the troubleshooting guide at the section the notification names', () => {
    fireAction(notification(), {
      kind: 'OpenTroubleshootingGuide',
      target: 'macro-deck-was-not-updated-completely',
    });

    expect(openExternalSpy).toHaveBeenCalledOnceWith(
      'https://docs.macro-deck.app/guide/troubleshooting/#macro-deck-was-not-updated-completely',
    );
  });

  it('sends OpenLogs to the Developer page Logs tab, not a standalone route', () => {
    fireAction(notification(), { kind: 'OpenLogs' });

    expect(navigateSpy).toHaveBeenCalledWith(['/developer'], { queryParams: { tab: 'logs' } });
  });

  it('opens the approvals page for a step that waits for secret approval', () => {
    fireAction(notification(), { kind: 'OpenSecretApprovals' });

    expect(navigateSpy).toHaveBeenCalledWith(['/approvals']);
  });

  it('opens the installed extensions for an extension update notification', () => {
    fireAction(notification(), { kind: 'OpenExtensionStore', target: 'installed' });

    expect(navigateSpy).toHaveBeenCalledWith(['/store', 'installed']);
  });

  it('opens the store for a store notification without a target', () => {
    fireAction(notification(), { kind: 'OpenExtensionStore' });

    expect(navigateSpy).toHaveBeenCalledWith(['/store']);
  });

  it('navigates to the integration an integration notification came from', () => {
    fireAction(notification(), { kind: 'OpenIntegration', target: 'obs' });

    expect(navigateSpy).toHaveBeenCalledWith(['/integrations', 'obs']);
  });

  it('opens the About settings section for an update notification', () => {
    fireAction(notification(), { kind: 'OpenUpdateSettings' });

    expect(settingsOpenSpy).toHaveBeenCalledWith('about');
  });

  it('opens the Backups settings section for a recovery key that was not saved', () => {
    fireAction(notification(), { kind: 'OpenBackupSettings' });

    expect(settingsOpenSpy).toHaveBeenCalledWith('backups');
  });

  it('restarts through the shared notice', async () => {
    fireAction(notification(), { kind: 'RestartApplication' });
    await fixture.whenStable();

    expect(restartSpy).toHaveBeenCalled();
  });

  it('refreshes the restart notice first when it has not seen the host state', async () => {
    restartRequired.set(false);

    fireAction(notification(), { kind: 'RestartApplication' });
    await fixture.whenStable();

    expect(refreshSpy).toHaveBeenCalled();
    expect(restartSpy).toHaveBeenCalled();
  });

  it('cancels the import batch an icon-import notification points at', () => {
    fixture.componentInstance.onCancel(notification({ kind: 'IconImport', cancelKey: 'batch-1' }));

    expect(cancelBatchSpy).toHaveBeenCalledWith('batch-1');
  });

  it('ignores a cancel for a kind that has no batch behind it', () => {
    fixture.componentInstance.onCancel(notification({ kind: 'General', cancelKey: 'batch-1' }));

    expect(cancelBatchSpy).not.toHaveBeenCalled();
  });

  it('cancels the download behind an update notification', () => {
    fixture.componentInstance.onCancel(notification({ kind: 'Update', cancelKey: 'update-download' }));

    expect(updateCancelSpy).toHaveBeenCalled();
  });

  it('brings back the full backup dialog from a backup notification', () => {
    fixture.componentInstance.onShowBackupDetails();

    expect(backupShowSpy).toHaveBeenCalled();
    expect(settingsOpenSpy).toHaveBeenCalledWith('backups');
  });

  it('cancels the backup behind a backup notification', () => {
    fixture.componentInstance.onCancel(notification({ kind: 'General', cancelKey: 'backup:op-7' }));

    expect(backupCancelSpy).toHaveBeenCalledOnceWith('op-7');
  });

  it('ignores a cancel on an update notification with no cancelKey', () => {
    fixture.componentInstance.onCancel(notification({ kind: 'Update', cancelKey: undefined }));

    expect(updateCancelSpy).not.toHaveBeenCalled();
  });

  // Asserted against the registry rather than a literal path: the requirement is that the action
  // lands on icon pack management, wherever the library keeps it (issue #845 moved it).
  it('closes itself once an action has taken the user somewhere', () => {
    const closedSpy = jasmine.createSpy('closed');
    fixture.componentInstance.closed.subscribe(closedSpy);
    const iconPacks = TestBed.inject(LIBRARY_CONTENT_TYPES).find(type => type.id === 'icon-packs');

    fireAction(notification(), { kind: 'OpenIconPacks' });

    expect(navigateSpy).toHaveBeenCalledWith([iconPacks!.route]);
    expect(closedSpy).toHaveBeenCalled();
  });

  describe('plugin ADB access action', () => {
    it('turns on ADB and plugin access and clears the question without touching any other ADB setting', async () => {
      notifications.set([notification({ id: 'adb-1', severity: 'Warning' })]);

      fireAction(notification({ id: 'adb-1', severity: 'Warning' }), { kind: 'EnablePluginAdb' });
      await new Promise(resolve => setTimeout(resolve));

      expect(updateAdbSettingsSpy).toHaveBeenCalledOnceWith({ enabled: true, allowPlugins: true });
      expectResolvedLocally('EnablePluginAdb', 'EnablePluginCompanionDevices');
      expect(settingsOpenSpy).not.toHaveBeenCalled();
    });

    it('keeps the question and opens the ADB settings when the change could not be saved', async () => {
      updateAdbSettingsSpy.and.rejectWith(new Error('offline'));

      fireAction(notification({ id: 'adb-1', severity: 'Warning' }), { kind: 'EnablePluginAdb' });
      await new Promise(resolve => setTimeout(resolve));

      expect(resolveLocallySpy).not.toHaveBeenCalled();
      expect(settingsOpenSpy).toHaveBeenCalledWith('adb');
    });

    it('labels the action so the user can tell what it allows', async () => {
      notifications.set([notification({
        id: 'adb-1',
        severity: 'Warning',
        title: 'A plugin wants to use ADB',
        actions: [{ kind: 'EnablePluginAdb' }, { kind: 'DismissNotification' }],
      })]);
      await open();

      expect(fixture.nativeElement.textContent).toContain('Allow');
    });
  });

  describe('plugin Companion device access action', () => {
    it('allows plugins to use Companion devices and clears the question', async () => {
      const accessSpy = spyOn(TestBed.inject(ApiService), 'updateCompanionAppPluginAccess')
        .and.resolveTo({ allowPlugins: true } as CompanionAppStatus);

      fireAction(notification({ id: 'companion-1', severity: 'Warning' }), { kind: 'EnablePluginCompanionDevices' });
      await new Promise(resolve => setTimeout(resolve));

      expect(accessSpy).toHaveBeenCalledOnceWith(true);
      expectResolvedLocally('EnablePluginCompanionDevices', 'EnablePluginAdb');
      expect(updateAdbSettingsSpy).not.toHaveBeenCalled();
    });
  });

  describe('update notification actions (issue #249)', () => {
    it('opens the update modal for OpenUpdateDetails, not the settings modal', () => {
      const closedSpy = jasmine.createSpy('closed');
      fixture.componentInstance.closed.subscribe(closedSpy);

      fireAction(notification({ kind: 'Update' }), { kind: 'OpenUpdateDetails' });

      expect(updateModalOpenSpy).toHaveBeenCalled();
      expect(settingsOpenSpy).not.toHaveBeenCalled();
      expect(closedSpy).toHaveBeenCalled();
    });

    it('installs through the update service for InstallUpdate', () => {
      fireAction(notification({ kind: 'Update' }), { kind: 'InstallUpdate' });

      expect(updateInstallSpy).toHaveBeenCalled();
    });

    it('dismisses one notification for DismissNotification without closing the panel', () => {
      notifications.set([notification({ id: 'update-1', kind: 'Update' })]);
      const closedSpy = jasmine.createSpy('closed');
      fixture.componentInstance.closed.subscribe(closedSpy);

      fireAction(notification({ id: 'update-1', kind: 'Update' }), { kind: 'DismissNotification' });

      expect(dismissSpy).toHaveBeenCalledWith('update-1');
      expect(closedSpy).not.toHaveBeenCalled();
    });
  });
});
