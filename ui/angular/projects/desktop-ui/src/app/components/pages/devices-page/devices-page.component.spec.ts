import { WritableSignal, provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Router, provideRouter } from '@angular/router';
import { Device, Profile } from '@macro-deck/runtime';
import { ApiService, AuthService, DeviceIdentityService, ProfileService, ScreenSaverService, ToastService } from '@shared';
import { DeviceService } from '../../../services/device.service';
import { Integration, IntegrationService } from '../../../services/integration.service';
import { DEVICES_FILTER_KEY, DEVICES_SORT_KEY, DevicesPageComponent } from './devices-page.component';
import { provideLocalizationTesting } from '../../../../testing/localization-test-support';

function device(id: string, overrides: Partial<Device> = {}): Device {
  return {
    id,
    name: `Device ${id}`,
    nameIsCustom: false,
    clientType: 'web-client',
    formFactor: 'desktop',
    online: true,
    connectionCount: 1,
    hasActiveSession: true,
    lastSeenAt: '2026-08-03T00:00:00Z',
    createdAt: '2026-08-01T00:00:00Z',
    ...overrides,
  };
}

function profile(id: string, name: string): Profile {
  return {
    id,
    name,
    order: 0,
    layoutType: 'Grid',
    isVirtual: false,
    layout: { rows: 3, columns: 5, rowsLocked: false, columnsLocked: false },
    defaultRows: 3,
    defaultColumns: 5,
    defaultBackground: null,
    defaultSpacing: null,
    defaultBorderRadius: null,
  };
}

function integration(id: string, name: string, overrides: Partial<Integration> = {}): Integration {
  return {
    id,
    name,
    version: '1.0.0',
    isInternal: false,
    enabled: true,
    actionCount: 0,
    variableCount: 0,
    supportsConfigFlow: false,
    allowsMultipleConfigurations: false,
    requiresConfiguration: false,
    configuredEntryCount: 0,
    hasIcon: false,
    iconVersion: null,
    issueCount: 0,
    issueSeverity: null,
    isInitialized: true,
    variablesDependOnConfiguration: false,
    providedCapabilities: [],
    ...overrides,
  };
}

const CLOCK = { id: 'app.macro-deck.screensavers::clock', providerId: 'app.macro-deck.screensavers', name: { literal: 'Clock' }, hasConfiguration: true, interactive: false, isBuiltIn: true };

