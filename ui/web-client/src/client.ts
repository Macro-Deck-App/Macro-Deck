import {
  type ActionExecutionStatus,
  ClientAppStrings,
  DeckState,
  type ExecuteActionButtonTriggerResponse,
  isFailureExecutionStatus,
  HttpClient,
  UiConnection,
  UiSessionStore,
  type ActionButtonTriggerType,
  type ActionFlow,
  type AuthScope,
  type AuthStatusResponse,
  collectUserAgentInfo,
  type DeviceCredential,
  type DeviceLoginInfo,
  findFlowForTrigger,
  hasRunnableFlow,
  folderFromWire,
  type GetAppearanceSettingsResponse,
  type GetLocalizationResponse,
  type GetProfilesResponse,
  type IpcFolder,
  type IpcProfile,
  LocalizationCatalog,
  type LocalizedText,
  type LoginRequest,
  foldersFromWire,
  type GetFoldersResponse,
  type GetKeyRingStatusResponse,
  emptyCellStyleFromWire,
  type ProfileGridDefaults,
  type ReadableStore,
  type ResolvedFolderGrid,
  resolveFolderGrid,
  type Folder,
  type FolderGridSettings,
  type RedeemDeviceEnrollmentRequest,
  type RefreshOutcome,
  isUnreachable,
  resolveLocalDeckNavigation,
  rootNodeOf,
  store,
  type ThemeMode,
  type TokenResponse,
  TransportError,
  type CompanionCommandEvent,
  type DeviceScreenSaverChangedEvent,
  type DeviceClientSettingsChangedEvent,
  type GetDeviceClientSettingsResponse,
  type SetDeviceClientSettingsRequest,
  type SetDeviceClientSettingsResponse,
  type ActiveNotification,
  type ActiveNotificationsEvent,
  type NotificationClosedEvent,
  type UiModalOpenedEvent,
  UI_CLIENT_FEATURE_OPEN_URL,
  widgetFromWire,
  WidgetType,
  type WritableStore,
  runExclusively,
  type CrossTabLockEnvironment,
  browserLockEnvironment,
} from '@macro-deck/runtime';
import { AppState } from './app-state';
import { ExecutionFeedback } from './execution-feedback';
import { NotificationFeed } from './notification-feed';
import { HostLock } from './host-lock';
import { CompanionDevice } from './companion-device';
import { LinkOpener, type OpenWindow } from './link-opener';
import { WidgetSessions } from './widget-sessions';

const REQUESTED_SCOPE: AuthScope = 'client';

const REFRESH_LOCK_NAME = 'macro-deck.auth.refresh';

const REFRESH_LEEWAY_SECONDS = 60;
const MIN_REFRESH_DELAY_MS = 5000;
// setTimeout cannot carry more than 2^31-1 ms (~24.8 days) and silently fires at once beyond that. A
// client-scope access token outlives that, so the timer is armed in chunks and re-armed.
const MAX_REFRESH_DELAY_MS = 12 * 60 * 60 * 1000;

const INITIAL_LOCALIZATION_RETRY_DELAY_MS = 5000;
const MAX_LOCALIZATION_RETRY_DELAY_MS = 60000;

const INITIAL_SESSION_RETRY_DELAY_MS = 2000;
const MAX_SESSION_RETRY_DELAY_MS = 60000;

const REQUEST_TIMEOUT_MS = 15000;
// The refresh rotates the cookie, and the host forgives one reuse for 60 s: a lost answer has to be
// retried inside that window rather than abandoned early and then spent twice.
const REFRESH_REQUEST_TIMEOUT_MS = 30000;

const DEVICE_ID_KEY = 'md.device.web-client.id';
const DEVICE_SECRET_KEY = 'md.device.web-client.secret';
const DEVICE_CLIENT_TYPE = 'web-client';
const DEVICE_CLIENT_SETTINGS_KEY = 'md.device.web-client.settings-button-hidden';

const TREE_GESTURE_TYPES: readonly string[] = [
  WidgetType.ActionButton,
  WidgetType.Slider,
  WidgetType.Countdown,
  WidgetType.Stopwatch,
];

const PRESS_EVENT_BY_TRIGGER: { readonly [triggerType: string]: string | undefined } = {
  onShortPress: 'press',
  onLongPress: 'long-press',
  onDoublePress: 'double-press',
};

export interface SignInResult {
  ok: boolean;
  message?: string;
}

export interface ClientOptions {
  requiredScope?: AuthScope | null;

  readHash?(): string;
  clearHash?(): void;

  lockEnvironment?: CrossTabLockEnvironment;

  appearance?: AppearanceSink;

  requestTimeoutMs?(method: string, path: string): number | undefined;

  openWindow?: OpenWindow;
}

export interface AppearanceSink {
  applyFromHost(mode: ThemeMode | undefined, accent: string | undefined, fontFamily?: string, theme?: unknown): void;
}

function defaultRequestTimeoutMs(method: string, path: string): number {
  return method === 'POST' && path === '/api/auth/refresh' ? REFRESH_REQUEST_TIMEOUT_MS : REQUEST_TIMEOUT_MS;
}

function defaultReadHash(): string {
  return window.location.hash;
}

function defaultClearHash(): void {
  // replaceState, not a navigation: the credential has to leave the address bar without adding a
  // history entry a Back gesture could return to.
  window.history.replaceState(null, '', window.location.pathname + window.location.search);
}

function readStored(key: string): string | null {
  try {
    return localStorage.getItem(key);
  } catch {
    return null;
  }
}

function writeStored(key: string, value: string): void {
  try {
    localStorage.setItem(key, value);
  } catch {
    // A client with no storage signs in as a new device every time, which still works.
  }
}

function removeStored(key: string): void {
  try {
    localStorage.removeItem(key);
  } catch {
    // Nothing was stored where storage is refused.
  }
}

