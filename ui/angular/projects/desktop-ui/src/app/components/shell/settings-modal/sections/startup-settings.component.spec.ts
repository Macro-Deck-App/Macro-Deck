import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { GetAutostartSettingsResponse } from '@macro-deck/runtime';
import { ApiService } from '@shared';
import { StartupSettingsComponent } from './startup-settings.component';
import { EMPTY } from 'rxjs';

describe('StartupSettingsComponent', () => {
  let api: jasmine.SpyObj<ApiService>;

  function installApi(state: GetAutostartSettingsResponse): void {
    api.getAutostartSettings.and.resolveTo(state);
    api.updateAutostartSettings.and.callFake(request =>
      Promise.resolve({ ...state, ...request, success: true, error: null }));
  }

  let stored: boolean | null;
  let setStartMinimized: jasmine.Spy<(enabled: boolean) => Promise<ShellStartMinimizedStatus>>;

  function installShell(initial: boolean | null): void {
    stored = initial;
    setStartMinimized = jasmine.createSpy('setStartMinimized').and.callFake((enabled: boolean) => {
      stored = enabled;
      return Promise.resolve({ enabled, stored: true });
    });
    (window as { macroDeckShell?: unknown }).macroDeckShell = {
      getStartMinimized: () => Promise.resolve({ enabled: stored === true, stored: stored !== null }),
      setStartMinimized,
    };
  }

  afterEach(() => {
    delete (window as { macroDeckShell?: unknown }).macroDeckShell;
  });

  beforeEach(async () => {
    api = jasmine.createSpyObj<ApiService>('ApiService', [
      'getAutostartSettings',
      'updateAutostartSettings',
      'onNotification',
    ]);
    api.onNotification.and.returnValue(EMPTY);
    installApi({ supported: false, enabled: false, openMinimized: false });

    await TestBed.configureTestingModule({
      imports: [StartupSettingsComponent],
      providers: [provideZonelessChangeDetection(), { provide: ApiService, useValue: api }],
    }).compileComponents();
  });

  async function create(): Promise<ComponentFixture<StartupSettingsComponent>> {
    const fixture = TestBed.createComponent(StartupSettingsComponent);
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture;
  }

  function toggles(f: ComponentFixture<StartupSettingsComponent>): HTMLInputElement[] {
    return Array.from(f.nativeElement.querySelectorAll('.ts-input'));
  }

  it('reflects the enabled autostart state from the host', async () => {
    installShell(false);
    installApi({ supported: true, enabled: true, openMinimized: false });
    const fixture = await create();

    const inputs = toggles(fixture);
    expect(inputs.length).toBe(2);
    expect(inputs[0].checked).toBeTrue();
    expect(inputs[0].disabled).toBeFalse();
    expect(inputs[1].disabled).toBeFalse();
    expect(fixture.nativeElement.querySelector('.startup__note')).toBeNull();
  });

  it('offers "start minimized" while autostart is off', async () => {
    installShell(false);
    installApi({ supported: true, enabled: false, openMinimized: false });
    const fixture = await create();

    toggles(fixture)[1].click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(setStartMinimized).toHaveBeenCalledWith(true);
    expect(api.updateAutostartSettings).not.toHaveBeenCalled();
    expect(toggles(fixture)[1].checked).toBeTrue();
  });

  it('offers "start minimized" where the host cannot register autostart', async () => {
    installShell(false);
    const fixture = await create();

    expect(toggles(fixture)[1].disabled).toBeFalse();
    await fixture.componentInstance.setOpenMinimized(true);

    expect(setStartMinimized).toHaveBeenCalledWith(true);
    expect(api.updateAutostartSettings).not.toHaveBeenCalled();
  });

  it('hides "start minimized" outside the desktop app', async () => {
    installApi({ supported: true, enabled: true, openMinimized: true });
    const fixture = await create();

    expect(toggles(fixture).length).toBe(1);
  });

  it('enables autostart through the host API and reflects the applied state', async () => {
    installShell(true);
    installApi({ supported: true, enabled: false, openMinimized: false });
    const fixture = await create();

    toggles(fixture)[0].click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(api.updateAutostartSettings).toHaveBeenCalledWith({ enabled: true, openMinimized: true });
    expect(fixture.componentInstance.enabled()).toBeTrue();
  });

  it('keeps "start minimized" when autostart is turned off', async () => {
    installShell(true);
    installApi({ supported: true, enabled: true, openMinimized: true });
    const fixture = await create();

    toggles(fixture)[0].click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(api.updateAutostartSettings).toHaveBeenCalledWith({ enabled: false, openMinimized: true });
    expect(toggles(fixture)[1].checked).toBeTrue();
    expect(setStartMinimized).not.toHaveBeenCalled();
  });

  it('keeps the autostart entry in step with "start minimized" when autostart is on', async () => {
    installShell(false);
    installApi({ supported: true, enabled: true, openMinimized: false });
    const fixture = await create();

    toggles(fixture)[1].click();
    await fixture.whenStable();
    fixture.detectChanges();

    expect(setStartMinimized).toHaveBeenCalledWith(true);
    expect(api.updateAutostartSettings).toHaveBeenCalledWith({ enabled: true, openMinimized: true });
    expect(fixture.componentInstance.openMinimized()).toBeTrue();
  });

  it('adopts "start minimized" from an autostart entry an earlier version wrote', async () => {
    installShell(null);
    installApi({ supported: true, enabled: true, openMinimized: true });
    const fixture = await create();

    expect(setStartMinimized).toHaveBeenCalledWith(true);
    expect(toggles(fixture)[1].checked).toBeTrue();
  });

  it('stores nothing for an unset preference when the host cannot be read', async () => {
    installShell(null);
    api.getAutostartSettings.and.rejectWith(new Error('offline'));
    const fixture = await create();

    expect(setStartMinimized).not.toHaveBeenCalled();
    expect(toggles(fixture)[1].checked).toBeFalse();
  });

  it('restores "start minimized" when the shell cannot store it', async () => {
    installShell(false);
    installApi({ supported: true, enabled: true, openMinimized: false });
    const fixture = await create();
    setStartMinimized.and.rejectWith(new Error('write failed'));

    await fixture.componentInstance.setOpenMinimized(true);

    expect(fixture.componentInstance.openMinimized()).toBeFalse();
    expect(fixture.componentInstance.openMinimizedBusy()).toBeFalse();
    expect(api.updateAutostartSettings).not.toHaveBeenCalled();
  });

  it('shows a busy spinner and ignores further clicks while a change is in flight', async () => {
    installApi({ supported: true, enabled: false, openMinimized: false });
    const fixture = await create();

    let resolveUpdate!: (state: Awaited<ReturnType<ApiService['updateAutostartSettings']>>) => void;
    api.updateAutostartSettings.and.returnValue(new Promise(resolve => resolveUpdate = resolve));

    toggles(fixture)[0].click();
    fixture.detectChanges();

    expect(fixture.componentInstance.enabledBusy()).toBeTrue();
    expect(fixture.nativeElement.querySelector('.ts-spinner')).toBeTruthy();

    toggles(fixture)[0].click();
    fixture.detectChanges();

    expect(api.updateAutostartSettings).toHaveBeenCalledTimes(1);

    resolveUpdate({ success: true, error: null, supported: true, enabled: true, openMinimized: false });
    await new Promise(resolve => setTimeout(resolve));
    await fixture.whenStable();
    fixture.detectChanges();

    expect(fixture.componentInstance.enabled()).toBeTrue();
    expect(fixture.componentInstance.enabledBusy()).toBeFalse();
    expect(fixture.nativeElement.querySelector('.ts-spinner')).toBeNull();
  });

  it('reloads the persisted state when an update fails', async () => {
    installApi({ supported: true, enabled: false, openMinimized: false });
    const fixture = await create();

    api.updateAutostartSettings.and.rejectWith(new Error('registration failed'));

    await fixture.componentInstance.setEnabled(true);
    await fixture.whenStable();

    expect(api.getAutostartSettings.calls.count()).toBe(2);
    expect(fixture.componentInstance.enabled()).toBeFalse();
    expect(fixture.componentInstance.enabledBusy()).toBeFalse();
  });

  it('shows the unsupported note and disables autostart when the host is unreachable', async () => {
    api.getAutostartSettings.and.rejectWith(new Error('offline'));
    const fixture = await create();

    const inputs = toggles(fixture);
    expect(inputs[0].disabled).toBeTrue();
    expect(fixture.nativeElement.querySelector('.startup__note')).toBeTruthy();
    expect(fixture.componentInstance.supported()).toBeFalse();
  });

  it('shows the unsupported note when the host reports autostart is not supported', async () => {
    const fixture = await create();

    expect(toggles(fixture)[0].disabled).toBeTrue();
    expect(fixture.nativeElement.querySelector('.startup__note')).toBeTruthy();
  });
});
