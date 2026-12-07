import { ChangeDetectionStrategy, Component, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { RouterLink } from '@angular/router';
import { formatRelativeTime } from '../../shell/settings-modal/relative-time.util';
import { AppStrings, BUILT_IN_CLOCK_SCREENSAVER_ID, Device, DeviceClientType, DeviceFormFactor, resolveLocalizedText } from '@macro-deck/runtime';
import { ApiService, AuthService, ButtonComponent, ButtonGroupComponent, CheckboxComponent, DeviceIdentityService, ErrorBannerComponent, InputComponent, LocalizationService, ModalComponent, ProfileService, ScreenSaverService, ToastService, ToggleSwitchComponent, TranslatePipe, dismissModal, LocalizationKey } from '@shared';
import { EmptyStateComponent } from '../../feedback/empty-state/empty-state.component';
import { SelectComponent, SelectOption } from '../../forms/select/select.component';
import { ConfirmationModalComponent } from '../../overlay/confirmation-modal/confirmation-modal.component';
import { DropdownMenuComponent } from '../../overlay/dropdown-menu/dropdown-menu.component';
import { ScreenSaverPickerComponent } from '../../widgets/screensaver-picker/screensaver-picker.component';
import { DeviceService } from '../../../services/device.service';
import { ActionConfigSessionFlusher } from '../../action-builder/services/action-config-session-flusher.service';
import { IntegrationService } from '../../../services/integration.service';

const FORM_FACTOR_ICONS: Record<DeviceFormFactor, string> = {
  phone: 'device-phone',
  tablet: 'device-tablet',
  desktop: 'device-desktop',
  deck: 'grid',
  unknown: 'monitor-smartphone',
};

const CLIENT_TYPE_LABEL_KEYS: Record<DeviceClientType, LocalizationKey> = {
  'web-client': AppStrings.Settings.Devices.ClientTypeWebClient,
  'admin-ui': AppStrings.Settings.Devices.ClientTypeAdminUi,
  native: AppStrings.Settings.CompanionApp.Heading,
  provider: AppStrings.Settings.Devices.ClientTypeProvider,
  unknown: AppStrings.Settings.Devices.ClientTypeUnknown,
};

export type DeviceSessionState = 'online' | 'offline' | 'signedOut';

export interface DeviceProviderView {
  id: string;
  name: string;
  iconUrl: string | null;
  state: 'linked' | 'pending' | 'missing';
}

const SCREENSAVER_IDLE_MINUTES = [1, 2, 5, 10, 15, 30, 60];

const CLEANUP_PRESET_DAYS = [7, 14, 30, 60, 90];

const DAY_MS = 86_400_000;

export type DeviceSortMode =
  'online' | 'offline' | 'name-asc' | 'name-desc' | 'active-newest' | 'active-oldest' | 'class' | 'type';

export const DEVICES_SORT_KEY = 'md.devices.sort';

const SORT_MODES: readonly DeviceSortMode[] =
  ['online', 'offline', 'name-asc', 'name-desc', 'active-newest', 'active-oldest', 'class', 'type'];

export const DEVICES_FILTER_KEY = 'md.devices.filters';

const FILTER_CLIENT_TYPES: readonly DeviceClientType[] = ['native', 'web-client', 'admin-ui'];

const FORM_FACTOR_ORDER: readonly DeviceFormFactor[] = ['phone', 'tablet', 'desktop', 'deck', 'unknown'];

const CLIENT_TYPE_ORDER: readonly DeviceClientType[] = ['native', 'web-client', 'admin-ui', 'provider', 'unknown'];

export interface DeviceFilterOption {
  token: string;
  label: string;
}

const SORT_LABEL_KEYS: Record<DeviceSortMode, LocalizationKey> = {
  online: AppStrings.Settings.Devices.Sort.OnlineFirst,
  offline: AppStrings.Settings.Devices.Sort.OfflineFirst,
  'name-asc': AppStrings.Settings.Devices.Sort.NameAsc,
  'name-desc': AppStrings.Settings.Devices.Sort.NameDesc,
  'active-newest': AppStrings.Settings.Devices.Sort.LastActiveNewest,
  'active-oldest': AppStrings.Settings.Devices.Sort.LastActiveOldest,
  class: AppStrings.Settings.Devices.Sort.Class,
  type: AppStrings.Settings.Devices.Sort.Type,
};

@Component({
  selector: 'app-devices-page',
  standalone: true,
  imports: [
    FormsModule,
    RouterLink,
    ButtonComponent,
    ButtonGroupComponent,
    CheckboxComponent,
    ConfirmationModalComponent,
    DropdownMenuComponent,
    EmptyStateComponent,
    ErrorBannerComponent,
    InputComponent,
    ModalComponent,
    SelectComponent,
    ScreenSaverPickerComponent,
    ToggleSwitchComponent,
    TranslatePipe,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './devices-page.component.html',
  styleUrls: ['./devices-page.component.scss'],
})
export class DevicesPageComponent implements OnInit {
  protected readonly deviceService = inject(DeviceService);
  private readonly deviceIdentity = inject(DeviceIdentityService);
  private readonly authService = inject(AuthService);
  private readonly profileService = inject(ProfileService);
  private readonly toastService = inject(ToastService);
  private readonly localization = inject(LocalizationService);
  private readonly screenSavers = inject(ScreenSaverService);
  private readonly flusher = inject(ActionConfigSessionFlusher);
  private readonly integrationService = inject(IntegrationService);
  private readonly api = inject(ApiService);

  readonly thisDeviceId = computed(() => this.authService.currentDeviceId() ?? this.deviceIdentity.deviceId);

  readonly clientTypeLabelKeys = CLIENT_TYPE_LABEL_KEYS;

  isProvidedDevice(device: Device): boolean {
    return !!device.providerId;
  }

  @ViewChild(ModalComponent) private modal?: ModalComponent;

  readonly sortMode = signal<DeviceSortMode>(readStoredSortMode());

  readonly sortOptions = computed<SelectOption[]>(() =>
    SORT_MODES.map(mode => ({ value: mode, label: this.localization.translateKey(SORT_LABEL_KEYS[mode]) })));

  private readonly collator = computed(() => new Intl.Collator(this.localization.culture(), { sensitivity: 'base' }));

  readonly filterMenuOpen = signal(false);
  private readonly filterTokens = signal<ReadonlySet<string>>(readStoredFilters());

  readonly typeFilterOptions = computed<DeviceFilterOption[]>(() =>
    FILTER_CLIENT_TYPES.map(type => ({
      token: typeToken(type),
      label: this.localization.translateKey(CLIENT_TYPE_LABEL_KEYS[type]),
    })));

  readonly providerFilterOptions = computed<DeviceFilterOption[]>(() => {
    const views = this.providers();
    const options = new Map<string, DeviceFilterOption>();
    for (const device of this.deviceService.devices()) {
      const view = views.get(device.id);
      if (view && !options.has(view.id)) {
        options.set(view.id, { token: providerToken(view.id), label: view.name });
      }
    }
    return [...options.values()].sort((a, b) => this.collator().compare(a.label, b.label));
  });

  readonly activeFilters = computed<ReadonlySet<string>>(() => {
    const tokens = this.filterTokens();
    return new Set([...this.typeFilterOptions(), ...this.providerFilterOptions()]
      .map(option => option.token)
      .filter(token => tokens.has(token)));
  });

  readonly activeFilterCount = computed(() => this.activeFilters().size);

  readonly filterLabel = computed(() => {
    const active = this.activeFilters();
    if (active.size === 0) {
      return null;
    }
    if (active.size === 1) {
      const [token] = active;
      return [...this.typeFilterOptions(), ...this.providerFilterOptions()]
        .find(option => option.token === token)?.label ?? null;
    }
    return this.localization.translateKey(
      AppStrings.Integrations.Page.FilterCapabilitiesSelectedCount,
      { count: active.size });
  });

  readonly totalCount = computed(() => this.deviceService.devices().length);

  readonly devices = computed(() => {
    const compare = this.comparatorFor(this.sortMode());
    const active = this.activeFilters();
    return this.deviceService.devices()
      .filter(device => active.size === 0 || matchesFilter(device, active))
      .sort((a, b) =>
        Number(b.pinned === true) - Number(a.pinned === true) || compare(a, b) || a.id.localeCompare(b.id));
  });

  readonly providers = computed(() => {
    const integrations = new Map(this.integrationService.integrations().map(i => [i.id, i]));
    const loaded = this.integrationService.loaded();
    const views = new Map<string, DeviceProviderView>();
    for (const device of this.deviceService.devices()) {
      const id = device.providerId;
      if (!id) {
        continue;
      }
      const integration = integrations.get(id);
      if (integration) {
        views.set(device.id, {
          id,
          name: integration.name || id,
          iconUrl: integration.hasIcon ? this.api.getIntegrationIconUrl(id, integration.iconVersion) : null,
          state: 'linked',
        });
        continue;
      }
      views.set(device.id, {
        id,
        name: resolveLocalizedText(device.providerName, this.localization) || id,
        iconUrl: null,
        state: loaded ? 'missing' : 'pending',
      });
    }
    return views;
  });

  readonly openMenuDeviceId = signal<string | null>(null);

  readonly renamingDevice = signal<Device | null>(null);
  readonly renameValue = signal('');
  readonly logoutCandidate = signal<Device | null>(null);
  readonly removeCandidate = signal<Device | null>(null);

  readonly startupProfileDevice = signal<Device | null>(null);
  readonly startupProfileDraft = signal('');

  readonly openProfileDevice = signal<Device | null>(null);
  readonly openProfileDraft = signal('');

  readonly cleanupPresets = CLEANUP_PRESET_DAYS;
  readonly selecting = signal(false);
  readonly deleting = signal(false);
  readonly bulkRemoveConfirmOpen = signal(false);
  readonly cleanupMenuOpen = signal(false);
  readonly cleanupResult = signal<number | null>(null);
  readonly customCleanupOpen = signal(false);
  readonly customDaysDraft = signal('');
  private readonly selection = signal<ReadonlySet<string>>(new Set());

  readonly selectedIds = computed<ReadonlySet<string>>(() => {
    const selection = this.selection();
    return new Set(this.devices().filter(device => selection.has(device.id)).map(device => device.id));
  });

  readonly selectedCount = computed(() => this.selectedIds().size);

  readonly bulkRemoveMessage = computed(() =>
    this.localization.translateKey(AppStrings.Settings.Devices.Selection.ConfirmMessage, {
      count: this.selectedCount(),
    }));

  readonly bulkRemoveWarning = computed(() => {
    const selected = this.selectedIds();
    const connected = this.devices().filter(device => device.online && selected.has(device.id)).length;
    return connected === 0
      ? null
      : this.localization.translateKey(AppStrings.Settings.Devices.Selection.ConfirmMessageConnected, {
        count: connected,
      });
  });

  readonly customDaysValid = computed(() => {
    const value = this.customDaysDraft().trim();
    return /^\d+$/.test(value) && Number(value) >= 1;
  });

  readonly screenSaverDevice = signal<Device | null>(null);
  readonly screenSaverEnabledDraft = signal(false);
  readonly screenSaverIdleDraft = signal('300');
  readonly screenSaverIdDraft = signal('');
  readonly screenSaverConfigurationDraft = signal<string | null>(null);

  readonly idleOptions = computed<SelectOption[]>(() =>
    SCREENSAVER_IDLE_MINUTES.map(minutes => ({ value: String(minutes * 60), label: this.minutesLabel(minutes) })));

  readonly profileOptions = computed<SelectOption[]>(() => [
    { value: '', label: this.localization.translateKey(AppStrings.Settings.Devices.DefaultFirstProfileOption) },
    ...this.profileService.sortedProfiles().map(p => ({ value: p.id, label: p.name })),
  ]);

  async ngOnInit(): Promise<void> {
    await Promise.all([
      this.deviceService.load(),
      this.screenSavers.load(),
      this.integrationService.loadIntegrations(),
    ]);
  }

  setSortMode(value: string): void {
    const mode = parseSortMode(value);
    this.sortMode.set(mode);
    try {
      localStorage.setItem(DEVICES_SORT_KEY, mode);
    } catch {
    }
  }

  deviceIcon(device: Device): string {
    if (device.formFactor === 'unknown' && device.clientType === 'provider') {
      return 'grid';
    }
    return FORM_FACTOR_ICONS[device.formFactor] ?? FORM_FACTOR_ICONS.unknown;
  }

  deviceIconUrl(device: Device): string | null {
    return device.iconVersion ? this.api.getDeviceIconUrl(device.id, device.iconVersion) : null;
  }

  isFilterChecked(token: string): boolean {
    return this.activeFilters().has(token);
  }

  toggleFilter(token: string): void {
    const next = new Set(this.filterTokens());
    if (next.has(token)) {
      next.delete(token);
    } else {
      next.add(token);
    }
    this.storeFilters(next);
  }

  clearFilters(): void {
    this.filterMenuOpen.set(false);
    this.storeFilters(new Set());
  }

  private storeFilters(tokens: ReadonlySet<string>): void {
    this.filterTokens.set(tokens);
    const visible = new Set(this.devices().map(device => device.id));
    this.selection.set(new Set([...this.selection()].filter(id => visible.has(id))));
    try {
      localStorage.setItem(DEVICES_FILTER_KEY, JSON.stringify([...tokens]));
    } catch {
    }
  }

  async togglePinned(device: Device): Promise<void> {
    this.openMenuDeviceId.set(null);
    const failed = () => this.toastService.show(
      this.localization.translateKey(AppStrings.Settings.Devices.Pin.Failed),
      { variant: 'error' },
    );
    try {
      const response = await this.deviceService.setPinned(device.id, device.pinned !== true);
      if (!response.success) {
        failed();
      }
    } catch {
      failed();
    }
  }

  canHaveScreenSaver(device: Device): boolean {
    return device.clientType !== 'provider' && device.clientType !== 'admin-ui';
  }

  canHideSettingsButton(device: Device): boolean {
    return device.clientType === 'web-client';
  }

  async toggleSettingsButton(device: Device): Promise<void> {
    this.openMenuDeviceId.set(null);
    const failed = () => this.toastService.show(
      this.localization.translateKey(AppStrings.Settings.Devices.SettingsButton.SaveFailed),
      { variant: 'error' },
    );
    try {
      const response = await this.deviceService.setSettingsButtonHidden(device.id, !device.settingsButtonHidden);
      if (!response.success) {
        failed();
      }
    } catch {
      failed();
    }
  }

  screenSaverLabel(device: Device): string {
    const value = device.screenSaverEnabled
      ? this.localization.translateKey(AppStrings.Settings.Devices.ScreenSaver.Summary, {
        name: this.screenSaverName(device.screenSaverId ?? BUILT_IN_CLOCK_SCREENSAVER_ID),
        timeout: this.minutesLabel(Math.max(1, Math.round((device.screenSaverIdleSeconds ?? 0) / 60))),
      })
      : this.localization.translateKey(AppStrings.Settings.Devices.ScreenSaver.Off);
    return this.localization.translateKey(AppStrings.Settings.Devices.ScreenSaver.Line, { value });
  }

  openScreenSaverSettings(device: Device): void {
    this.openMenuDeviceId.set(null);
    this.screenSaverDevice.set(device);
    this.screenSaverEnabledDraft.set(device.screenSaverEnabled === true);
    this.screenSaverIdleDraft.set(String(device.screenSaverIdleSeconds || 300));
    this.screenSaverIdDraft.set(device.screenSaverId ?? BUILT_IN_CLOCK_SCREENSAVER_ID);
    this.screenSaverConfigurationDraft.set(device.screenSaverConfiguration ?? null);
  }

  cancelScreenSaver(): void {
    dismissModal(this.modal, () => {
      this.screenSaverDevice.set(null);
      this.screenSaverConfigurationDraft.set(null);
    });
  }

  async commitScreenSaver(): Promise<void> {
    if (await this.saveScreenSaver()) {
      this.cancelScreenSaver();
    }
  }

  async startScreenSaverNow(): Promise<void> {
    const device = this.screenSaverDevice();
    if (!device || !(await this.saveScreenSaver())) {
      return;
    }
    const response = await this.deviceService.showScreenSaver(device.id);
    if (!response.success) {
      this.toastService.show(
        response.error?.message ?? this.localization.translateKey(AppStrings.Settings.Devices.ScreenSaver.StartFailed),
        { variant: 'error' },
      );
    }
  }

  private async saveScreenSaver(): Promise<boolean> {
    await this.flusher.flushAll();
    const device = this.screenSaverDevice();
    if (!device) {
      return false;
    }
    const response = await this.deviceService.setScreenSaver(device.id, {
      enabled: this.screenSaverEnabledDraft(),
      idleSeconds: Number(this.screenSaverIdleDraft()) || 300,
      screenSaverId: this.screenSaverIdDraft() || null,
      configuration: this.screenSaverConfigurationDraft(),
    });
    if (!response.success) {
      this.toastService.show(
        response.error?.message ?? this.localization.translateKey(AppStrings.Settings.Devices.ScreenSaver.SaveFailed),
        { variant: 'error' },
      );
      return false;
    }
    return true;
  }

  private screenSaverName(id: string): string {
    const entry = this.screenSavers.find(id);
    return entry
      ? resolveLocalizedText(entry.name, this.localization) || id
      : this.localization.translateKey(AppStrings.Settings.Devices.ScreenSaver.Unavailable);
  }

  private minutesLabel(minutes: number): string {
    return this.localization.translateKey(AppStrings.Settings.Devices.ScreenSaver.Minutes, { count: minutes });
  }

  isThisDevice(device: Device): boolean {
    const id = this.thisDeviceId();
    return id !== null && device.id === id;
  }

  sessionState(device: Device): DeviceSessionState {
    if (device.online) {
      return 'online';
    }
    return device.hasActiveSession ? 'offline' : 'signedOut';
  }

  statusLabel(device: Device): string {
    const state = this.sessionState(device);
    if (state === 'online') {
      return device.connectionCount > 1
        ? this.localization.translateKey(AppStrings.Settings.Devices.OnlineStatusWithConnections, {
          count: device.connectionCount,
        })
        : this.localization.translateKey(AppStrings.Settings.Devices.OnlineStatus);
    }
    return this.localization.translateKey(
      state === 'signedOut' ? AppStrings.Settings.Devices.SignedOutMarker : AppStrings.Settings.Devices.OfflineStatus,
    );
  }

  setMenuOpen(deviceId: string, isOpen: boolean): void {
    this.openMenuDeviceId.set(isOpen ? deviceId : null);
  }

  startRename(device: Device): void {
    this.openMenuDeviceId.set(null);
    this.renamingDevice.set(device);
    this.renameValue.set(device.name);
  }

  cancelRename(): void {
    dismissModal(this.modal, () => {
      this.renamingDevice.set(null);
      this.renameValue.set('');
    });
  }

  async commitRename(): Promise<void> {
    const device = this.renamingDevice();
    const name = this.renameValue().trim();
    if (!device || !name) {
      return;
    }
    await this.deviceService.rename(device.id, name);
    this.cancelRename();
  }

  startupProfileLabel(device: Device): string {
    if (!device.startupProfileId) {
      return this.localization.translateKey(AppStrings.Settings.Devices.StartupProfileDefault);
    }
    return device.startupProfileName ?? this.localization.translateKey(AppStrings.Settings.Devices.StartupProfileUnavailable);
  }

  isStartupProfileUnavailable(device: Device): boolean {
    return !!device.startupProfileId && !device.startupProfileName;
  }

  startStartupProfile(device: Device): void {
    this.openMenuDeviceId.set(null);
    this.startupProfileDevice.set(device);
    this.startupProfileDraft.set(device.startupProfileId ?? '');
  }

  cancelStartupProfile(): void {
    dismissModal(this.modal, () => {
      this.startupProfileDevice.set(null);
      this.startupProfileDraft.set('');
    });
  }

  async commitStartupProfile(): Promise<void> {
    const device = this.startupProfileDevice();
    if (!device) {
      return;
    }
    const response = await this.deviceService.setStartupProfile(device.id, this.startupProfileDraft() || null);
    if (!response.success) {
      this.toastService.show(
        response.error?.message ?? this.localization.translateKey(AppStrings.Settings.Devices.StartupProfileSaveFailed),
        { variant: 'error' },
      );
    }
    this.cancelStartupProfile();
  }

  startOpenProfile(device: Device): void {
    if (!device.online) {
      return;
    }
    this.openMenuDeviceId.set(null);
    this.openProfileDevice.set(device);
    // A kept-but-unresolvable assignment is not in the picker; fall back to Default rather than
    // seeding a value the select cannot show and the host would reject.
    const assigned = device.startupProfileId;
    const offered = this.profileService.sortedProfiles().some(profile => profile.id === assigned);
    this.openProfileDraft.set(assigned && offered ? assigned : '');
  }

  cancelOpenProfile(): void {
    dismissModal(this.modal, () => {
      this.openProfileDevice.set(null);
      this.openProfileDraft.set('');
    });
  }

  async commitOpenProfile(): Promise<void> {
    const device = this.openProfileDevice();
    if (!device) {
      return;
    }
    const profileId = this.openProfileDraft() || this.profileService.sortedProfiles()[0]?.id;
    if (!profileId) {
      return;
    }
    const response = await this.deviceService.openProfile(device.id, profileId);
    if (!response.success) {
      this.toastService.show(
        response.error?.message ?? this.localization.translateKey(AppStrings.Settings.Devices.OpenProfileFailed),
        { variant: 'error' },
      );
    }
    this.cancelOpenProfile();
  }

  requestLogout(device: Device): void {
    if (this.isThisDevice(device)) {
      return;
    }
    this.openMenuDeviceId.set(null);
    this.logoutCandidate.set(device);
  }

  cancelLogout(): void {
    this.logoutCandidate.set(null);
  }

  async confirmLogout(): Promise<void> {
    const device = this.logoutCandidate();
    if (!device) {
      return;
    }
    await this.deviceService.logout(device.id);
    this.logoutCandidate.set(null);
  }

  requestRemove(device: Device): void {
    this.openMenuDeviceId.set(null);
    this.removeCandidate.set(device);
  }

  cancelRemove(): void {
    this.removeCandidate.set(null);
  }

  async confirmRemove(): Promise<void> {
    const device = this.removeCandidate();
    if (!device) {
      return;
    }
    const isCurrentDevice = this.isThisDevice(device);
    try {
      const response = await this.deviceService.remove(device.id);
      if (!response.success) {
        this.toastService.show(
          response.error?.message ?? this.localization.translateKey(AppStrings.Settings.Devices.RemoveFailed),
          { variant: 'error' },
        );
        return;
      }
      this.removeCandidate.set(null);
      if (isCurrentDevice) {
        await this.authService.logout();
      }
    } catch {
      this.toastService.show(this.localization.translateKey(AppStrings.Settings.Devices.RemoveFailed), { variant: 'error' });
    }
  }

  canSelect(device: Device): boolean {
    return !this.isThisDevice(device);
  }

  isSelected(device: Device): boolean {
    return this.selectedIds().has(device.id);
  }

  startSelecting(): void {
    this.cleanupResult.set(null);
    this.selecting.set(true);
  }

  stopSelecting(): void {
    if (this.deleting()) {
      return;
    }
    this.selecting.set(false);
    this.selection.set(new Set());
    this.cleanupResult.set(null);
  }

  setSelected(device: Device, selected: boolean): void {
    if (this.deleting() || !this.canSelect(device)) {
      return;
    }
    const next = new Set(this.selection());
    if (selected) {
      next.add(device.id);
    } else {
      next.delete(device.id);
    }
    this.selection.set(next);
  }

  selectAll(): void {
    if (this.deleting()) {
      return;
    }
    this.selection.set(new Set(this.devices()
      .filter(device => this.canSelect(device) && !device.pinned)
      .map(device => device.id)));
  }

  deselectAll(): void {
    if (this.deleting()) {
      return;
    }
    this.selection.set(new Set());
  }

  applyCleanup(days: number): void {
    this.cleanupMenuOpen.set(false);
    if (this.deleting()) {
      return;
    }
    const cutoff = Date.now() - days * DAY_MS;
    const matches = this.devices()
      .filter(device => this.canSelect(device) && !device.pinned && !device.online && lastSeenBefore(device, cutoff))
      .map(device => device.id);
    this.selection.set(new Set(matches));
    this.selecting.set(true);
    this.cleanupResult.set(matches.length);
  }

  openCustomCleanup(): void {
    this.cleanupMenuOpen.set(false);
    this.customDaysDraft.set('');
    this.customCleanupOpen.set(true);
  }

  cancelCustomCleanup(): void {
    dismissModal(this.modal, () => this.customCleanupOpen.set(false));
  }

  commitCustomCleanup(): void {
    if (!this.customDaysValid()) {
      return;
    }
    const days = Number(this.customDaysDraft().trim());
    this.cancelCustomCleanup();
    this.applyCleanup(days);
  }

  requestBulkRemove(): void {
    if (this.deleting() || this.selectedCount() === 0) {
      return;
    }
    this.bulkRemoveConfirmOpen.set(true);
  }

  cancelBulkRemove(): void {
    this.bulkRemoveConfirmOpen.set(false);
  }

  async confirmBulkRemove(): Promise<void> {
    this.bulkRemoveConfirmOpen.set(false);
    const ids = [...this.selectedIds()];
    if (this.deleting() || ids.length === 0) {
      return;
    }
    this.deleting.set(true);
    const failed: string[] = [];
    try {
      for (const id of ids) {
        try {
          const response = await this.deviceService.remove(id);
          if (!response.success) {
            failed.push(id);
          }
        } catch {
          failed.push(id);
        }
      }
    } finally {
      this.deleting.set(false);
    }

    this.selection.set(new Set(failed));
    this.cleanupResult.set(null);
    const removed = ids.length - failed.length;
    if (removed > 0) {
      this.toastService.show(
        this.localization.translateKey(AppStrings.Settings.Devices.Selection.RemovedToast, { count: removed }),
      );
    }
    if (failed.length > 0) {
      this.toastService.show(
        this.localization.translateKey(AppStrings.Settings.Devices.Selection.FailedToast, { count: failed.length }),
        { variant: 'error' },
      );
    } else {
      this.selecting.set(false);
    }
  }

  secondaryLine(device: Device): string {
    const parts = [device.browser, device.platform].filter((part): part is string => !!part);
    parts.push(this.localization.translateKey(AppStrings.Settings.Devices.LastSeenPrefix, {
      time: this.relativeTime(device.lastSeenAt),
    }));
    return parts.join(' · ');
  }

  private comparatorFor(mode: DeviceSortMode): (a: Device, b: Device) => number {
    const byName = (a: Device, b: Device) => this.collator().compare(a.name, b.name);
    switch (mode) {
      case 'online':
        return (a, b) => Number(b.online) - Number(a.online) || compareLastSeen(a, b, -1) || byName(a, b);
      case 'offline':
        return (a, b) => Number(a.online) - Number(b.online) || compareLastSeen(a, b, -1) || byName(a, b);
      case 'name-asc':
        return byName;
      case 'name-desc':
        return (a, b) => byName(b, a);
      case 'active-newest':
        return (a, b) => compareLastSeen(a, b, -1) || byName(a, b);
      case 'active-oldest':
        return (a, b) => compareLastSeen(a, b, 1) || byName(a, b);
      case 'class':
        return (a, b) => rank(FORM_FACTOR_ORDER, a.formFactor) - rank(FORM_FACTOR_ORDER, b.formFactor) || byName(a, b);
      case 'type':
        return (a, b) => rank(CLIENT_TYPE_ORDER, a.clientType) - rank(CLIENT_TYPE_ORDER, b.clientType) || byName(a, b);
    }
  }

  private relativeTime(iso: string): string {
    if (Number.isNaN(new Date(iso).getTime())) {
      return this.localization.translateKey(AppStrings.Settings.Devices.LastSeenUnknown);
    }
    return formatRelativeTime(iso, (key, args) => this.localization.translateKey(key, args));
  }
}

function readStoredSortMode(): DeviceSortMode {
  try {
    return parseSortMode(localStorage.getItem(DEVICES_SORT_KEY));
  } catch {
    return 'online';
  }
}

function parseSortMode(value: string | null): DeviceSortMode {
  return SORT_MODES.find(mode => mode === value) ?? 'online';
}

function readStoredFilters(): ReadonlySet<string> {
  try {
    const stored: unknown = JSON.parse(localStorage.getItem(DEVICES_FILTER_KEY) ?? '[]');
    return new Set(Array.isArray(stored) ? stored.filter((token): token is string => typeof token === 'string') : []);
  } catch {
    return new Set();
  }
}

function typeToken(type: DeviceClientType): string {
  return `type:${type}`;
}

function providerToken(providerId: string): string {
  return `provider:${providerId}`;
}

function matchesFilter(device: Device, active: ReadonlySet<string>): boolean {
  return active.has(typeToken(device.clientType)) || (!!device.providerId && active.has(providerToken(device.providerId)));
}

function rank<T>(order: readonly T[], value: T): number {
  const index = order.indexOf(value);
  return index === -1 ? order.length : index;
}

function activityTime(device: Device): number | null {
  if (device.online) {
    return Number.POSITIVE_INFINITY;
  }
  const time = new Date(device.lastSeenAt).getTime();
  return Number.isNaN(time) ? null : time;
}

function compareLastSeen(a: Device, b: Device, direction: 1 | -1): number {
  const left = activityTime(a);
  const right = activityTime(b);
  if (left === right) {
    return 0;
  }
  if (left === null) {
    return 1;
  }
  if (right === null) {
    return -1;
  }
  return (left < right ? -1 : 1) * direction;
}

function lastSeenBefore(device: Device, cutoff: number): boolean {
  const lastSeen = new Date(device.lastSeenAt).getTime();
  return !Number.isNaN(lastSeen) && lastSeen < cutoff;
}