export class Client {
  readonly app = new AppState();
  readonly deck = new DeckState();
  readonly localization = new LocalizationCatalog();
  readonly sessions = new UiSessionStore();
  readonly widgetSessions: WidgetSessions;
  readonly hostLock: HostLock;
  private readonly deviceScreenSaverStore: WritableStore<DeviceScreenSaverChangedEvent> =
    store<DeviceScreenSaverChangedEvent>({ enabled: false, idleSeconds: 0 });
  readonly deviceScreenSaver: ReadableStore<DeviceScreenSaverChangedEvent> = this.deviceScreenSaverStore;
  private readonly deviceClientSettingsStore: WritableStore<DeviceClientSettingsChangedEvent> =
    store<DeviceClientSettingsChangedEvent>({ settingsButtonHidden: readStored(DEVICE_CLIENT_SETTINGS_KEY) === 'true' });
  readonly deviceClientSettings: ReadableStore<DeviceClientSettingsChangedEvent> = this.deviceClientSettingsStore;
  private readonly screenSaverRequestStore: WritableStore<number> = store<number>(0);
  readonly screenSaverRequests: ReadableStore<number> = this.screenSaverRequestStore;
  readonly executionFeedback = new ExecutionFeedback(
    this.localization,
    () => this.translate(ClientAppStrings.Errors.Folder.ActionRunFailed));
  readonly http: HttpClient;
  readonly connection: UiConnection;
  readonly links: LinkOpener;
  readonly companionDevice: CompanionDevice;
  readonly modal: WritableStore<UiModalOpenedEvent | null> = store<UiModalOpenedEvent | null>(null);
  readonly notifications = new NotificationFeed((type, payload) => this.connection.request(type, payload));
  private readonly reopenableSessionStore: WritableStore<{ sessionId: string } | null> =
    store<{ sessionId: string } | null>(null);
  readonly reopenableSessions: ReadableStore<{ sessionId: string } | null> = this.reopenableSessionStore;
  private readonly endedSessionStore: WritableStore<{ sessionId: string; code?: string } | null> =
    store<{ sessionId: string; code?: string } | null>(null);
  readonly endedSessions: ReadableStore<{ sessionId: string; code?: string } | null> = this.endedSessionStore;
  private readonly folderViewCatalogStore: WritableStore<readonly string[]> = store<readonly string[]>([]);
  readonly folderViewCatalog: ReadableStore<readonly string[]> = this.folderViewCatalogStore;

  private readonly usernameStore: WritableStore<string | null> = store<string | null>(null);
  readonly signedInAs: ReadableStore<string | null> = this.usernameStore;

  private accessToken: string | undefined;
  private accessTokenExpiresAt: number | null = null;
  private scope: AuthScope | null = null;
  private readonly requiredScope: AuthScope | null;
  private readonly readHash: () => string;
  private readonly clearHash: () => void;
  private implicitlyTrusted = false;
  private refreshPromise: Promise<RefreshOutcome> | null = null;
  private readonly lockEnvironment: CrossTabLockEnvironment;
  private refreshTimer: ReturnType<typeof setTimeout> | null = null;
  private inAuthRequest = 0;
  private startupProfileId: string | null = null;
  private selectedProfileId: string | null = null;
  private hasConnected = false;
  private deckLoaded = false;
  private sessionRetryTimer: ReturnType<typeof setTimeout> | null = null;
  private sessionRetryDelayMs = INITIAL_SESSION_RETRY_DELAY_MS;
  private hostUnreachable = false;
  private reconnectedAfterRefresh = false;

  private deckMove = 0;

  private pendingNavigation: { folderId: string; token: string } | null = null;
  private lastReportedFolderId: string | null = null;
  private pollTimer: ReturnType<typeof setTimeout> | null = null;
  private probing = false;
  private localizationRetryTimer: ReturnType<typeof setTimeout> | null = null;
  private localizationRetryDelayMs = INITIAL_LOCALIZATION_RETRY_DELAY_MS;
  private recoveryPollIntervalMs = 2000;
  private recoveryWatchActive = false;

  private readonly appearance: AppearanceSink | null;

  private gridDefaults: ProfileGridDefaults = {};

  gridFor(folder: FolderGridSettings | null | undefined): ResolvedFolderGrid {
    return resolveFolderGrid(folder, this.gridDefaults, this.ancestorsOf(folder));
  }

  private ancestorsOf(folder: FolderGridSettings | null | undefined): FolderGridSettings[] {
    const start = folder as { id?: unknown; parentId?: unknown } | null | undefined;
    if (!start || typeof start.id !== 'string') return [];

    const folders = this.deck.folders.get();
    const chain: FolderGridSettings[] = [];
    const seen: { [id: string]: true } = {};
    seen[start.id] = true;

    let parentId = typeof start.parentId === 'string' ? start.parentId : null;
    while (parentId !== null && seen[parentId] !== true) {
      seen[parentId] = true;
      let parent: Folder | undefined;
      for (let index = 0; index < folders.length; index++) {
        if (folders[index].id === parentId) { parent = folders[index]; break; }
      }
      if (!parent) break;
      chain.push(parent);
      parentId = parent.parentId;
    }
    return chain;
  }

  constructor(private readonly baseUrl: () => string, clientId: string, options: ClientOptions = {}) {
    this.requiredScope = options.requiredScope === undefined ? null : options.requiredScope;
    this.readHash = options.readHash || defaultReadHash;
    this.clearHash = options.clearHash || defaultClearHash;
    this.lockEnvironment = options.lockEnvironment || browserLockEnvironment();
    this.appearance = options.appearance ?? null;

    this.http = new HttpClient({
      baseUrl,
      accessToken: () => this.accessToken,
      onUnauthorized: () => this.handleUnauthorized(),
      onForbidden: () => this.handleForbidden(),
      requestTimeoutMs: options.requestTimeoutMs ?? defaultRequestTimeoutMs,
    });

    this.links = new LinkOpener(options.openWindow);

    this.connection = new UiConnection({
      http: this.http,
      baseUrl,
      clientId,
      features: [UI_CLIENT_FEATURE_OPEN_URL],
      onUnauthorized: () => this.handleConnectionUnauthorized(),
    });

    this.companionDevice = new CompanionDevice(
      {
        request: (type, payload) => this.connection.request(type, payload),
        post: (path, body) => this.http.post(path, body),
      },
      this.links);

    this.widgetSessions = new WidgetSessions(this.connection, this.sessions);
    this.widgetSessions.onPressFailed(() => this.executionFeedback.report());
    this.sessions.onResyncNeeded(sessionId => this.resync(sessionId));
    this.hostLock = new HostLock(this.http);

    this.connection.state.subscribe(state => {
      if (state === 'connected') {
        // A deck that has painted outlives a later drop - see `screenFor`.
        this.app.set({ connected: true, deckRendered: true });
        // The host keeps no sessions across a socket, so they are asked for again rather than reused.
        this.widgetSessions.sync(this.deck.displayedWidgets);
        this.widgetSessions.forgetHidden(this.deck.displayedWidgets);
        // A lock or unlock that happened while the socket was down arrived as an event nobody
        // received, so the state is re-read rather than assumed.
        void this.hostLock.load();
        void this.loadDeviceScreenSaver();
        void this.loadDeviceClientSettings();
        void this.companionDevice.report();
        // Everything that changed while this client was away arrived as events nobody received, so a
        // reconnect re-reads the deck rather than trusting what is on screen. The first connect is not
        // one of those, unless `start()`'s own read never landed - a folder read that failed leaves
        // the socket's own connect handler as the only thing left to re-read it.
        if (this.hasConnected || !this.deckLoaded) {
          void this.loadDeck();
          // For the same reason as the lock state: an appearance change pushed while the socket was
          // down was pushed to nobody.
          void this.loadAppearance();
        }
        if (this.hasConnected) void this.loadLocalization();
        this.hasConnected = true;
        // A connect that followed a refresh-and-reconnect completed cleanly, so the next 401 on this
        // socket is a fresh occurrence rather than the same tight loop continuing.
        this.reconnectedAfterRefresh = false;
        // Tell the host what this deck shows right now: focus rules take their return-to baseline
        // from these reports, and a socket that was down swallowed any report sent while offline.
        this.reportFolder(true);
        return;
      }
      this.app.set({ connected: false });
      this.sessions.clear();
      this.widgetSessions.reset();
    });

    // A widget that appears needs a session; one that leaves should not keep the host pushing into it.
    const resync = () => {
      if (this.connection.state.get() === 'connected') {
        this.widgetSessions.sync(this.deck.displayedWidgets);
      }
    };
    this.deck.folders.subscribe(resync);
    this.deck.location.subscribe(resync);
    this.deck.location.subscribe(() => this.reportFolder(false));

    this.connection.onNotification((type, payload) => this.onNotification(type, payload));
  }