describe('DevicesPageComponent', () => {
  let fixture: ComponentFixture<DevicesPageComponent>;
  let deviceServiceSpy: jasmine.SpyObj<DeviceService>;
  let authServiceSpy: jasmine.SpyObj<AuthService>;
  let devicesSignal: WritableSignal<Device[]>;
  let loadErrorSignal: WritableSignal<string | null>;
  let integrationsSignal: WritableSignal<Integration[]>;
  let integrationsLoadedSignal: WritableSignal<boolean>;

  function configure(
    devices: Device[],
    thisDeviceId: string | null = null,
    liveDeviceId: string | null = null,
    profiles: Profile[] = [],
  ): void {
    deviceServiceSpy = jasmine.createSpyObj<DeviceService>(
      'DeviceService', ['load', 'rename', 'logout', 'remove', 'setStartupProfile', 'openProfile', 'setScreenSaver', 'showScreenSaver', 'setSettingsButtonHidden', 'setPinned']);
    authServiceSpy = jasmine.createSpyObj<AuthService>('AuthService', ['logout']);
    devicesSignal = signal<Device[]>(devices);
    loadErrorSignal = signal<string | null>(null);
    integrationsSignal = signal<Integration[]>([]);
    integrationsLoadedSignal = signal(true);
    Object.defineProperty(deviceServiceSpy, 'devices', { value: devicesSignal });
    Object.defineProperty(deviceServiceSpy, 'isLoading', { value: signal(false) });
    Object.defineProperty(deviceServiceSpy, 'loadError', { value: loadErrorSignal });
    deviceServiceSpy.load.and.resolveTo();
    deviceServiceSpy.rename.and.resolveTo(null);
    deviceServiceSpy.logout.and.resolveTo(true);
    deviceServiceSpy.remove.and.resolveTo({ success: true });
    deviceServiceSpy.setStartupProfile.and.resolveTo({ success: true });
    deviceServiceSpy.openProfile.and.resolveTo({ success: true });
    deviceServiceSpy.setScreenSaver.and.resolveTo({ success: true });
    deviceServiceSpy.showScreenSaver.and.resolveTo({ success: true });
    deviceServiceSpy.setSettingsButtonHidden.and.resolveTo({ success: true });
    deviceServiceSpy.setPinned.and.resolveTo({ success: true });

    TestBed.configureTestingModule({
      imports: [DevicesPageComponent],
      providers: [
        provideZonelessChangeDetection(),
        provideRouter([{ path: 'integrations/:integrationId', children: [] }]),
        ...provideLocalizationTesting(),
        {
          provide: IntegrationService,
          useValue: {
            integrations: integrationsSignal,
            loaded: integrationsLoadedSignal,
            loadIntegrations: () => Promise.resolve(),
          },
        },
        { provide: DeviceService, useValue: deviceServiceSpy },
        { provide: DeviceIdentityService, useValue: { deviceId: thisDeviceId } },
        { provide: AuthService, useValue: authServiceSpy },
        { provide: ProfileService, useValue: { sortedProfiles: () => profiles } },
        {
          provide: ScreenSaverService,
          useValue: {
            load: () => Promise.resolve(),
            screenSavers: signal([CLOCK]),
            find: (id: string | null | undefined) => (id === CLOCK.id ? CLOCK : undefined),
          },
        },
      ],
    });
    Object.defineProperty(authServiceSpy, 'currentDeviceId', { value: signal(liveDeviceId) });
    authServiceSpy.logout.and.resolveTo();
  }

  async function create(): Promise<ComponentFixture<DevicesPageComponent>> {
    const f = TestBed.createComponent(DevicesPageComponent);
    f.detectChanges();
    await f.whenStable();
    f.detectChanges();
    return f;
  }

  beforeEach(() => {
    localStorage.removeItem(DEVICES_SORT_KEY);
    localStorage.removeItem(DEVICES_FILTER_KEY);
  });
  afterEach(() => {
    localStorage.removeItem(DEVICES_SORT_KEY);
    localStorage.removeItem(DEVICES_FILTER_KEY);
  });

  function names(): string[] {
    return Array.from(fixture.nativeElement.querySelectorAll('.devices-name'))
      .map(el => (el as HTMLElement).textContent ?? '');
  }

  it('loads devices on init', async () => {
    configure([]);
    fixture = await create();

    expect(deviceServiceSpy.load).toHaveBeenCalled();
  });

  it('shows the empty state when there are no devices', async () => {
    configure([]);
    fixture = await create();

    expect(fixture.nativeElement.querySelector('.devices-empty')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('.devices-row')).toBeNull();
  });

  it('shows the load error banner when present', async () => {
    configure([]);
    loadErrorSignal.set('Failed to load devices');
    fixture = await create();

    expect(fixture.nativeElement.querySelector('.devices-error')).toBeTruthy();
  });

  it('renders one row per device with its name and type badge', async () => {
    configure([
      device('d1', { name: 'Alice iPhone', clientType: 'web-client' }),
      device('d2', { name: 'Kiosk', clientType: 'admin-ui' }),
    ]);
    fixture = await create();

    const rows = fixture.nativeElement.querySelectorAll('.devices-row');
    expect(rows.length).toBe(2);
    const text = fixture.nativeElement.textContent as string;
    expect(text).toContain('Alice iPhone');
    expect(text).toContain('Web Client');
    expect(text).toContain('Kiosk');
    expect(text).toContain('Admin UI');
  });

  it('renders the secondary line with browser, platform and last-seen', async () => {
    configure([device('d1', { browser: 'Chrome 141', platform: 'Windows' })]);
    fixture = await create();

    const secondary = fixture.nativeElement.querySelector('.devices-secondary')?.textContent as string;
    expect(secondary).toContain('Chrome 141');
    expect(secondary).toContain('Windows');
    expect(secondary).toContain('last seen');
  });

  it('marks the current device with a "This device" marker without moving it to the top', async () => {
    configure([device('d1', { name: 'Other' }), device('d2', { name: 'Mine', online: false })], 'd2');
    fixture = await create();

    expect(fixture.nativeElement.querySelector('.devices-row[data-device-id="d2"] .devices-this-marker')).toBeTruthy();
    expect(names()).toEqual(['Other', 'Mine']);
  });

  describe('sorting and pinning', () => {
    function mixedDevices(): Device[] {
      return [
        device('b', { name: 'Bravo', online: false, lastSeenAt: '2026-08-10T00:00:00Z' }),
        device('a', { name: 'alpha', online: false, lastSeenAt: '2026-08-20T00:00:00Z' }),
        device('c', { name: 'Charlie', online: true, lastSeenAt: '2026-08-01T00:00:00Z' }),
        device('d', { name: 'Delta', online: false, lastSeenAt: 'not a date' }),
      ];
    }

    async function sortBy(mode: string): Promise<void> {
      fixture.componentInstance.setSortMode(mode);
      fixture.detectChanges();
      await fixture.whenStable();
    }

    it('lists online devices first, then the most recently seen, by default', async () => {
      configure(mixedDevices());
      fixture = await create();

      expect(fixture.componentInstance.sortMode()).toBe('online');
      expect(names()).toEqual(['Charlie', 'alpha', 'Bravo', 'Delta']);
    });

    it('orders by every offered option', async () => {
      configure(mixedDevices());
      fixture = await create();

      const expected: Record<string, string[]> = {
        offline: ['alpha', 'Bravo', 'Delta', 'Charlie'],
        'name-asc': ['alpha', 'Bravo', 'Charlie', 'Delta'],
        'name-desc': ['Delta', 'Charlie', 'Bravo', 'alpha'],
        'active-newest': ['Charlie', 'alpha', 'Bravo', 'Delta'],
        'active-oldest': ['Bravo', 'alpha', 'Charlie', 'Delta'],
        online: ['Charlie', 'alpha', 'Bravo', 'Delta'],
        class: ['alpha', 'Bravo', 'Charlie', 'Delta'],
        type: ['alpha', 'Bravo', 'Charlie', 'Delta'],
      };
      expect(fixture.componentInstance.sortOptions().map(option => option.value).sort())
        .toEqual(Object.keys(expected).sort());
      for (const [mode, order] of Object.entries(expected)) {
        await sortBy(mode);
        expect(names()).withContext(mode).toEqual(order);
      }
    });

    it('groups by device class and by device type, alphabetically within each group', async () => {
      configure([
        device('t', { name: 'Tablet B', formFactor: 'tablet', clientType: 'native' }),
        device('d', { name: 'Desk', formFactor: 'desktop', clientType: 'admin-ui' }),
        device('p2', { name: 'Phone B', formFactor: 'phone', clientType: 'provider', providerId: 'x' }),
        device('p1', { name: 'Phone A', formFactor: 'phone', clientType: 'web-client' }),
        device('u', { name: 'Unknown', formFactor: 'unknown', clientType: 'unknown' }),
      ]);
      fixture = await create();

      await sortBy('class');
      expect(names()).toEqual(['Phone A', 'Phone B', 'Tablet B', 'Desk', 'Unknown']);
      await sortBy('type');
      expect(names()).toEqual(['Tablet B', 'Phone A', 'Desk', 'Phone B', 'Unknown']);
    });

    it('remembers the chosen order for the next visit and ignores an unknown stored value', async () => {
      configure(mixedDevices());
      fixture = await create();
      await sortBy('name-desc');
      fixture.destroy();

      fixture = await create();
      expect(fixture.componentInstance.sortMode()).toBe('name-desc');
      expect(names()[0]).toBe('Delta');
      fixture.destroy();

      localStorage.setItem(DEVICES_SORT_KEY, 'by-colour');
      fixture = await create();
      expect(fixture.componentInstance.sortMode()).toBe('online');
    });

    it('keeps pinned devices on top under every order, sorted among themselves', async () => {
      configure([
        ...mixedDevices(),
        device('p1', { name: 'Zulu', online: false, pinned: true, lastSeenAt: '2026-07-01T00:00:00Z' }),
        device('p2', { name: 'Yankee', online: true, pinned: true }),
      ]);
      fixture = await create();

      for (const mode of ['online', 'offline', 'name-asc', 'name-desc', 'active-newest', 'active-oldest', 'class', 'type']) {
        await sortBy(mode);
        expect(names().slice(0, 2).sort()).withContext(mode).toEqual(['Yankee', 'Zulu']);
      }
      await sortBy('name-asc');
      expect(names().slice(0, 2)).toEqual(['Yankee', 'Zulu']);
      await sortBy('name-desc');
      expect(names().slice(0, 2)).toEqual(['Zulu', 'Yankee']);
      expect(fixture.nativeElement.querySelectorAll('.devices-pinned-marker').length).toBe(2);
    });

    it('pins and unpins a device from its menu', async () => {
      configure([device('d1'), device('d2', { pinned: true })]);
      fixture = await create();

      for (const [id, pinned, label] of [['d1', true, 'Pin to top'], ['d2', false, 'Unpin']] as const) {
        fixture.componentInstance.setMenuOpen(id, true);
        fixture.detectChanges();
        await fixture.whenStable();
        const item = fixture.nativeElement.querySelector('.devices-menu-pin') as HTMLButtonElement;
        expect(item.textContent).toContain(label);
        item.click();
        await fixture.whenStable();
        expect(deviceServiceSpy.setPinned).toHaveBeenCalledWith(id, pinned);
      }
    });

    it('toasts a localized failure when the pin cannot be changed', async () => {
      configure([device('d1')]);
      deviceServiceSpy.setPinned.and.rejectWith(new Error('offline'));
      fixture = await create();
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');

      await fixture.componentInstance.togglePinned(fixture.componentInstance.devices()[0]);

      expect(toastSpy).toHaveBeenCalledOnceWith('Could not change the pin', { variant: 'error' });
    });

    it('leaves pinned devices out of Select all, while they can still be ticked one by one', async () => {
      configure([device('d1'), device('pinned', { pinned: true })]);
      fixture = await create();
      const page = fixture.componentInstance;

      page.startSelecting();
      page.selectAll();
      expect([...page.selectedIds()]).toEqual(['d1']);

      page.setSelected(page.devices().find(d => d.id === 'pinned')!, true);
      expect([...page.selectedIds()].sort()).toEqual(['d1', 'pinned']);
    });
  });

  it("prefers AuthService's live device id over DeviceIdentityService's stored id for This device", async () => {
    configure([device('d1'), device('d2')], 'd1', 'd2');
    fixture = await create();

    expect(fixture.componentInstance.isThisDevice(device('d1'))).toBeFalse();
    expect(fixture.componentInstance.isThisDevice(device('d2'))).toBeTrue();
  });

  it('falls back to the stored device id when there is no live value yet', async () => {
    configure([device('d1')], 'd1', null);
    fixture = await create();

    expect(fixture.componentInstance.isThisDevice(fixture.componentInstance.devices()[0])).toBeTrue();
  });

  describe('session state (issue #250)', () => {
    it('shows an offline device with no active session as "Signed out"', async () => {
      configure([device('d1', { online: false, hasActiveSession: false, connectionCount: 0 })]);
      fixture = await create();

      expect(fixture.nativeElement.querySelector('.devices-signedout-marker')?.textContent).toContain('Signed out');
      const dot = fixture.nativeElement.querySelector('.devices-online-dot') as HTMLElement;
      expect(dot.title).toBe('Signed out');
    });

    it('shows a plain offline device (still holding a session) without a "Signed out" marker', async () => {
      configure([device('d1', { online: false, hasActiveSession: true, connectionCount: 0 })]);
      fixture = await create();

      expect(fixture.nativeElement.querySelector('.devices-signedout-marker')).toBeNull();
      const dot = fixture.nativeElement.querySelector('.devices-online-dot') as HTMLElement;
      expect(dot.title).toBe('Offline');
    });

    it('includes the connection count in the online indicator once more than one tab is connected', async () => {
      configure([device('d1', { online: true, connectionCount: 3 })]);
      fixture = await create();

      const dot = fixture.nativeElement.querySelector('.devices-online-dot') as HTMLElement;
      expect(dot.title).toBe('Online · 3 connections');
    });

    it('keeps the plain "Online" title for a single connection', async () => {
      configure([device('d1', { online: true, connectionCount: 1 })]);
      fixture = await create();

      const dot = fixture.nativeElement.querySelector('.devices-online-dot') as HTMLElement;
      expect(dot.title).toBe('Online');
    });
  });

  describe('provider-registered devices', () => {
    const providedDevice = (overrides: Partial<Device> = {}): Device => device('d1', {
      name: 'Hardware Deck',
      clientType: 'provider',
      providerId: 'com.example.deck',
      providerName: 'Example Deck Plugin',
      providerDeviceId: 'SERIAL-1',
      hasActiveSession: false,
      ...overrides,
    });

    it('links the providing integration by name and icon', async () => {
      configure([providedDevice()]);
      integrationsSignal.set([
        integration('com.example.deck', 'Example Deck Plugin', { hasIcon: true, iconVersion: 'v2' }),
      ]);
      fixture = await create();

      const link = fixture.nativeElement.querySelector('a.devices-provider-link') as HTMLAnchorElement;
      expect(link).toBeTruthy();
      expect(link.getAttribute('href')).toBe('/integrations/com.example.deck');
      expect(link.textContent).toContain('Provided by Example Deck Plugin');
      expect((link.querySelector('img.devices-provider-icon') as HTMLImageElement).getAttribute('src'))
        .toBe(TestBed.inject(ApiService).getIntegrationIconUrl('com.example.deck', 'v2'));
      expect(fixture.nativeElement.textContent).toContain('Provided device');
    });

    it('shows a deck icon for a provided device of unknown shape, and the form factor icon otherwise', async () => {
      configure([
        providedDevice({ formFactor: 'unknown' }),
        providedDevice({ id: 'd2', name: 'Provided phone', formFactor: 'phone' }),
        device('d3', { name: 'Unknown browser', clientType: 'web-client', formFactor: 'unknown' }),
      ]);
      integrationsSignal.set([integration('com.example.deck', 'Example Deck Plugin')]);
      fixture = await create();

      const icons = Array.from(fixture.nativeElement.querySelectorAll('.devices-icon') as NodeListOf<HTMLElement>);
      const iconOf = (name: string): HTMLElement => icons.find(icon =>
        icon.closest('.devices-row')?.textContent?.includes(name))!;
      expect(iconOf('Hardware Deck').classList).toContain('icon-grid');
      expect(iconOf('Provided phone').classList).toContain('icon-device-phone');
      expect(iconOf('Unknown browser').classList).toContain('icon-monitor-smartphone');
    });

    it('shows the picture the provider gave the device instead of a built-in icon', async () => {
      configure([
        providedDevice({ formFactor: 'deck', iconVersion: 'abc123' }),
        providedDevice({ id: 'd2', name: 'Plain deck', formFactor: 'deck' }),
      ]);
      integrationsSignal.set([integration('com.example.deck', 'Example Deck Plugin')]);
      fixture = await create();

      const rowOf = (name: string): HTMLElement => Array.from(
        fixture.nativeElement.querySelectorAll('.devices-row') as NodeListOf<HTMLElement>,
      ).find(row => row.textContent?.includes(name))!;
      const image = rowOf('Hardware Deck').querySelector('img.devices-icon-image') as HTMLImageElement;
      expect(image.getAttribute('src')).toBe(TestBed.inject(ApiService).getDeviceIconUrl('d1', 'abc123'));
      expect(rowOf('Hardware Deck').querySelector('.devices-icon')).toBeNull();
      expect(rowOf('Plain deck').querySelector('img.devices-icon-image')).toBeNull();
      expect(rowOf('Plain deck').querySelector('.devices-icon')!.classList).toContain('icon-grid');
    });

    it('shows the generic integration icon when the provider has none of its own', async () => {
      configure([providedDevice()]);
      integrationsSignal.set([integration('com.example.deck', 'Example Deck Plugin')]);
      fixture = await create();

      const link = fixture.nativeElement.querySelector('a.devices-provider-link') as HTMLAnchorElement;
      expect(link.querySelector('img')).toBeNull();
      expect(link.querySelector('.icon-puzzle')).toBeTruthy();
    });

    it('opens the integration page when the provider link is followed', async () => {
      configure([providedDevice()]);
      integrationsSignal.set([integration('com.example.deck', 'Example Deck Plugin')]);
      fixture = await create();

      (fixture.nativeElement.querySelector('a.devices-provider-link') as HTMLAnchorElement).click();
      await fixture.whenStable();

      expect(TestBed.inject(Router).url).toBe('/integrations/com.example.deck');
    });

    it('says the provider is no longer installed instead of linking to it', async () => {
      configure([providedDevice({ providerName: null })]);
      integrationsSignal.set([integration('com.example.other', 'Other Plugin')]);
      fixture = await create();

      expect(fixture.nativeElement.querySelector('a.devices-provider-link')).toBeNull();
      const missing = fixture.nativeElement.querySelector('.devices-provider-missing') as HTMLElement;
      expect(missing.textContent).toContain('Provided by com.example.deck (no longer installed)');
    });

    it('makes no claim about the provider before the integrations have loaded', async () => {
      configure([providedDevice()]);
      integrationsLoadedSignal.set(false);
      fixture = await create();

      expect(fixture.nativeElement.querySelector('a.devices-provider-link')).toBeNull();
      expect(fixture.nativeElement.querySelector('.devices-provider-missing')).toBeNull();
      expect(fixture.nativeElement.textContent).toContain('Provided by Example Deck Plugin');
    });

    it('stops linking once the provider is uninstalled while the list is open', async () => {
      configure([providedDevice()]);
      integrationsSignal.set([integration('com.example.deck', 'Example Deck Plugin')]);
      fixture = await create();
      expect(fixture.nativeElement.querySelector('a.devices-provider-link')).toBeTruthy();

      integrationsSignal.set([]);
      fixture.detectChanges();
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('a.devices-provider-link')).toBeNull();
      expect(fixture.nativeElement.querySelector('.devices-provider-missing')).toBeTruthy();
    });

    it('shows no provider line for a client device', async () => {
      configure([device('d1')]);
      fixture = await create();

      expect(fixture.nativeElement.querySelector('.devices-provider-line')).toBeNull();
    });

    it('offers no Log out action, because the device never signed in', async () => {
      configure([
        device('d1', { clientType: 'provider', providerId: 'com.example.deck', hasActiveSession: false }),
      ]);
      fixture = await create();

      fixture.componentInstance.setMenuOpen('d1', true);
      fixture.detectChanges();
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelectorAll('.devices-menu-logout').length).toBe(0);
      expect(fixture.nativeElement.querySelectorAll('.devices-menu-remove').length).toBe(1);
    });
  });

  it('disables the Log out menu item only for the current device', async () => {
    configure([device('d1'), device('d2')], 'd1');
    fixture = await create();

    const logoutDisabledFor = async (deviceId: string): Promise<boolean> => {
      fixture.componentInstance.setMenuOpen(deviceId, true);
      fixture.detectChanges();
      await fixture.whenStable();

      const buttons = Array.from(fixture.nativeElement.querySelectorAll('.devices-menu-logout')) as
        HTMLButtonElement[];
      expect(buttons.length).toBe(1);

      return buttons[0].disabled;
    };

    expect(await logoutDisabledFor('d1')).toBeTrue();
    expect(await logoutDisabledFor('d2')).toBeFalse();
  });

  describe('rename', () => {
    it('opens the rename modal pre-filled with the current name and saves through the service', async () => {
      configure([device('d1', { name: 'Old name' })]);
      fixture = await create();

      fixture.componentInstance.startRename(fixture.componentInstance.devices()[0]);
      expect(fixture.componentInstance.renameValue()).toBe('Old name');

      fixture.componentInstance.renameValue.set('New name');
      await fixture.componentInstance.commitRename();

      expect(deviceServiceSpy.rename).toHaveBeenCalledWith('d1', 'New name');
      expect(fixture.componentInstance.renamingDevice()).toBeNull();
    });

    it('does not submit an empty (whitespace-only) name', async () => {
      configure([device('d1')]);
      fixture = await create();

      fixture.componentInstance.startRename(fixture.componentInstance.devices()[0]);
      fixture.componentInstance.renameValue.set('   ');
      await fixture.componentInstance.commitRename();

      expect(deviceServiceSpy.rename).not.toHaveBeenCalled();
    });

    it('closes the row menu, so it does not linger behind the rename modal', async () => {
      configure([device('d1')]);
      fixture = await create();
      const component = fixture.componentInstance;

      component.setMenuOpen('d1', true);
      expect(component.openMenuDeviceId()).toBe('d1');

      component.startRename(component.devices()[0]);

      expect(component.openMenuDeviceId()).toBeNull();
    });
  });

  describe('logout', () => {
    it('requires confirmation before logging a device out', async () => {
      configure([device('d1')]);
      fixture = await create();

      fixture.componentInstance.requestLogout(fixture.componentInstance.devices()[0]);
      expect(fixture.componentInstance.logoutCandidate()).not.toBeNull();
      expect(deviceServiceSpy.logout).not.toHaveBeenCalled();

      await fixture.componentInstance.confirmLogout();

      expect(deviceServiceSpy.logout).toHaveBeenCalledWith('d1');
      expect(fixture.componentInstance.logoutCandidate()).toBeNull();
    });

    it('refuses to request a logout for the current device', async () => {
      configure([device('d1')], 'd1');
      fixture = await create();

      fixture.componentInstance.requestLogout(fixture.componentInstance.devices()[0]);

      expect(fixture.componentInstance.logoutCandidate()).toBeNull();
    });
  });

  describe('remove', () => {
    it('opens the rendered Remove device confirmation and cancel leaves the service untouched', async () => {
      configure([device('d1')]);
      fixture = await create();

      fixture.componentInstance.setMenuOpen('d1', true);
      fixture.detectChanges();
      await fixture.whenStable();
      const removeButton = Array.from(fixture.nativeElement.querySelectorAll('button'))
        .find(button => (button as HTMLElement).textContent?.includes('Remove device')) as HTMLButtonElement;
      expect(removeButton).toBeDefined();

      removeButton.click();
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      expect(deviceServiceSpy.remove).not.toHaveBeenCalled();
      const modal = fixture.nativeElement.querySelector('shared-confirmation-modal') as HTMLElement;
      expect(modal).toBeTruthy();
      const cancelButton = Array.from(modal.querySelectorAll('button'))
        .find(button => (button as HTMLElement).textContent?.trim() === 'Cancel') as HTMLButtonElement;
      expect(cancelButton).toBeDefined();

      cancelButton.click();
      fixture.detectChanges();
      await new Promise(resolve => setTimeout(resolve, 160));
      fixture.detectChanges();

      expect(deviceServiceSpy.remove).not.toHaveBeenCalled();
      expect(fixture.componentInstance.removeCandidate()).toBeNull();
    });

    it('connects the rendered confirmation to the removal service', async () => {
      configure([device('d1')]);
      fixture = await create();

      fixture.componentInstance.setMenuOpen('d1', true);
      fixture.detectChanges();
      await fixture.whenStable();
      const removeButton = Array.from(fixture.nativeElement.querySelectorAll('button'))
        .find(button => (button as HTMLElement).textContent?.includes('Remove device')) as HTMLButtonElement;
      removeButton.click();
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      const modal = fixture.nativeElement.querySelector('shared-confirmation-modal') as HTMLElement;
      const confirmButton = Array.from(modal.querySelectorAll('button'))
        .find(button => (button as HTMLElement).textContent?.trim() === 'Remove device') as HTMLButtonElement;
      expect(confirmButton).toBeDefined();
      confirmButton.click();
      fixture.detectChanges();
      await new Promise(resolve => setTimeout(resolve, 160));
      fixture.detectChanges();

      expect(deviceServiceSpy.remove).toHaveBeenCalledWith('d1');
    });

    it('requires confirmation and canceling does not call the service', async () => {
      configure([device('d1')]);
      fixture = await create();

      fixture.componentInstance.requestRemove(fixture.componentInstance.devices()[0]);
      fixture.componentInstance.cancelRemove();

      expect(deviceServiceSpy.remove).not.toHaveBeenCalled();
      expect(fixture.componentInstance.removeCandidate()).toBeNull();
    });

    it('keeps Remove enabled for both the current and another device', async () => {
      configure([device('d1'), device('d2')], 'd1');
      fixture = await create();

      const removeDisabledFor = async (deviceId: string): Promise<boolean> => {
        fixture.componentInstance.setMenuOpen(deviceId, true);
        fixture.detectChanges();
        await fixture.whenStable();
        const button = fixture.nativeElement.querySelector('.devices-menu-item:last-child') as HTMLButtonElement;
        return button.disabled;
      };

      expect(await removeDisabledFor('d1')).toBeFalse();
      expect(await removeDisabledFor('d2')).toBeFalse();
    });

    it('removes another device without logging out the current device', async () => {
      configure([device('d1'), device('d2')], 'd1');
      fixture = await create();

      fixture.componentInstance.requestRemove(fixture.componentInstance.devices().find(d => d.id === 'd2')!);
      await fixture.componentInstance.confirmRemove();

      expect(deviceServiceSpy.remove).toHaveBeenCalledWith('d2');
      expect(authServiceSpy.logout).not.toHaveBeenCalled();
      expect(fixture.componentInstance.removeCandidate()).toBeNull();
    });

    it('removes the current device and logs out after removal succeeds', async () => {
      configure([device('d1')], 'd1');
      fixture = await create();

      fixture.componentInstance.requestRemove(fixture.componentInstance.devices()[0]);
      await fixture.componentInstance.confirmRemove();

      expect(deviceServiceSpy.remove).toHaveBeenCalledWith('d1');
      expect(authServiceSpy.logout).toHaveBeenCalled();
      expect(fixture.componentInstance.removeCandidate()).toBeNull();
    });

    it('shows the host failure and keeps the confirmation open', async () => {
      configure([device('d1')]);
      deviceServiceSpy.remove.and.resolveTo({
        success: false,
        error: { code: 'NotFound', message: 'Could not remove the device' },
      });
      fixture = await create();
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');

      fixture.componentInstance.requestRemove(fixture.componentInstance.devices()[0]);
      await fixture.componentInstance.confirmRemove();

      expect(toastSpy).toHaveBeenCalledWith('Could not remove the device', { variant: 'error' });
      expect(fixture.componentInstance.removeCandidate()).not.toBeNull();
      expect(authServiceSpy.logout).not.toHaveBeenCalled();
    });

    it('shows the localized failure and keeps the confirmation open when removal rejects', async () => {
      configure([device('d1')]);
      deviceServiceSpy.remove.and.rejectWith(new Error('offline'));
      fixture = await create();
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');

      fixture.componentInstance.requestRemove(fixture.componentInstance.devices()[0]);
      await fixture.componentInstance.confirmRemove();

      expect(toastSpy).toHaveBeenCalledWith('Could not remove the device', { variant: 'error' });
      expect(fixture.componentInstance.removeCandidate()).not.toBeNull();
      expect(authServiceSpy.logout).not.toHaveBeenCalled();
    });
  });

  describe('startup profile (issue #251)', () => {
    it('shows "Default" for a device with no startup-profile assignment', async () => {
      configure([device('d1')]);
      fixture = await create();

      const text = fixture.nativeElement.querySelector('.devices-startup-line')?.textContent as string;
      expect(text).toContain('Default');
      expect(fixture.nativeElement.querySelector('.devices-startup-warning')).toBeNull();
    });

    it('shows the profile name when startupProfileName is set', async () => {
      configure([device('d1', { startupProfileId: 'p1', startupProfileName: 'Streaming' })]);
      fixture = await create();

      const text = fixture.nativeElement.querySelector('.devices-startup-line')?.textContent as string;
      expect(text).toContain('Streaming');
      expect(fixture.nativeElement.querySelector('.devices-startup-warning')).toBeNull();
    });

    it('shows a warning when startupProfileId is set but startupProfileName is absent', async () => {
      configure([device('d1', { startupProfileId: 'p1' })]);
      fixture = await create();

      const warning = fixture.nativeElement.querySelector('.devices-startup-warning');
      expect(warning).toBeTruthy();
      expect(warning?.textContent).toContain('Unavailable');
    });

    it('disables "Open profile on device" for an offline device', async () => {
      configure([device('d1', { online: false })]);
      fixture = await create();

      fixture.componentInstance.setMenuOpen('d1', true);
      fixture.detectChanges();
      await fixture.whenStable();

      const openButton = fixture.nativeElement.querySelector('.devices-menu-open') as HTMLButtonElement;
      expect(openButton.disabled).toBeTrue();
    });

    it('leaves "Open profile on device" enabled for an online device', async () => {
      configure([device('d1', { online: true })]);
      fixture = await create();

      fixture.componentInstance.setMenuOpen('d1', true);
      fixture.detectChanges();
      await fixture.whenStable();

      const openButton = fixture.nativeElement.querySelector('.devices-menu-open') as HTMLButtonElement;
      expect(openButton.disabled).toBeFalse();
    });

    it('commits the Default option by calling setStartupProfile with null', async () => {
      configure(
        [device('d1', { startupProfileId: 'p1', startupProfileName: 'Streaming' })],
        null, null, [profile('p1', 'Streaming')]);
      fixture = await create();

      fixture.componentInstance.startStartupProfile(fixture.componentInstance.devices()[0]);
      fixture.componentInstance.startupProfileDraft.set('');
      await fixture.componentInstance.commitStartupProfile();

      expect(deviceServiceSpy.setStartupProfile).toHaveBeenCalledWith('d1', null);
    });

    it('commits a picked profile by calling setStartupProfile with its id', async () => {
      configure([device('d1')], null, null, [profile('p1', 'Streaming')]);
      fixture = await create();

      fixture.componentInstance.startStartupProfile(fixture.componentInstance.devices()[0]);
      fixture.componentInstance.startupProfileDraft.set('p1');
      await fixture.componentInstance.commitStartupProfile();

      expect(deviceServiceSpy.setStartupProfile).toHaveBeenCalledWith('d1', 'p1');
    });

    it('toasts the error message when saving the startup profile fails', async () => {
      configure([device('d1')], null, null, [profile('p1', 'Streaming')]);
      deviceServiceSpy.setStartupProfile.and.resolveTo({
        success: false, error: { code: 'ValidationError', message: 'That profile no longer exists.' },
      });
      fixture = await create();
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');

      fixture.componentInstance.startStartupProfile(fixture.componentInstance.devices()[0]);
      fixture.componentInstance.startupProfileDraft.set('p1');
      await fixture.componentInstance.commitStartupProfile();

      expect(toastSpy).toHaveBeenCalledWith('That profile no longer exists.', { variant: 'error' });
    });

    it('toasts the error message when opening a profile on a device fails', async () => {
      configure([device('d1')], null, null, [profile('p1', 'Streaming')]);
      deviceServiceSpy.openProfile.and.resolveTo({
        success: false, error: { code: 'Offline', message: 'The device is offline.' },
      });
      fixture = await create();
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');

      fixture.componentInstance.startOpenProfile(fixture.componentInstance.devices()[0]);
      fixture.componentInstance.openProfileDraft.set('p1');
      await fixture.componentInstance.commitOpenProfile();

      expect(deviceServiceSpy.openProfile).toHaveBeenCalledWith('d1', 'p1');
      expect(toastSpy).toHaveBeenCalledWith('The device is offline.', { variant: 'error' });
      expect(fixture.componentInstance.openProfileDevice()).toBeNull();
    });
  });

  describe('screensaver', () => {
    it('is offered for a client that renders a deck and not for a provider device', async () => {
      configure([device('d1', { clientType: 'web-client' }), device('d2', { clientType: 'provider', providerId: 'p' })]);
      fixture = await create();

      const component = fixture.componentInstance;
      expect(component.canHaveScreenSaver(component.devices()[0])).toBeTrue();
      expect(component.canHaveScreenSaver(component.devices()[1])).toBeFalse();
      expect(fixture.nativeElement.querySelectorAll('.devices-screensaver-line').length).toBe(1);
    });

    it('reads as off until a device turns it on', async () => {
      configure([device('d1')]);
      fixture = await create();

      const line = fixture.nativeElement.querySelector('.devices-screensaver-line')?.textContent as string;
      expect(line).toContain('Off');
    });

    it('starting it now saves the draft first and then asks the device to show it', async () => {
      configure([device('d1', { online: true })]);
      fixture = await create();
      const component = fixture.componentInstance;

      component.openScreenSaverSettings(component.devices()[0]);
      component.screenSaverEnabledDraft.set(true);
      await component.startScreenSaverNow();

      expect(deviceServiceSpy.setScreenSaver).toHaveBeenCalledTimes(1);
      expect(deviceServiceSpy.showScreenSaver).toHaveBeenCalledWith('d1');
      expect(component.screenSaverDevice()).not.toBeNull();
    });

    it('opens the configuration of a screensaver that has one in its own dialog', async () => {
      configure([device('d1', { screenSaverEnabled: true, screenSaverId: CLOCK.id })]);
      fixture = await create();
      const component = fixture.componentInstance;

      component.openScreenSaverSettings(component.devices()[0]);
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      const options = fixture.nativeElement.querySelector('.screensaver-picker-options');
      expect(options).not.toBeNull();
      expect(fixture.nativeElement.querySelector('.screensaver-picker-configuration')).toBeNull();

      (options as HTMLElement).click();
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('.screensaver-picker-configuration')).not.toBeNull();
    });

    it('saves what was picked through the device service', async () => {
      configure([device('d1', { screenSaverEnabled: true, screenSaverIdleSeconds: 120 })]);
      fixture = await create();
      const component = fixture.componentInstance;

      component.openScreenSaverSettings(component.devices()[0]);
      expect(component.screenSaverIdleDraft()).toBe('120');
      component.screenSaverIdDraft.set(CLOCK.id);
      component.screenSaverConfigurationDraft.set('{"showSeconds":true}');
      await component.commitScreenSaver();

      expect(deviceServiceSpy.setScreenSaver).toHaveBeenCalledWith('d1', {
        enabled: true,
        idleSeconds: 120,
        screenSaverId: CLOCK.id,
        configuration: '{"showSeconds":true}',
      });
    });
  });

  describe('settings button', () => {
    async function openMenu(deviceId: string): Promise<HTMLButtonElement | null> {
      fixture.componentInstance.setMenuOpen(deviceId, true);
      fixture.detectChanges();
      await fixture.whenStable();
      return fixture.nativeElement.querySelector('.devices-menu-settings-button');
    }

    it('is offered only for a browser deck', async () => {
      configure([
        device('web', { clientType: 'web-client' }),
        device('native', { clientType: 'native' }),
        device('admin', { clientType: 'admin-ui' }),
        device('provided', { clientType: 'provider', providerId: 'p' }),
      ]);
      fixture = await create();

      expect(await openMenu('web')).not.toBeNull();
      expect(await openMenu('native')).toBeNull();
      expect(await openMenu('admin')).toBeNull();
      expect(await openMenu('provided')).toBeNull();
    });

    it('hides a shown button straight from the menu', async () => {
      configure([device('d1')]);
      fixture = await create();

      const item = await openMenu('d1');
      expect(item?.textContent).toContain('Hide settings button');
      item!.click();
      await fixture.whenStable();

      expect(deviceServiceSpy.setSettingsButtonHidden).toHaveBeenCalledOnceWith('d1', true);
      expect(fixture.componentInstance.openMenuDeviceId()).toBeNull();
    });

    it('shows a hidden button again and says on the row that it is hidden', async () => {
      configure([device('d1', { settingsButtonHidden: true })]);
      fixture = await create();

      const line = fixture.nativeElement.querySelector('.devices-settings-button-line')?.textContent as string;
      expect(line).toContain('Settings button hidden: swipe in from the left edge');

      const item = await openMenu('d1');
      expect(item?.textContent).toContain('Show settings button');
      item!.click();
      await fixture.whenStable();

      expect(deviceServiceSpy.setSettingsButtonHidden).toHaveBeenCalledOnceWith('d1', false);
    });

    it('says nothing on the row while the button is shown', async () => {
      configure([device('d1')]);
      fixture = await create();

      expect(fixture.nativeElement.querySelector('.devices-settings-button-line')).toBeNull();
    });

    it('toasts its own localized failure instead of the host message', async () => {
      configure([device('d1')]);
      deviceServiceSpy.setSettingsButtonHidden.and.resolveTo({
        success: false,
        error: { code: 'NotFound', message: 'Device not found.' },
      });
      fixture = await create();
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');

      await fixture.componentInstance.toggleSettingsButton(fixture.componentInstance.devices()[0]);

      expect(toastSpy).toHaveBeenCalledOnceWith('Could not change the settings button', { variant: 'error' });
    });

    it('toasts the localized failure when the request itself fails', async () => {
      configure([device('d1')]);
      deviceServiceSpy.setSettingsButtonHidden.and.rejectWith(new Error('offline'));
      fixture = await create();
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');

      await fixture.componentInstance.toggleSettingsButton(fixture.componentInstance.devices()[0]);

      expect(toastSpy).toHaveBeenCalledOnceWith('Could not change the settings button', { variant: 'error' });
    });
  });

  describe('filters', () => {
    function fleet(): Device[] {
      return [
        device('n', { name: 'Native deck', clientType: 'native' }),
        device('w', { name: 'Browser deck', clientType: 'web-client' }),
        device('a', { name: 'Admin', clientType: 'admin-ui' }),
        device('s', { name: 'Stream Deck', clientType: 'provider', providerId: 'elgato' }),
        device('l', { name: 'Loupedeck', clientType: 'provider', providerId: 'loupe' }),
      ];
    }

    async function settle(): Promise<void> {
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    }

    function shown(): string[] {
      return fixture.componentInstance.devices().map(d => d.id).sort();
    }

    function configureFleet(): void {
      configure(fleet());
      integrationsSignal.set([integration('elgato', 'Elgato'), integration('loupe', 'Loupedeck')]);
    }

    it('offers the client types and every provider that brings devices', async () => {
      configureFleet();
      fixture = await create();
      fixture.componentInstance.filterMenuOpen.set(true);
      await settle();

      const options = Array.from(document.querySelectorAll('.devices-filter-option'))
        .map(option => (option as HTMLElement).textContent?.trim());
      expect(options).toEqual(['Companion App', 'Web Client', 'Admin UI', 'Elgato', 'Loupedeck']);

      (document.querySelector('.devices-filter-option[data-token="provider:loupe"] input') as HTMLInputElement).click();
      await settle();
      expect(shown()).toEqual(['l']);
      expect(fixture.nativeElement.querySelector('.devices-filter .filter-value').textContent.trim()).toBe('Loupedeck');
    });

    it('shows only the checked types and providers, any of them matching', async () => {
      configureFleet();
      fixture = await create();
      const page = fixture.componentInstance;

      page.toggleFilter('type:web-client');
      expect(shown()).toEqual(['w']);
      page.toggleFilter('provider:elgato');
      await settle();

      expect(shown()).toEqual(['s', 'w']);
      expect(page.activeFilterCount()).toBe(2);
      expect(fixture.nativeElement.querySelector('.devices-subtitle').textContent).toContain('2 of 5 devices');
      expect(fixture.nativeElement.querySelector('.devices-filter .filter-value').textContent.trim()).toBe('2 selected');

      (fixture.nativeElement.querySelector('.devices-filter-clear button') as HTMLButtonElement).click();
      await settle();
      expect(shown().length).toBe(5);
      expect(fixture.nativeElement.querySelector('.devices-filter-clear')).toBeNull();
    });

    it('remembers the filters for the next visit', async () => {
      configureFleet();
      fixture = await create();
      fixture.componentInstance.toggleFilter('provider:loupe');
      fixture.destroy();

      fixture = await create();
      expect(shown()).toEqual(['l']);
    });

    it('ignores a remembered provider that has no devices any more, and Clear forgets it too', async () => {
      localStorage.setItem(DEVICES_FILTER_KEY, JSON.stringify(['provider:gone']));
      configureFleet();
      fixture = await create();
      const page = fixture.componentInstance;

      expect(shown().length).toBe(5);
      expect(page.activeFilterCount()).toBe(0);
      expect(fixture.nativeElement.querySelector('.devices-subtitle').textContent).toContain('5 devices');
      expect(fixture.nativeElement.querySelector('.devices-filter .filter-value')).toBeNull();
      expect(fixture.nativeElement.querySelector('.devices-filter-clear')).toBeNull();

      page.toggleFilter('type:native');
      page.clearFilters();
      expect(JSON.parse(localStorage.getItem(DEVICES_FILTER_KEY)!)).toEqual([]);
    });

    it('says when nothing matches and clears the filters from there', async () => {
      configure([device('n', { clientType: 'native' })]);
      fixture = await create();
      fixture.componentInstance.toggleFilter('type:admin-ui');
      await settle();

      expect(fixture.nativeElement.querySelector('.devices-filter-empty').textContent).toContain('No device matches the filters');
      (fixture.nativeElement.querySelector('.devices-filter-empty-clear button') as HTMLButtonElement).click();
      await settle();
      expect(shown()).toEqual(['n']);
    });

    it('only selects and cleans up visible devices, and drops hidden ones from the selection', async () => {
      configureFleet();
      fixture = await create();
      const page = fixture.componentInstance;

      page.startSelecting();
      page.selectAll();
      expect(page.selectedCount()).toBe(5);
      page.toggleFilter('type:native');
      expect([...page.selectedIds()]).toEqual(['n']);
      page.toggleFilter('type:native');
      expect([...page.selectedIds()]).toEqual(['n']);

      page.toggleFilter('provider:elgato');
      page.applyCleanup(1);
      expect([...page.selectedIds()]).toEqual([]);
      page.selectAll();
      expect([...page.selectedIds()]).toEqual(['s']);
    });
  });

  describe('bulk selection', () => {
    function buttonByText(root: HTMLElement, text: string): HTMLButtonElement | undefined {
      return Array.from(root.querySelectorAll('button'))
        .find(button => (button as HTMLElement).textContent?.trim() === text) as HTMLButtonElement | undefined;
    }

    async function settle(): Promise<void> {
      fixture.detectChanges();
      await fixture.whenStable();
      fixture.detectChanges();
    }

    it('shows a checkbox per device once Select is chosen, and none before', async () => {
      configure([device('d1'), device('d2')]);
      fixture = await create();
      expect(fixture.nativeElement.querySelector('shared-checkbox')).toBeNull();

      buttonByText(fixture.nativeElement, 'Select')!.click();
      await settle();

      expect(fixture.nativeElement.querySelectorAll('.devices-row shared-checkbox').length).toBe(2);
      expect(fixture.nativeElement.querySelector('.devices-selected-count').textContent).toContain('0 devices selected');
    });

    it('selects every device except this one, counts them and deselects them again', async () => {
      configure([device('me'), device('d1', { online: false }), device('d2')], 'me');
      fixture = await create();
      const page = fixture.componentInstance;

      page.startSelecting();
      page.selectAll();
      await settle();

      expect([...page.selectedIds()].sort()).toEqual(['d1', 'd2']);
      expect(fixture.nativeElement.querySelector('.devices-selected-count').textContent).toContain('2 devices selected');
      const ownCheckbox = fixture.nativeElement.querySelector('.devices-row[data-device-id="me"] input[type="checkbox"]') as HTMLInputElement;
      expect(ownCheckbox.disabled).toBeTrue();

      page.deselectAll();
      await settle();
      expect(page.selectedCount()).toBe(0);
    });

    it('toggles a single device through its checkbox', async () => {
      configure([device('d1'), device('d2')]);
      fixture = await create();
      fixture.componentInstance.startSelecting();
      await settle();

      const box = fixture.nativeElement.querySelector('.devices-row[data-device-id="d2"] input[type="checkbox"]') as HTMLInputElement;
      box.click();
      await settle();

      expect([...fixture.componentInstance.selectedIds()]).toEqual(['d2']);
    });

    it('warns in the confirmation when a selected device is connected', async () => {
      configure([device('on', { online: true }), device('off', { online: false })]);
      fixture = await create();
      const page = fixture.componentInstance;
      page.startSelecting();
      page.selectAll();
      await settle();

      buttonByText(fixture.nativeElement, 'Remove selected')!.click();
      await settle();

      const modal = fixture.nativeElement.querySelector('shared-confirmation-modal') as HTMLElement;
      expect(modal.textContent).toContain('2 devices will be permanently removed');
      expect(modal.querySelector('.devices-bulk-warning')?.textContent?.trim()).toBe('1 selected device is connected right now.');
      expect(deviceServiceSpy.remove).not.toHaveBeenCalled();
    });

    it('does not mention connected devices when none of the selected ones is online', async () => {
      configure([device('off', { online: false })]);
      fixture = await create();
      fixture.componentInstance.startSelecting();
      fixture.componentInstance.selectAll();
      await settle();

      buttonByText(fixture.nativeElement, 'Remove selected')!.click();
      await settle();

      const modal = fixture.nativeElement.querySelector('shared-confirmation-modal') as HTMLElement;
      expect(modal.textContent).toContain('1 device will be permanently removed');
      expect(modal.querySelector('.devices-bulk-warning')).toBeNull();
    });

    it('removes every selected device through the single-device removal and leaves selection mode', async () => {
      configure([device('d1'), device('d2'), device('d3')]);
      fixture = await create();
      const page = fixture.componentInstance;
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');
      page.startSelecting();
      page.setSelected(page.devices().find(d => d.id === 'd1')!, true);
      page.setSelected(page.devices().find(d => d.id === 'd3')!, true);

      await page.confirmBulkRemove();

      expect(deviceServiceSpy.remove.calls.allArgs().map(([id]) => id).sort()).toEqual(['d1', 'd3']);
      expect(toastSpy).toHaveBeenCalledOnceWith('2 devices removed');
      expect(page.selecting()).toBeFalse();
      expect(authServiceSpy.logout).not.toHaveBeenCalled();
    });

    it('keeps the devices that could not be removed selected and reports them', async () => {
      configure([device('ok'), device('refused'), device('broken')]);
      deviceServiceSpy.remove.and.callFake(async (id: string) => {
        if (id === 'refused') {
          return { success: false };
        }
        if (id === 'broken') {
          throw new Error('offline');
        }
        devicesSignal.update(list => list.filter(d => d.id !== id));
        return { success: true };
      });
      fixture = await create();
      const page = fixture.componentInstance;
      const toastSpy = spyOn(TestBed.inject(ToastService), 'show');
      page.startSelecting();
      page.selectAll();

      await page.confirmBulkRemove();

      expect(deviceServiceSpy.remove).toHaveBeenCalledTimes(3);
      expect([...page.selectedIds()].sort()).toEqual(['broken', 'refused']);
      expect(page.selecting()).toBeTrue();
      expect(toastSpy).toHaveBeenCalledWith('1 device removed');
      expect(toastSpy).toHaveBeenCalledWith('2 devices could not be removed', { variant: 'error' });
    });

    it('sends no further removals when a second removal is confirmed while one is running', async () => {
      configure([device('d1'), device('d2')]);
      let release!: () => void;
      const gate = new Promise<void>(resolve => {
        release = resolve;
      });
      deviceServiceSpy.remove.and.callFake(async () => {
        await gate;
        return { success: true };
      });
      fixture = await create();
      const page = fixture.componentInstance;
      page.startSelecting();
      page.selectAll();

      const first = page.confirmBulkRemove();
      await page.confirmBulkRemove();
      page.applyCleanup(7);
      page.deselectAll();
      release();
      await first;

      expect(deviceServiceSpy.remove.calls.allArgs().map(([id]) => id).sort()).toEqual(['d1', 'd2']);
    });

    it('disables the selection controls while removing', async () => {
      configure([device('d1')]);
      let release!: () => void;
      deviceServiceSpy.remove.and.callFake(() => new Promise(resolve => {
        release = () => resolve({ success: true });
      }));
      fixture = await create();
      const page = fixture.componentInstance;
      page.startSelecting();
      page.selectAll();

      const running = page.confirmBulkRemove();
      await settle();

      const checkbox = fixture.nativeElement.querySelector('.devices-row input[type="checkbox"]') as HTMLInputElement;
      expect(checkbox.disabled).toBeTrue();
      expect(fixture.nativeElement.querySelector('.devices-select-done button').disabled).toBeTrue();
      expect(fixture.nativeElement.querySelector('shared-dropdown-menu.devices-cleanup')).toBeNull();
      release();
      await running;
    });
  });

  describe('clean up', () => {
    const NOW = new Date('2026-09-01T12:00:00Z');

    beforeEach(() => {
      jasmine.clock().install();
      jasmine.clock().mockDate(NOW);
    });

    afterEach(() => {
      jasmine.clock().uninstall();
    });

    function devicesOfAllAges(): Device[] {
      return [
        device('me', { online: false, lastSeenAt: '2026-05-01T00:00:00Z' }),
        device('old', { online: false, lastSeenAt: '2026-07-01T00:00:00Z' }),
        device('recent', { online: false, lastSeenAt: '2026-08-28T00:00:00Z' }),
        device('old-but-online', { online: true, lastSeenAt: '2026-06-01T00:00:00Z' }),
        device('unknown', { online: false, lastSeenAt: 'not a date' }),
      ];
    }

    it('preselects only offline devices last seen before the threshold, never this device', async () => {
      configure(devicesOfAllAges(), 'me');
      fixture = await create();
      const page = fixture.componentInstance;

      page.applyCleanup(30);

      expect(page.selecting()).toBeTrue();
      expect([...page.selectedIds()]).toEqual(['old']);
      expect(page.cleanupResult()).toBe(1);
    });

    it('offers 7, 14, 30, 60 and 90 days and a custom number', async () => {
      configure(devicesOfAllAges(), 'me');
      fixture = await create();
      fixture.componentInstance.cleanupMenuOpen.set(true);
      fixture.detectChanges();

      const labels = Array.from(document.querySelectorAll('.devices-cleanup-preset'))
        .map(item => (item as HTMLElement).textContent?.trim());
      expect(labels).toEqual(['Inactive for 7 days', 'Inactive for 14 days', 'Inactive for 30 days', 'Inactive for 60 days', 'Inactive for 90 days']);
      expect(document.querySelector('.devices-cleanup-custom')).toBeTruthy();
    });

    it('lets the user change the preselection before removing', async () => {
      configure(devicesOfAllAges(), 'me');
      fixture = await create();
      const page = fixture.componentInstance;

      page.applyCleanup(1);
      page.setSelected(page.devices().find(d => d.id === 'recent')!, false);
      page.setSelected(page.devices().find(d => d.id === 'old-but-online')!, true);
      await page.confirmBulkRemove();

      expect(deviceServiceSpy.remove.calls.allArgs().map(([id]) => id).sort()).toEqual(['old', 'old-but-online']);
    });

    it('never preselects a pinned device', async () => {
      configure([...devicesOfAllAges(), device('kept', { online: false, pinned: true, lastSeenAt: '2026-01-01T00:00:00Z' })], 'me');
      fixture = await create();
      const page = fixture.componentInstance;

      page.applyCleanup(30);

      expect([...page.selectedIds()]).toEqual(['old']);
    });

    it('says so when no device has been inactive that long', async () => {
      configure(devicesOfAllAges(), 'me');
      fixture = await create();
      const page = fixture.componentInstance;

      page.applyCleanup(365);
      fixture.detectChanges();

      expect(page.selectedCount()).toBe(0);
      expect(fixture.nativeElement.querySelector('.devices-cleanup-result').textContent).toContain('No inactive devices found');
    });

    it('applies a custom number of days and rejects anything below one', async () => {
      configure(devicesOfAllAges(), 'me');
      fixture = await create();
      const page = fixture.componentInstance;

      page.openCustomCleanup();
      page.customDaysDraft.set('0');
      expect(page.customDaysValid()).toBeFalse();
      page.customDaysDraft.set('2.5');
      expect(page.customDaysValid()).toBeFalse();
      page.customDaysDraft.set('3');
      page.commitCustomCleanup();

      expect([...page.selectedIds()].sort()).toEqual(['old', 'recent']);
      expect(deviceServiceSpy.remove).not.toHaveBeenCalled();
    });
  });
});