  watchForRecovery(intervalMs = 2000): () => void {
    this.recoveryPollIntervalMs = intervalMs;
    this.recoveryWatchActive = true;
    const stop = this.app.screen.subscribe(() => {
      if (this.shouldWatchForRecovery()) this.schedulePoll(intervalMs);
      else this.clearPoll();
    });

    if (this.shouldWatchForRecovery()) this.schedulePoll(intervalMs);

    return () => { this.recoveryWatchActive = false; stop(); this.clearPoll(); };
  }

  private shouldWatchForRecovery(): boolean {
    const screen = this.app.screen.get();
    return screen === 'setupRequired' || screen === 'keyRingLocked' || this.hostUnreachable;
  }

  private pollForRecoveryIfNeeded(): void {
    if (!this.recoveryWatchActive) return;
    if (this.shouldWatchForRecovery()) this.schedulePoll(this.recoveryPollIntervalMs);
  }

  private schedulePoll(intervalMs: number): void {
    if (this.pollTimer !== null || this.probing) return;
    this.pollTimer = setTimeout(() => {
      this.pollTimer = null;
      void this.probe().then(() => {
        if (this.shouldWatchForRecovery()) this.schedulePoll(intervalMs);
      });
    }, intervalMs);
  }

  private clearPoll(): void {
    if (this.pollTimer === null) return;
    clearTimeout(this.pollTimer);
    this.pollTimer = null;
  }

  async probe(): Promise<void> {
    if (this.probing) return;
    this.probing = true;
    this.hostUnreachable = false;
    try {
      const keyRing = await this.http.get<GetKeyRingStatusResponse>('/api/key-ring/status');
      if (keyRing.locked) {
        this.app.set({ keyRingLocked: true, probed: true });
        return;
      }
      this.app.set({ keyRingLocked: false });

      // Before anything else: a device nobody can type a password into may have been handed a
      // one-time credential by its setup. Spending it here means the ordinary path below finds an
      // established session instead of a sign-in form that will never be filled in.
      if (await this.tryRedeemEnrollment()) {
        this.app.set({ setupRequired: false, authenticated: true, probed: true });
        await this.start();
        return;
      }

      const auth = await this.http.get<AuthStatusResponse>('/api/auth/status');
      // `setupComplete`, not `setupRequired`: the host reports what is done, not what is missing.
      if (!auth.setupComplete) {
        this.app.set({ setupRequired: true, authenticated: false, probed: true });
        return;
      }
      this.app.set({ setupRequired: false });

      // `authenticated` alone is not enough to work with. A status that is merely cookie-authenticated
      // still holds no access token, and the socket ticket would go out without one; only the trusted
      // loopback transport is genuinely signed in without tokens. Everyone else proves it by spending
      // the refresh cookie, which is also what restores a session across a reload.
      let authenticated: boolean;
      if (auth.trusted) {
        this.implicitlyTrusted = true;
        this.scope = auth.scope || 'admin';
        this.usernameStore.set(auth.username || null);
        authenticated = true;
      } else {
        const outcome = await this.tryRefresh();
        if (outcome === 'unreachable') {
          // Not `probed: true` - a captive portal or a host that answers `/api/auth/status` but not
          // `/api/auth/refresh` must not present a login form nobody can get past with a still-good
          // cookie. `screenFor` stays on `'starting'`, which paints the same "still trying" panel the
          // catch below paints for an outright unreachable host.
          this.hostUnreachable = true;
          return;
        }
        authenticated = outcome === 'ok';
      }

      this.app.set({ authenticated, probed: true });
      if (authenticated) await this.start();
    } catch (error) {
      // An unreachable host is not a locked one and not a signed-out one: settle on the screen that
      // says "still trying" rather than inventing a reason. Not `probed: true` either - that would
      // paint the sign-in form, which a still-good session has no business being sent back to just
      // because the very first request of this probe never reached the host at all.
      if (isUnreachable(error)) {
        this.hostUnreachable = true;
        return;
      }
      this.app.set({ probed: true, authenticated: false });
    } finally {
      this.probing = false;
      this.pollForRecoveryIfNeeded();
    }
  }

  async signIn(username: string, password: string): Promise<SignInResult> {
    const request: LoginRequest = {
      username,
      password,
      scope: REQUESTED_SCOPE,
      device: this.deviceLoginInfo(),
    };

    let response: TokenResponse;
    try {
      response = await this.authRequest<TokenResponse>('/api/auth/login', request);
    } catch (error) {
      // The host's own problem text is not localized, so the catalogue answers instead.
      return this.signInFailure(error, ClientAppStrings.Auth.SignInFailed);
    }

    return this.completeSignIn(response);
  }

  async signInWithPairingCode(code: string): Promise<SignInResult> {
    const request: RedeemDeviceEnrollmentRequest = {
      token: code,
      device: this.deviceLoginInfo(),
    };

    let response: TokenResponse;
    try {
      response = await this.authRequest<TokenResponse>('/api/auth/device-enrollment/redeem', request);
    } catch (error) {
      return this.signInFailure(error, ClientAppStrings.Auth.PairingCodeInvalid);
    }

    return this.completeSignIn(response);
  }

  private signInFailure(error: unknown, refusedKey: string): SignInResult {
    if (error instanceof TransportError && error.status === 429) {
      return { ok: false, message: this.translate(ClientAppStrings.Auth.TooManyAttempts) };
    }
    if (error instanceof TransportError && error.status === 401) {
      return { ok: false, message: this.translate(refusedKey) };
    }
    return { ok: false, message: this.translate(ClientAppStrings.Auth.SignInFailed) };
  }

  private async completeSignIn(response: TokenResponse): Promise<SignInResult> {
    if (!this.adoptSession(response)) {
      return {
        ok: false,
        message: this.translate(typeof response?.accessToken === 'string'
          ? ClientAppStrings.Errors.Auth.NotAuthorized
          : ClientAppStrings.Auth.SignInFailed),
      };
    }

    this.app.set({ authenticated: true });
    await this.start();
    return { ok: true };
  }

  private adoptSession(response: TokenResponse): boolean {
    if (typeof response?.accessToken !== 'string') return false;

    this.applySession(response);
    if (!this.hasSufficientScope()) {
      this.clearSession();
      return false;
    }

    this.adoptDevice(response.device);
    return true;
  }

  async signOut(): Promise<void> {
    try {
      await this.authRequest('/api/auth/logout');
    } catch {
      // Nothing to recover: the session ends here regardless of what the host answered.
    }
    this.endSession();
  }

  async start(): Promise<void> {
    // Before the deck, because the deck is what needs it: a widget's text and the language its dates
    // are written in both come from here, and loading it afterwards paints everything twice.
    await Promise.all([this.loadLocalization(), this.loadAppearance()]);
    try {
      await this.loadDeck();
      this.deckLoaded = true;
    } catch {
      // A network hiccup here must not keep the client off the socket: the `connection.state`
      // handler re-reads the deck on the connect that follows, once `deckLoaded` says the first read
      // never landed.
    }
    this.connection.connect();
  }

  private async loadDeck(): Promise<void> {
    const move = ++this.deckMove;
    const profileId = await this.resolveProfile();
    const query = profileId === null ? '' : `?profileId=${encodeURIComponent(profileId)}`;
    const response = await this.http.get<GetFoldersResponse>(`/api/folders${query}`);
    // Superseded while the host was answering - a switch to another profile, or a newer reload.
    // Applying this now would put one profile's folders under another's grid.
    if (move !== this.deckMove) return;

    this.deck.load(foldersFromWire(response.folders));
  }

  private async resolveProfile(): Promise<string | null> {
    let profiles: IpcProfile[];
    try {
      const response = await this.http.get<GetProfilesResponse>('/api/profiles');
      profiles = (response.profiles || []).slice();
    } catch {
      return this.selectedProfileId;
    }

    const current = this.selectedProfileId;
    if (current !== null && Client.hasProfile(profiles, current)) {
      // Re-read rather than kept: a profile whose grid was edited while this client was away pushed
      // the event to nobody, and the deck came back drawing the shape it had before.
      this.rememberGridDefaults(profiles, current);
      return current;
    }
    if (profiles.length === 0) return null;

    profiles.sort((left, right) => left.order - right.order);
    const preferred = this.startupProfileId !== null && Client.hasProfile(profiles, this.startupProfileId)
      ? this.startupProfileId
      : profiles[0].id;
    this.selectedProfileId = preferred;
    this.rememberGridDefaults(profiles, preferred);
    return preferred;
  }

  private rememberGridDefaults(profiles: IpcProfile[], profileId: string): void {
    for (let index = 0; index < profiles.length; index++) {
      if (profiles[index].id !== profileId) continue;

      const profile = profiles[index];
      this.gridDefaults = {
        columns: profile.defaultColumns,
        rows: profile.defaultRows,
        spacing: profile.defaultWidgetSpacing,
        borderRadius: profile.defaultWidgetBorderRadius,
        emptyCellStyle: emptyCellStyleFromWire(profile.defaultEmptyCellStyle),
        shadows: profile.defaultWidgetShadows,
      };
      return;
    }
  }

  private navigateTo(folderId: string, profileId: string | null, navigationToken: string | null): void {
    if (profileId === null || profileId === this.selectedProfileId) {
      this.deckMove++;
      this.pendingNavigation = navigationToken === null ? null : { folderId, token: navigationToken };
      this.deck.openFolder(folderId);
      return;
    }

    void this.switchProfile(profileId, folderId, navigationToken);
  }

  private async switchProfile(
    profileId: string, folderId: string, navigationToken: string | null): Promise<void> {
    const move = ++this.deckMove;

    let profiles: IpcProfile[];
    let folders: Folder[];
    try {
      // Independent reads: a wall-mounted tablet pays the round trips serially otherwise.
      const answers = await Promise.all([
        this.http.get<GetProfilesResponse>('/api/profiles'),
        this.http.get<GetFoldersResponse>(`/api/folders?profileId=${encodeURIComponent(profileId)}`),
      ]);
      profiles = answers[0].profiles || [];
      folders = foldersFromWire(answers[1].folders);
    } catch {
      this.openLoadedFolder(folderId, navigationToken, move);
      return;
    }

    // Superseded while the host was answering: a newer navigation, or a reconnect's reload, which
    // leaves the deck whole on the profile it was already showing. Nothing here is written - half of
    // this switch would be one profile's folders under another's grid, which is the bug itself.
    if (move !== this.deckMove) return;

    if (!Client.hasProfile(profiles, profileId) || folders.length === 0) {
      this.openLoadedFolder(folderId, navigationToken, move);
      return;
    }

    // The grid defaults before the deck: `load` notifies its subscribers inside the call, and the
    // repaint they run resolves every inheriting folder against whatever is set by then.
    this.selectedProfileId = profileId;
    this.rememberGridDefaults(profiles, profileId);
    this.pendingNavigation = navigationToken === null ? null : { folderId, token: navigationToken };
    this.deck.load(folders, folderId);
  }

  private openLoadedFolder(folderId: string, navigationToken: string | null, move: number): void {
    if (move !== this.deckMove || !this.deck.folder(folderId)) return;

    this.pendingNavigation = navigationToken === null ? null : { folderId, token: navigationToken };
    this.deck.openFolder(folderId);
  }

  private isOnDisplayedProfile(folder: IpcFolder): boolean {
    // An older host sends no profileId, and the unscoped fallback deck holds every profile.
    return !folder.profileId || this.selectedProfileId === null || folder.profileId === this.selectedProfileId;
  }

  private static hasProfile(profiles: { id: string }[], id: string): boolean {
    for (let index = 0; index < profiles.length; index++) {
      if (profiles[index].id === id) return true;
    }
    return false;
  }

  private async loadAppearance(): Promise<void> {
    if (this.appearance === null) return;
    try {
      const settings = await this.http.get<GetAppearanceSettingsResponse>('/api/settings/appearance');
      this.appearance.applyFromHost(settings.themeMode, settings.accentColor, settings.fontFamily, settings.theme);
    } catch {
      // The cached appearance stands rather than snapping back to the default.
    }
  }

  // A widget's or plugin's text has no bundled fallback (#833's slice), so a failed fetch here leaves
  // it painting `[[scope:key]]` until a retry catches up; the first attempt still returns promptly so
  // start()/signIn() never block on it.
  private async loadLocalization(): Promise<void> {
    try {
      this.localization.apply(await this.http.get<GetLocalizationResponse>('/api/localization'));
      this.clearLocalizationRetryTimer();
      this.localizationRetryDelayMs = INITIAL_LOCALIZATION_RETRY_DELAY_MS;
    } catch {
      this.scheduleLocalizationRetry();
    }
  }

  private scheduleLocalizationRetry(): void {
    if (this.localizationRetryTimer !== null) return;
    const delayMs = this.localizationRetryDelayMs;
    this.localizationRetryTimer = setTimeout(() => {
      this.localizationRetryTimer = null;
      void this.loadLocalization();
    }, delayMs);
    this.localizationRetryDelayMs = Math.min(delayMs * 2, MAX_LOCALIZATION_RETRY_DELAY_MS);
  }

  private clearLocalizationRetryTimer(): void {
    if (this.localizationRetryTimer === null) return;
    clearTimeout(this.localizationRetryTimer);
    this.localizationRetryTimer = null;
  }

  async executeTrigger(widgetId: string, triggerType: ActionButtonTriggerType, fromTile = false): Promise<void> {
    const widget = this.deck.widget(widgetId);
    if (!widget) return;

    // The types whose tree claims the press fire through the widget-tree event pipeline instead,
    // and would run their flows twice if they also came through here.
    if (TREE_GESTURE_TYPES.includes(widget.type)) {
      const pressEvent = PRESS_EVENT_BY_TRIGGER[triggerType];
      if (pressEvent && (fromTile || this.widgetSessions.treeFor(widgetId) === undefined)) {
        this.widgetSessions.pressWithoutNode(widgetId, pressEvent);
      } else if (
        !pressEvent
        && this.widgetSessions.treeFor(widgetId) === undefined
        && hasRunnableFlow((widget.data as { flows?: unknown }).flows, triggerType)
      ) {
        this.widgetSessions.failHalfGesture(widgetId);
      }
      return;
    }

    const flows = (widget.data as { flows?: ActionFlow[] }).flows;
    if (Array.isArray(flows)) {
      const navigation = resolveLocalDeckNavigation(flows, triggerType);
      if (navigation) {
        // A change-folder naming a folder this deck does not hold is a jump into another profile,
        // which is the host's to answer: resolved here it would open a folder that is not loaded.
        if (navigation.command !== 'changeTo' || this.deck.folder(navigation.folderId)) {
          this.deckMove++;
          if (navigation.command === 'changeTo') this.deck.openFolder(navigation.folderId);
          else if (navigation.command === 'parent') this.deck.parent();
          else this.deck.back();
          return;
        }
      } else if (triggerType !== 'onShortPress') {
        // A short press always reaches the host, which runs the widget type's default action when no
        // Short Press flow of the widget's own would run anything.
        const flow = findFlowForTrigger(flows, triggerType);
        if (!flow || flow.children.length === 0) return;
      }
    }

    // One tap fires the tile's whole lifecycle - onTouchStart, then onTouchEnd and onShortPress - so
    // only the gesture the person actually performed reports a refusal. Reporting the lifecycle too
    // would say the same thing three times for one press of an unconfigured tile, whose data carries
    // no flows to have returned above.
    const gesture = triggerType === 'onShortPress' || triggerType === 'onLongPress' || triggerType === 'onDoublePress';

    let response: ExecuteActionButtonTriggerResponse;
    try {
      response = await this.http.post<ExecuteActionButtonTriggerResponse>('/api/actions/execute', {
        widgetId,
        folderId: widget.folderId || this.deck.location.get().folderId,
        triggerType,
        clientId: this.connection.clientId,
      });
    } catch {
      // The deck stays exactly as it was, but a press that never reached the host is still a press
      // that did nothing, and saying nothing reads as if it worked.
      if (gesture) this.executionFeedback.report();
      return;
    }

    // `Accepted` is not an outcome - the run outlived the host's response bound and reports itself
    // later on a pushed ActionExecutionStatusEvent - and the host sends it as a success. Every other
    // answer is final here, which is why a bare `success: false` has to count too: an older host
    // reports a failure without naming a status.
    if (gesture && (isFailureExecutionStatus(response?.status) || response?.success === false)) {
      this.executionFeedback.report(response?.error);
    }
  }

  completeModal(modalId: string, cancelled: boolean, value?: unknown): void {
    void this.connection.request('CompleteUiModal', [{ modalId, cancelled, value }])
      .catch(() => undefined);
    // A modal cancelled because another replaced it must not take the new one out of the store.
    if (this.modal.get()?.modalId === modalId) this.modal.set(null);
  }

  private loadDeviceScreenSaver(): Promise<void> {
    return this.connection.request<DeviceScreenSaverChangedEvent>('GetDeviceScreenSaver', []).then(
      settings => {
        if (settings) {
          this.applyDeviceScreenSaver(settings.enabled === true,
            typeof settings.idleSeconds === 'number' ? settings.idleSeconds : 0);
        }
      },
      () => undefined);
  }

  // A re-read on reconnect that changes nothing must not read as a change: every subscriber treats one
  // as a reason to start the idle countdown over.
  private applyDeviceScreenSaver(enabled: boolean, idleSeconds: number): void {
    const current = this.deviceScreenSaverStore.get();
    if (current.enabled === enabled && current.idleSeconds === idleSeconds) return;
    this.deviceScreenSaverStore.set({ enabled, idleSeconds });
  }

  private loadDeviceClientSettings(): Promise<void> {
    return this.connection.request<GetDeviceClientSettingsResponse>('GetDeviceClientSettings', []).then(
      settings => {
        if (settings) this.applyDeviceClientSettings(settings.settingsButtonHidden === true);
      },
      () => undefined);
  }

  setSettingsButtonHidden(hidden: boolean): Promise<boolean> {
    const request: SetDeviceClientSettingsRequest = { settingsButtonHidden: hidden };
    return this.connection.request<SetDeviceClientSettingsResponse>('SetDeviceClientSettings', [request]).then(
      response => response !== undefined && response !== null && response.success === true,
      () => false);
  }

  private applyDeviceClientSettings(settingsButtonHidden: boolean): void {
    if (settingsButtonHidden) writeStored(DEVICE_CLIENT_SETTINGS_KEY, 'true');
    else removeStored(DEVICE_CLIENT_SETTINGS_KEY);
    if (this.deviceClientSettingsStore.get().settingsButtonHidden === settingsButtonHidden) return;
    this.deviceClientSettingsStore.set({ settingsButtonHidden });
  }

  translate(qualifiedKey: string, args?: Record<string, unknown>): string {
    const separator = qualifiedKey.indexOf(':');
    if (separator < 0) return `[[${qualifiedKey}]]`;
    return this.localization.translate(
      qualifiedKey.slice(0, separator), qualifiedKey.slice(separator + 1), args);
  }

  async resume(): Promise<void> {
    if (this.implicitlyTrusted) return;
    if (!this.app.conditions.get().authenticated) return;
    if (!this.isAccessTokenExpiringSoon()) return;

    const outcome = await this.tryRefresh();
    if (outcome === 'invalid') this.endSession();
    else if (outcome === 'unreachable') this.scheduleSessionRetry();
  }

  private isAccessTokenExpiringSoon(): boolean {
    if (this.accessTokenExpiresAt === null) return true;
    return Date.now() >= this.accessTokenExpiresAt - REFRESH_LEEWAY_SECONDS * 1000;
  }

  private async authRequest<T>(path: string, body?: unknown): Promise<T> {
    this.inAuthRequest++;
    try {
      return await this.http.post<T>(path, body);
    } finally {
      this.inAuthRequest--;
    }
  }

  private async handleUnauthorized(): Promise<boolean> {
    if (this.implicitlyTrusted || this.inAuthRequest > 0) return false;

    const outcome = await this.tryRefresh();
    if (outcome === 'invalid') {
      if (this.app.conditions.get().authenticated) this.endSession();
      return false;
    }
    if (outcome === 'unreachable') { this.scheduleSessionRetry(); return false; }
    return true;
  }

  // Attach is idempotent and always pushes a fresh snapshot, which is what a patch that could not
  // apply needs. A dropped socket already cleared the store, so its rejection is left alone.
  private resync(sessionId: string): void {
    this.connection.request<{ accepted?: boolean; code?: string }>('AttachUiSession', [{ sessionId }]).then(
      response => {
        if (!response || response.accepted !== true) this.resyncFailed(sessionId, response?.code);
      },
      () => this.resyncFailed(sessionId, undefined));
  }

  private resyncFailed(sessionId: string, code: string | undefined): void {
    if (!this.sessions.has(sessionId)) return;
    // A rejected request does not prove the host dropped the session, so it is closed before a
    // replacement is opened rather than left attached and streaming.
    void this.connection.request('CloseUiSession', [sessionId]).catch(() => undefined);
    this.sessionEnded(sessionId, true, code);
  }

  private sessionEnded(sessionId: string, reopenable: boolean, code: string | undefined): void {
    this.sessions.invalidated(sessionId);
    this.widgetSessions.sessionClosed(sessionId);
    // The widget is still on the deck, so it needs a session again.
    this.widgetSessions.sync(this.deck.displayedWidgets);
    if (reopenable) this.reopenableSessionStore.set({ sessionId });
    this.endedSessionStore.set({ sessionId, code });
  }

  private handleForbidden(): void {
    if (this.implicitlyTrusted || !this.app.conditions.get().authenticated) return;
    if (!this.hasSufficientScope()) this.endSession();
  }

  private async handleConnectionUnauthorized(): Promise<boolean> {
    if (this.implicitlyTrusted) return false;

    const outcome = await this.tryRefresh();
    if (outcome === 'invalid') { this.endSession(); return true; }
    if (outcome === 'unreachable') { this.scheduleSessionRetry(); return false; }

    // A ticket refused again right after a refresh-and-reconnect is not a stale credential any more
    // - it is the host rejecting a fresh one, which reconnecting immediately would spin against once
    // per socket attempt with no backoff at all. Taking ownership here (returning true) keeps this
    // connection's own fixed-interval retry from also firing; the session retry's backoff is what
    // eventually tries again, via `reconnectNow()`.
    if (this.reconnectedAfterRefresh) { this.scheduleSessionRetry(); return true; }

    this.reconnectedAfterRefresh = true;
    this.connection.connect();
    return true;
  }

  // One refresh at a time, in this page and across every tab of this origin. Two in flight rotate the
  // same cookie twice, and the host reads the second use of a rotated refresh token as theft and ends
  // this session. In-page single-flight cannot see the other tab, and / and /admin share this origin,
  // so there usually is one.
  private tryRefresh(): Promise<RefreshOutcome> {
    if (this.refreshPromise === null) {
      this.refreshPromise = runExclusively(
        REFRESH_LOCK_NAME,
        () => this.refreshOnce(),
        this.lockEnvironment,
      ).then(outcome => {
        this.refreshPromise = null;
        return outcome;
      }, () => {
        this.refreshPromise = null;
        // The lock itself failed, so the refresh was never attempted - which is the one thing this
        // is certain of, and exactly what `'unreachable'` means. Rethrowing instead would leave
        // every caller's timer unarmed: these timers are now the only thing keeping a still-good
        // session alive, and a session lost to a failed lock is the bug this class exists to avoid.
        return 'unreachable' as RefreshOutcome;
      });
    }
    return this.refreshPromise;
  }

  private async refreshOnce(): Promise<RefreshOutcome> {
    let response: TokenResponse;
    try {
      response = await this.authRequest<TokenResponse>('/api/auth/refresh');
    } catch (error) {
      return isUnreachable(error) ? 'unreachable' : 'invalid';
    }
    // A 2xx carrying no token is a captive portal answering in the host's place, not the host
    // refusing the session - the cookie was never actually asked.
    if (typeof response.accessToken !== 'string') return 'unreachable';

    this.applySession(response);
    if (!this.hasSufficientScope()) {
      this.clearSession();
      return 'invalid';
    }
    return 'ok';
  }

  private hasSufficientScope(): boolean {
    if (this.requiredScope === null) return true;
    return this.scope === 'admin' || this.scope === this.requiredScope;
  }

  private applySession(response: TokenResponse): void {
    this.accessToken = response.accessToken;
    this.scope = response.scope;
    this.usernameStore.set(response.username);
    // Set from every login and refresh, including the ones that carry no device at all: a session
    // that stopped being tied to a device has no startup profile either, and keeping the last one
    // would scope the deck to a profile this session was never assigned.
    this.startupProfileId = response.device && response.device.startupProfileId
      ? response.device.startupProfileId
      : null;
    this.accessTokenExpiresAt = Date.now() + response.expiresInSeconds * 1000;
    this.scheduleRefresh(response.expiresInSeconds);
  }

  private scheduleRefresh(expiresInSeconds: number): void {
    this.clearRefreshTimer();
    const untilRefresh = Math.max(
      (expiresInSeconds - REFRESH_LEEWAY_SECONDS) * 1000, MIN_REFRESH_DELAY_MS);
    const delayMs = Math.min(untilRefresh, MAX_REFRESH_DELAY_MS);
    this.refreshTimer = setTimeout(() => {
      this.refreshTimer = null;
      if (untilRefresh > delayMs) {
        this.scheduleRefresh(this.secondsUntilAccessTokenExpiry());
        return;
      }
      void this.tryRefresh().then(outcome => {
        if (!this.app.conditions.get().authenticated) return;
        if (outcome === 'invalid') this.endSession();
        else if (outcome === 'unreachable') this.scheduleSessionRetry();
      });
    }, delayMs);
  }

  private secondsUntilAccessTokenExpiry(): number {
    if (this.accessTokenExpiresAt === null) return 0;
    return Math.max((this.accessTokenExpiresAt - Date.now()) / 1000, 0);
  }

  private clearRefreshTimer(): void {
    if (this.refreshTimer === null) return;
    clearTimeout(this.refreshTimer);
    this.refreshTimer = null;
  }

  private scheduleSessionRetry(): void {
    if (this.sessionRetryTimer !== null) return;
    if (this.implicitlyTrusted || !this.app.conditions.get().authenticated) return;

    const delayMs = this.sessionRetryDelayMs;
    this.sessionRetryTimer = setTimeout(() => {
      this.sessionRetryTimer = null;
      void this.retrySession();
    }, delayMs);
    this.sessionRetryDelayMs = Math.min(delayMs * 2, MAX_SESSION_RETRY_DELAY_MS);
  }

  private async retrySession(): Promise<void> {
    if (this.implicitlyTrusted || !this.app.conditions.get().authenticated) return;

    const outcome = await this.tryRefresh();
    if (outcome === 'ok') {
      this.sessionRetryDelayMs = INITIAL_SESSION_RETRY_DELAY_MS;
      this.reconnectedAfterRefresh = false;
      this.connection.reconnectNow();
    } else if (outcome === 'invalid') {
      this.endSession();
    } else {
      this.scheduleSessionRetry();
    }
  }

  private clearSessionRetryTimer(): void {
    this.sessionRetryDelayMs = INITIAL_SESSION_RETRY_DELAY_MS;
    if (this.sessionRetryTimer === null) return;
    clearTimeout(this.sessionRetryTimer);
    this.sessionRetryTimer = null;
  }

  retryNow(): void {
    if (this.app.conditions.get().authenticated) {
      this.clearSessionRetryTimer();
      void this.retrySession();
      this.connection.replaceNow();
    } else if (this.hostUnreachable) {
      void this.probe();
    }
  }

  private reportFolder(isResync: boolean): void {
    if (this.connection.state.get() !== 'connected') return;
    const folderId = this.deck.location.get().folderId;
    if (folderId === null) return;
    if (!isResync && folderId === this.lastReportedFolderId) return;
    this.lastReportedFolderId = folderId;
    const pending = this.pendingNavigation;
    this.pendingNavigation = null;
    this.connection.request('ReportFolderChanged', {
      folderId,
      clientId: this.connection.clientId,
      navigationToken: pending !== null && pending.folderId === folderId ? pending.token : undefined,
      isResync,
    }).catch(() => undefined);
  }

  private endSession(): void {
    this.clearSession();
    this.applyDeviceClientSettings(false);
    this.widgetSessions.forgetAll();
    this.app.set({ authenticated: false, deckRendered: false });
    this.connection.disconnect();
  }

  private clearSession(): void {
    this.accessToken = undefined;
    this.accessTokenExpiresAt = null;
    this.scope = null;
    this.implicitlyTrusted = false;
    this.usernameStore.set(null);
    this.startupProfileId = null;
    this.selectedProfileId = null;
    this.hasConnected = false;
    this.deckLoaded = false;
    this.reconnectedAfterRefresh = false;
    // A popup belongs to the session that was shown it, and one left over a sign-in form would
    // swallow every press on it.
    this.notifications.clear();
    this.clearRefreshTimer();
    this.clearLocalizationRetryTimer();
    this.clearSessionRetryTimer();
  }

  private async tryRedeemEnrollment(): Promise<boolean> {
    const match = /(?:^|[#&])enroll=([^&]+)/.exec(this.readHash());
    if (!match) return false;

    this.clearHash();

    const request: RedeemDeviceEnrollmentRequest = {
      token: decodeURIComponent(match[1]),
      device: this.deviceLoginInfo(),
    };

    let response: TokenResponse;
    try {
      response = await this.authRequest<TokenResponse>('/api/auth/device-enrollment/redeem', request);
    } catch {
      // A spent or expired credential is not worth reporting: the ordinary path takes over and shows
      // whatever this device is actually entitled to.
      return false;
    }

    return this.adoptSession(response);
  }

  private deviceLoginInfo(): DeviceLoginInfo {
    const agent = collectUserAgentInfo();
    const deviceId = readStored(DEVICE_ID_KEY);
    const deviceSecret = readStored(DEVICE_SECRET_KEY);
    return {
      deviceId: deviceId === null ? undefined : deviceId,
      deviceSecret: deviceSecret === null ? undefined : deviceSecret,
      clientType: DEVICE_CLIENT_TYPE,
      proposedName: agent.proposedName,
      platform: agent.platform === null ? undefined : agent.platform,
      browser: agent.browser === null ? undefined : agent.browser,
      formFactor: agent.formFactor,
    };
  }

  private adoptDevice(credential: DeviceCredential | undefined): void {
    if (!credential || !credential.deviceId) return;
    writeStored(DEVICE_ID_KEY, credential.deviceId);
    // Only ever sent back when it was just minted; the stored one stands otherwise.
    if (credential.deviceSecret) writeStored(DEVICE_SECRET_KEY, credential.deviceSecret);
  }

  private onNotification(type: string, payload: unknown): void {
    const body = (payload ?? {}) as Record<string, unknown>;

    switch (type) {
      case 'FolderCreatedEvent':
      case 'FolderUpdatedEvent': {
        const folder = body['folder'] as IpcFolder | undefined;
        if (folder && this.isOnDisplayedProfile(folder)) this.deck.folderUpserted(folderFromWire(folder));
        break;
      }
      case 'FolderDeletedEvent':
        if (typeof body['folderId'] === 'string') this.deck.folderDeleted(body['folderId']);
        break;
      case 'FolderViewCatalogChangedEvent': {
        const views = Array.isArray(body['folderViews']) ? body['folderViews'] as Array<{ id?: unknown }> : [];
        const ids: string[] = [];
        for (let index = 0; index < views.length; index++) {
          const id = views[index] ? views[index].id : undefined;
          if (typeof id === 'string') ids.push(id);
        }
        this.folderViewCatalogStore.set(ids);
        break;
      }
      case 'ProfileUpdatedEvent': {
        // Most folders state no grid of their own and inherit the profile's, which this client
        // reads once while resolving the profile it starts on. Without this the deck went on
        // drawing the shape the profile had at connect time: changing the column count left every
        // inheriting folder - which is most of them - on the old one until a reload.
        const profile = body['profile'] as IpcProfile | undefined;
        if (profile && profile.id === this.selectedProfileId) {
          this.rememberGridDefaults([profile], profile.id);
          // Re-emits the folders so the deck re-resolves and repaints; the location is preserved.
          this.deck.load(this.deck.folders.get());
        }
        break;
      }
      case 'ProfileDeletedEvent':
        if (body['profileId'] === this.selectedProfileId && this.selectedProfileId !== null) {
          // Cleared rather than kept: if the profiles cannot be read, the unscoped deck beats an empty one.
          this.selectedProfileId = null;
          void this.loadDeck();
        }
        break;
      case 'WidgetCreatedEvent':
      case 'WidgetUpdatedEvent':
        if (typeof body['folderId'] === 'string' && body['widget']) {
          const widget = widgetFromWire(body['widget'] as never, body['folderId']);
          if (type === 'WidgetUpdatedEvent') this.widgetSessions.invalidate(widget.id);
          this.deck.widgetsUpserted(body['folderId'], [widget]);
        }
        break;
      case 'WidgetsUpdatedEvent':
        if (typeof body['folderId'] === 'string' && Array.isArray(body['widgets'])) {
          const folderId = body['folderId'];
          const widgets = (body['widgets'] as never[]).map(widget => widgetFromWire(widget, folderId));
          for (const widget of widgets) this.widgetSessions.invalidate(widget.id);
          this.deck.widgetsUpserted(folderId, widgets);
        }
        break;
      case 'WidgetStateInvalidatedEvent':
        if (typeof body['widgetId'] === 'string') this.widgetSessions.invalidate(body['widgetId']);
        break;
      case 'WidgetsCreatedEvent':
      case 'WidgetPositionsUpdatedEvent':
        if (typeof body['folderId'] === 'string' && Array.isArray(body['widgets'])) {
          const folderId = body['folderId'];
          this.deck.widgetsUpserted(
            folderId, (body['widgets'] as never[]).map(widget => widgetFromWire(widget, folderId)));
        }
        break;
      case 'WidgetDeletedEvent':
        if (typeof body['folderId'] === 'string' && typeof body['widgetId'] === 'string') {
          this.deck.widgetDeleted(body['folderId'], body['widgetId']);
        }
        break;
      case 'WidgetsDeletedEvent':
        if (typeof body['folderId'] === 'string' && Array.isArray(body['widgetIds'])) {
          const folderId = body['folderId'];
          for (const widgetId of body['widgetIds'] as string[]) {
            this.deck.widgetDeleted(folderId, widgetId);
          }
        }
        break;
      case 'UiSessionTreeUpdatedEvent': {
        // The tree arrives as a document - revision, surface, root - not as a bare node.
        const root = rootNodeOf(body['tree']);
        if (typeof body['sessionId'] === 'string' && typeof body['revision'] === 'number' && root) {
          this.sessions.treeUpdated(body['sessionId'], body['revision'], root);
        }
        break;
      }
      case 'UiSessionPatchedEvent':
        if (typeof body['sessionId'] === 'string') {
          this.sessions.patched(body['sessionId'], body['patch'] as never);
        }
        break;
      case 'UiSessionInvalidatedEvent':
      case 'UiSessionClosedEvent':
        if (typeof body['sessionId'] === 'string') {
          this.sessionEnded(
            body['sessionId'],
            type === 'UiSessionInvalidatedEvent' && body['retryable'] === true,
            typeof body['code'] === 'string' ? body['code'] : undefined);
        }
        break;
      case 'FolderNavigationEvent':
        // A deck action the host ran on this client's behalf; the client performs the move itself.
        switch (body['command']) {
          case 'changeTo':
            if (typeof body['folderId'] === 'string') {
              this.navigateTo(
                body['folderId'],
                typeof body['profileId'] === 'string' ? body['profileId'] : null,
                typeof body['navigationToken'] === 'string' ? body['navigationToken'] : null);
            }
            break;
          case 'parent':
            this.deckMove++;
            this.deck.parent();
            break;
          case 'back':
            this.deckMove++;
            this.deck.back();
            break;
          default:
            break;
        }
        break;
      case 'UiModalOpenedEvent':
        if (typeof body['modalId'] === 'string') {
          this.modal.set({ modalId: body['modalId'], title: body['title'] as never });
        }
        break;
      case 'UiOpenUrlEvent':
        this.links.open(body['url']);
        break;
      case 'NotificationShownEvent':
        if (body['notification']) this.notifications.shown(body['notification'] as ActiveNotification);
        break;
      case 'NotificationUpdatedEvent':
        if (body['notification']) this.notifications.updated(body['notification'] as ActiveNotification);
        break;
      case 'NotificationClosedEvent':
        if (typeof body['id'] === 'string') this.notifications.closed(body as unknown as NotificationClosedEvent);
        break;
      case 'ActiveNotificationsEvent':
        this.notifications.snapshot(body as unknown as ActiveNotificationsEvent);
        break;
      case 'AppearanceChangedEvent':
        // Pushed to every client the moment someone changes it, so a deck on a wall follows the
        // change without being reloaded.
        this.appearance?.applyFromHost(
          body['themeMode'] as ThemeMode | undefined,
          typeof body['accentColor'] === 'string' ? body['accentColor'] : undefined,
          typeof body['fontFamily'] === 'string' ? body['fontFamily'] : undefined,
          body['theme']);
        break;
      case 'LocalizationCultureChangedEvent':
      case 'LocalizationCatalogChangedEvent':
        // Both mean the same thing here: what this client holds is stale, so ask for it again.
        void this.loadLocalization();
        break;
      case 'CompanionCommandEvent':
        void this.companionDevice.handle(body as unknown as CompanionCommandEvent);
        break;
      case 'ShowDeviceScreenSaverEvent':
        this.screenSaverRequestStore.set(this.screenSaverRequestStore.get() + 1);
        break;
      case 'DeviceScreenSaverChangedEvent':
        this.applyDeviceScreenSaver(body['enabled'] === true,
          typeof body['idleSeconds'] === 'number' ? body['idleSeconds'] : 0);
        break;
      case 'DeviceClientSettingsChangedEvent':
        this.applyDeviceClientSettings(body['settingsButtonHidden'] === true);
        break;
      case 'DeviceSessionRevokedEvent':
        // Only ever pushed to the device being signed out. Treated as a lost session rather than a
        // dropped socket: reconnecting would only be refused, and the sign-in screen is the answer.
        if (this.app.conditions.get().authenticated) this.endSession();
        break;
      case 'ActionExecutionStatusEvent':
        // The only failure signal a widget whose tree claims the press ever gets, and the second
        // half of the REST path's own: a run that answered `Accepted` reports its real outcome here.
        if (isFailureExecutionStatus(body['status'] as ActionExecutionStatus | undefined)) {
          this.executionFeedback.report(body['error'] as { message?: LocalizedText } | undefined);
        }
        break;
      case 'HostLockStateChangedEvent':
        // Not the key ring. The host computer locking is a different thing from the key ring being
        // locked, and mapping one onto the other sent every client to the key-ring panel the moment
        // someone locked their desk.
        this.hostLock.apply({
          locked: body['locked'] === true,
          lockScreenEnabled: body['lockScreenEnabled'] === true,
          supported: body['supported'] === true,
        });
        break;
      default:
        break;
    }
  }
}
