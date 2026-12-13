import {
  activationClaim,
  activationFor,
  ClientAppStrings,
  emitsEvent,
  reloadFailedImages,
  renderWidgetGrid,
  UiComponentEvents,
  type GridWidget,
  type UiRenderHost,
  type WebClientTarget,
  type WidgetGridHandle,
} from '@macro-deck/runtime';
import { AppScreen } from './app-state';
import { Appearance } from './appearance';
import { Client } from './client';
import { DeckInput } from './deck-input';
import { DeckRepaintQueue } from './deck-repaint';
import { FolderView } from './folder-view';
import { IdleTimer, type IdleTimerClock } from './idle-timer';
import { ScreenSaver } from './screensaver';
import { ModalHost } from './modal';
import { NotificationDialogs } from './notification-dialogs';
import { NotificationToasts } from './notification-toasts';
import { BlockedLinkBanner } from './link-opener';
import { RenderingModeStore } from './rendering-mode';
import { IconResolutionStore } from './icon-resolution';
import { ServerClock } from './server-clock';
import { Fullscreen } from './fullscreen';
import { WakeLock } from './wake-lock';
import { createLoginForm } from './login';
import {
  createClientSettings,
  createEdgeSidebar,
  installEdgeSwipe,
  type ClientSettingsHandle,
  type IconResolutionSurface,
  type EdgeSidebarHandle,
  type EdgeSwipeHandle,
} from './settings';
import {
  createDeviceSetupWizard,
  createSetupBanner,
  DeviceSetupService,
  DismissibleHints,
  type DeviceSetupWizardHandle,
  type SetupBannerHandle,
} from './setup';
import { dismissAllToasts, mountToastHost, showToast } from './ui';
import type { Pwa } from './pwa';

type ScreenView = { screen: AppScreen; element: HTMLElement };

const RECONNECTING_OVERLAY_DELAY_MS = 4000;

export interface ShellServices {
  target: WebClientTarget;
  appearance: Appearance;
  rendering: RenderingModeStore;
  iconResolution?: IconResolutionStore;
  wakeLock: WakeLock;
  fullscreen?: Fullscreen;
  pwa: Pwa;
  clock: ServerClock;
  schedule?(callback: () => void): void;
  idleClock?: IdleTimerClock;
}

// The deck is built once and kept rather than rebuilt per screen change: a deck that has painted
// survives a dropped connection (see screenFor), and re-mounting would undo exactly that.
export class Shell {
  private readonly root: HTMLElement;
  private current: ScreenView | null = null;
  private grid: WidgetGridHandle | null = null;
  private deckHost: HTMLElement | null = null;
  private readonly modals: ModalHost;
  private readonly notificationToasts: NotificationToasts;
  private readonly blockedLinks: BlockedLinkBanner;
  private readonly notificationDialogs: NotificationDialogs;
  private readonly deckInput: DeckInput;
  private readonly deviceSetup: DeviceSetupService;
  private folderView: FolderView | null = null;
  private screenSaver: ScreenSaver | null = null;
  private readonly idleTimer: IdleTimer;
  private readonly settings: ClientSettingsHandle | null;
  private readonly sidebar: EdgeSidebarHandle | null;
  private edgeSwipe: EdgeSwipeHandle | null = null;
  private wizard: DeviceSetupWizardHandle | null = null;
  private setupBanner: SetupBannerHandle | null = null;
  private lockScreen: HTMLElement | null = null;
  private reconnectingPanel: HTMLElement | null = null;
  private reconnectingTimer: ReturnType<typeof setTimeout> | null = null;
  private wasConnected = false;
  private reconnectingDue = false;
  private readonly repaintQueue: DeckRepaintQueue;

  constructor(
    root: HTMLElement,
    private readonly client: Client,
    private readonly host: UiRenderHost,
    private readonly services: ShellServices,
  ) {
    this.root = root;
    this.root.className = 'wc-root';
    this.modals = new ModalHost(this.root, client, host);

    mountToastHost(this.root, {
      dismissLabel: client.translate(ClientAppStrings.Feedback.Dismiss),
    });
    this.notificationToasts = new NotificationToasts(client.notifications, client.localization);
    this.blockedLinks = new BlockedLinkBanner(client.links, key => client.translate(key));
    this.notificationDialogs = new NotificationDialogs(this.root, client.notifications, host);

    this.deckInput = new DeckInput(
      {
        widgets: () => this.client.deck.displayedWidgets,
        activateWidget: widgetId => this.activateFromInput(widgetId),
        triggerWidget: (widget: GridWidget) => {
          void this.client.executeTrigger(widget.id, 'onShortPress');
        },
        goBack: () => this.client.deck.back(),
        modalOpen: () => this.modals.isOpen()
          || this.notificationDialogs.isOpen()
          || (this.sidebar ? this.sidebar.isOpen() : false)
          || (this.settings ? this.settings.isOpen() : false),
        focusChanged: widgetId => {
          if (this.grid) this.grid.setFocusedWidget(widgetId);
        },
      },
      services.target.hardwareInput);

    this.repaintQueue = new DeckRepaintQueue({
      paintDeck: () => this.paintDeck(),
      paintWidget: widgetId => this.paintWidgetTile(widgetId),
    }, services.schedule);

    this.client.app.screen.subscribe(screen => { this.show(screen); this.paintOverlays(); });
    this.client.deck.folders.subscribe(() => this.paintDeck());
    this.client.deck.location.subscribe(() => {
      // A folder switch replaces the deck, so the cursor goes back to the start rather than landing
      // on whatever tile happens to be in the old position.
      this.deckInput.resetFocus();
      this.paintDeck();
    });
    this.client.sessions.onChange(sessionId => {
      if (sessionId === null) {
        this.repaintQueue.deck();
        return;
      }
      const widgetId = this.client.widgetSessions.widgetFor(sessionId);
      if (widgetId === undefined || !this.grid) {
        this.repaintQueue.deck();
        return;
      }
      if (!this.client.widgetSessions.isDisplayed(widgetId)) return;
      this.repaintQueue.widget(widgetId);
    });
    this.client.widgetSessions.onWidgetChanged(widgetId => {
      if (this.client.widgetSessions.isDisplayed(widgetId)) this.repaintQueue.widget(widgetId);
    });
    this.client.reopenableSessions.subscribe(lost => {
      if (lost !== null) this.folderView?.sessionLost(lost.sessionId);
    });
    this.client.folderViewCatalog.subscribe(viewIds => this.folderView?.catalogChanged(viewIds));
    this.client.hostLock.state.subscribe(() => this.paintOverlays());
    this.idleTimer = new IdleTimer(() => this.showScreenSaver(), document, services.idleClock);
    // Any change to the settings ends a showing screensaver: what it draws is fixed at open time.
    this.client.deviceScreenSaver.subscribe(() => {
      this.hideScreenSaver();
      this.armIdleTimer();
    });
    this.client.screenSaverRequests.subscribe(requests => {
      if (requests > 0 && this.client.app.screen.get() === 'deck' && !this.client.hostLock.showLockScreen()) {
        this.hideScreenSaver();
        this.showScreenSaver();
      }
    });
    this.client.companionDevice.screenSaver = {
      start: () => {
        if (this.client.app.screen.get() !== 'deck' || this.client.hostLock.showLockScreen()) return false;
        this.hideScreenSaver();
        this.showScreenSaver();
        return true;
      },
      stop: () => {
        this.hideScreenSaver();
        this.armIdleTimer();
      },
    };
    this.wasConnected = this.client.app.conditions.get().connected;
    this.client.app.conditions.subscribe(conditions => {
      this.onConnectedChanged(conditions.connected);
      this.armIdleTimer();
    });
    this.client.executionFeedback.failures.subscribe(failure => {
      if (failure !== null) showToast(failure.message, { kind: 'error' });
    });

    this.deviceSetup = new DeviceSetupService(client.http);
    this.settings = createClientSettings({
      client,
      appearance: services.appearance,
      renderingMode: services.rendering,
      iconResolution: services.iconResolution && iconResolutionSurface(services.iconResolution,
        () => this.client.deck.displayedWidgets.map(widget => widget.id)),
      wakeLock: services.wakeLock,
      fullscreen: services.fullscreen,
      settingsButton: {
        offered: () => {
          const screen = client.app.screen.get();
          return screen === 'connecting' || screen === 'deck';
        },
        connected: () => client.app.conditions.get().connected,
        get: () => client.deviceClientSettings.get().settingsButtonHidden,
        set: hidden => client.setSettingsButtonHidden(hidden),
        onChange: listener => {
          const stopSettings = client.deviceClientSettings.subscribe(() => listener());
          const stopConditions = client.app.conditions.subscribe(() => listener());
          return () => {
            stopSettings();
            stopConditions();
          };
        },
      },
      update: services.pwa.update,
      install: services.pwa.install,
      capabilities: services.target.capabilities,
      openDeviceSetup: () => this.openDeviceSetup(),
      loadNotices: async () => {
        const response = await client.http.fetchWithAuth('GET', '/api/system/third-party-notices.txt');
        if (!response.ok) throw new Error(`HTTP ${response.status}`);
        return response.text();
      },
    });
    if (this.settings !== null) this.root.appendChild(this.settings.element);
    const settings = this.settings;
    this.sidebar = settings === null ? null : createEdgeSidebar({
      container: this.root,
      translate: key => client.translate(key),
      openSettings: () => settings.open(),
    });
    this.client.deviceClientSettings.subscribe(() => this.paintSettingsEntry());

    if (services.target.capabilities.deviceSetupPrompts) {
      this.setupBanner = createSetupBanner({
        deviceSetup: this.deviceSetup,
        localization: client.localization,
        hints: new DismissibleHints(),
        onOpen: () => this.openDeviceSetup(),
      });
      this.root.appendChild(this.setupBanner.element);
      // Asked for once the client is signed in, which is the first moment the answer is meaningful.
      this.client.app.screen.subscribe(screen => {
        if (screen === 'deck') void this.deviceSetup.load();
      });
    }

    this.show(this.client.app.screen.get());
  }

  private openDeviceSetup(): void {
    this.wizard = createDeviceSetupWizard({
      deviceSetup: this.deviceSetup,
      localization: this.client.localization,
      pwaInstall: this.services.pwa.install,
    });
    this.root.appendChild(this.wizard.element);
  }

  private paintSettingsEntry(): void {
    if (this.settings === null || this.sidebar === null) return;
    const screen = this.client.app.screen.get();
    const hidden = (screen === 'connecting' || screen === 'deck')
      && this.client.deviceClientSettings.get().settingsButtonHidden;
    this.settings.setButtonHidden(hidden);
    if (hidden) {
      if (this.edgeSwipe === null) {
        const sidebar = this.sidebar;
        this.edgeSwipe = installEdgeSwipe({
          root: this.root,
          blocked: () => this.edgeSwipeBlocked(),
          onSwipe: () => sidebar.open(),
        });
      }
      return;
    }
    this.sidebar.close();
    if (this.edgeSwipe !== null) {
      this.edgeSwipe.destroy();
      this.edgeSwipe = null;
    }
  }

  private edgeSwipeBlocked(): boolean {
    return (this.screenSaver !== null && (this.screenSaver.isShowing() || this.screenSaver.isDismissing()))
      || this.client.hostLock.showLockScreen()
      || this.reconnectingPanel !== null
      || this.modals.isOpen()
      || this.notificationDialogs.isOpen()
      || (this.wizard !== null && this.wizard.element.parentNode !== null)
      || (this.settings !== null && this.settings.isOpen())
      || (this.sidebar !== null && this.sidebar.isOpen());
  }

  resize(): void {
    if (this.grid) this.grid.resize();
  }

  repaint(): void {
    this.paintDeck();
    this.paintOverlays();
    this.modals.repaint();
    this.notificationToasts.repaint();
    this.notificationDialogs.repaint();
    if (this.settings !== null) this.settings.repaint();
    if (this.sidebar !== null) this.sidebar.repaint();
    if (this.setupBanner !== null) this.setupBanner.repaint();
    if (this.wizard !== null) this.wizard.repaint();
  }

  private onConnectedChanged(connected: boolean): void {
    if (connected === this.wasConnected) return;
    this.wasConnected = connected;

    if (connected) {
      this.clearReconnectingTimer();
      this.reconnectingDue = false;
      // An icon whose request was refused while the socket was down keeps the same URL, so a repaint
      // alone never asks for it again.
      reloadFailedImages(this.root);
      this.paintOverlays();
      return;
    }

    this.reconnectingTimer = setTimeout(() => {
      this.reconnectingTimer = null;
      this.reconnectingDue = true;
      this.paintOverlays();
      // An ordinary retry reconnects well inside this delay, so only a disconnection that outlives
      // it is worth telling anyone about at all.
    }, RECONNECTING_OVERLAY_DELAY_MS);
  }

  private clearReconnectingTimer(): void {
    if (this.reconnectingTimer === null) return;
    clearTimeout(this.reconnectingTimer);
    this.reconnectingTimer = null;
  }

  private paintOverlays(): void {
    if (this.client.hostLock.showLockScreen()) {
      this.removeReconnectingPanel();
      this.hideScreenSaver();
      this.paintLockScreen();
      return;
    }
    this.removeLockScreen();
    this.armIdleTimer();

    // Only over a deck: a sign-out disconnects the socket too, and a "reconnecting" panel over the
    // sign-in form would be both wrong and impossible to get past.
    const overDeck = this.client.app.screen.get() === 'deck';
    if (overDeck && this.reconnectingDue && !this.client.app.conditions.get().connected) {
      this.paintReconnectingPanel();
    } else {
      this.removeReconnectingPanel();
    }
  }

  private paintLockScreen(): void {
    this.hideVideoStreamsBehind('lock', true);
    if (this.sidebar !== null) this.sidebar.close();
    if (!this.lockScreen) {
      this.lockScreen = document.createElement('div');
      this.lockScreen.className = 'wc-lock-screen';
      // Announced rather than merely drawn: someone using a screen reader has no other way to know
      // the deck under it stopped being reachable.
      this.lockScreen.setAttribute('role', 'status');
      this.lockScreen.setAttribute('aria-live', 'polite');
      this.root.appendChild(this.lockScreen);
    }

    this.lockScreen.textContent = '';
    this.lockScreen.appendChild(panel(
      this.client.translate(ClientAppStrings.WebClient.Lock.Title),
      this.client.translate(ClientAppStrings.WebClient.Lock.Body)));
  }

  private removeLockScreen(): void {
    this.hideVideoStreamsBehind('lock', false);
    if (!this.lockScreen) return;
    this.lockScreen.remove();
    this.lockScreen = null;
  }

  private paintReconnectingPanel(): void {
    if (!this.reconnectingPanel) {
      this.reconnectingPanel = document.createElement('div');
      this.reconnectingPanel.className = 'wc-reconnecting';
      // Same reason as the lock screen: the deck under it goes quiet with no other signal at all.
      this.reconnectingPanel.setAttribute('role', 'status');
      this.reconnectingPanel.setAttribute('aria-live', 'polite');
      this.root.appendChild(this.reconnectingPanel);
    }

    this.reconnectingPanel.textContent = '';
    this.reconnectingPanel.appendChild(panel(
      this.client.translate(ClientAppStrings.WebClient.Reconnecting.Title),
      this.client.translate(ClientAppStrings.WebClient.Reconnecting.Body)));
  }

  private removeReconnectingPanel(): void {
    if (!this.reconnectingPanel) return;
    this.reconnectingPanel.remove();
    this.reconnectingPanel = null;
  }

  private show(screen: AppScreen): void {
    if (this.current && this.current.screen === screen) return;

    if (this.current) this.current.element.remove();
    const element = screen === 'deck' ? this.deckElement() : this.messageFor(screen);
    this.root.appendChild(element);
    this.current = { screen, element };
    if (screen !== 'deck') this.root.style.background = '';

    // The lock is held only while a deck is actually on screen; the preference outlives the screen.
    this.services.wakeLock.setGate(screen === 'deck');
    this.armIdleTimer();

    // Every standing confirmation is about the session that just ended, and leaving one over the
    // sign-in card shows the next person what the last one was doing.
    if (screen === 'signedOut') dismissAllToasts();

    // A dialog belongs to the screen it was opened over. Signing out from the settings panel used to
    // leave it standing on top of the sign-in card, where its backdrop swallowed every press: the
    // form was on screen, looked ready, and could not be signed in with.
    if (this.settings !== null) this.settings.close();
    if (this.sidebar !== null) this.sidebar.close();
    this.paintSettingsEntry();

    if (screen === 'deck') this.paintDeck();
  }

  private messageFor(screen: AppScreen): HTMLElement {
    const t = (key: string) => this.client.translate(key);

    switch (screen) {
      case 'keyRingLocked':
        return panel('Macro Deck', t(ClientAppStrings.KeyRing.Unlock.WebClient));
      case 'setupRequired':
        return panel('Macro Deck', t(ClientAppStrings.WebClient.Setup.Body));
      case 'signedOut':
        return createLoginForm(this.client).element;
      default:
        return panel('Macro Deck', t(ClientAppStrings.WebClient.Connecting));
    }
  }

  private deckElement(): HTMLElement {
    if (!this.deckHost) {
      this.deckHost = document.createElement('div');
      this.deckHost.className = 'wc-deck';
    }
    return this.deckHost;
  }

  private paintDeck(): void {
    // `document.contains` rather than `node.isConnected`, which is Safari 10: on iOS 9 the
    // property is simply undefined, so the guard read as "not connected" and returned before
    // the grid was ever created. A blank deck with no error anywhere (issue #829).
    if (!this.deckHost || !document.contains(this.deckHost)) return;

    const folder = this.client.deck.currentFolder;

    // A folder a provider draws is not a grid, and drawing it as one showed an empty deck: the grid
    // is simply the only view this client knew how to render.
    if (folder && FolderView.isProviderView(folder.viewId)) {
      this.showFolderView(folder.id);
      return;
    }
    this.hideFolderView();

    // Resolved rather than read off the folder: a folder usually states none of this, and its profile
    // is where the deck's shape actually lives.
    const grid = this.client.gridFor(folder);
    // No outer margin. The grid already reserves a border of its own - `computeCellDimensions`
    // gives it a padding equal to the gap between widgets, so the deck is framed as evenly as it is
    // spaced - and the default 16px sat on top of that as a second, unscaled border. A client that
    // owns the whole display wants the first one only.
    const geometry = { cols: grid.cols, rows: grid.rows, spacing: grid.spacing, outerMargin: 0 };
    if (!this.grid) {
      this.grid = renderWidgetGrid(this.deckHost, {
        host: this.host,
        onWidgetEvent: (widgetId, node, name, data) =>
          this.client.widgetSessions.sendEvent(widgetId, node.id, name, data),
        onWidgetTrigger: (widgetId, triggerType) =>
          void this.client.executeTrigger(widgetId, triggerType, true),
        geometry,
        borderRadius: grid.borderRadius,
        emptyCellStyle: grid.emptyCellStyle,
        shadows: grid.shadows,
      });
    }

    // Re-applied on every paint, not only at creation: a folder carries its own grid size, corner
    // radius and background, so walking into one keeps the previous folder's otherwise.
    this.grid.configure(geometry, grid.borderRadius, grid.emptyCellStyle);
    this.grid.setShadows(grid.shadows);
    // Never on the grid as well: a translucent colour would stack there.
    this.root.style.background = folder && folder.background ? folder.background : '';
    this.grid.setFocusedWidget(this.deckInput.focusedWidgetId());

    this.grid.update(
      this.client.deck.displayedWidgets,
      widgetId => this.client.widgetSessions.treeFor(widgetId));
  }

  private activateFromInput(widgetId: string): boolean {
    const sessions = this.client.widgetSessions;
    const claim = activationClaim(sessions.treeFor(widgetId), this.grid?.tileBox(widgetId) ?? null);
    if (claim === 'absorbed') return true;

    this.grid?.flashPressed(widgetId);
    if (claim === 'none') return false;

    const node = claim.node;
    const activation = activationFor(node);
    if (activation !== null) {
      sessions.sendEvent(widgetId, node.id, activation.name, activation.payload);
      return true;
    }
    for (const name of [UiComponentEvents.PressStart, UiComponentEvents.PressEnd, UiComponentEvents.Press]) {
      if (emitsEvent(node, name)) sessions.sendEvent(widgetId, node.id, name);
    }
    return true;
  }

  private paintWidgetTile(widgetId: string): boolean {
    if (!this.grid) return false;
    return this.grid.updateWidget(widgetId);
  }

  private showFolderView(folderId: string): void {
    this.root.style.background = '';
    if (this.grid) {
      this.grid.destroy();
      this.grid = null;
    }

    if (this.folderView === null) {
      this.folderView = new FolderView({
        connection: this.client.connection,
        sessions: this.client.sessions,
        localization: this.client.localization,
        host: this.host,
        folderViewIds: () => this.client.folderViewCatalog.get(),
        canGoBack: () => this.client.deck.canGoBack,
        onBack: () => this.client.deck.back(),
      });
      (this.deckHost as HTMLElement).appendChild(this.folderView.element);
    }

    this.folderView.open(folderId);
    this.folderView.paint();
  }

  private hideFolderView(): void {
    if (this.folderView === null) return;
    this.folderView.destroy();
    this.folderView = null;
  }

  private armIdleTimer(): void {
    const settings = this.client.deviceScreenSaver.get();
    const canShow = this.client.app.screen.get() === 'deck'
      && this.client.app.conditions.get().connected
      && !this.client.hostLock.showLockScreen();

    if (!canShow) {
      this.idleTimer.configure(null);
      this.hideScreenSaver();
      return;
    }
    if (!settings.enabled || settings.idleSeconds <= 0) {
      this.idleTimer.configure(null);
      return;
    }
    if (this.screenSaver !== null && this.screenSaver.isShowing()) return;
    this.idleTimer.configure(settings.idleSeconds * 1000);
  }

  private showScreenSaver(): void {
    if (this.screenSaver === null) {
      this.screenSaver = new ScreenSaver({
        connection: this.client.connection,
        sessions: this.client.sessions,
        localization: this.client.localization,
        host: this.host,
        onDismiss: () => {
          this.services.wakeLock.setForced(false);
          this.hideVideoStreamsBehind('screensaver', false);
          this.armIdleTimer();
        },
      });
      this.root.appendChild(this.screenSaver.element);
    }
    this.idleTimer.configure(null);
    if (this.sidebar !== null) this.sidebar.close();
    this.services.wakeLock.setForced(true);
    this.hideVideoStreamsBehind('screensaver', true);
    this.screenSaver.show();
  }

  private hideScreenSaver(): void {
    if (this.screenSaver === null) return;
    this.screenSaver.hide();
    this.services.wakeLock.setForced(false);
    this.hideVideoStreamsBehind('screensaver', false);
  }

  private hideVideoStreamsBehind(reason: string, hidden: boolean): void {
    const client = this.host.videoStreams?.()?.client;
    if (!client) return;
    client.surface('deck').setHidden(reason, hidden);
    client.surface('modal').setHidden(reason, hidden);
  }

}

function panel(title: string, detail: string): HTMLElement {
  const element = document.createElement('div');
  element.className = 'wc-panel';

  const logo = document.createElement('img');
  logo.className = 'wc-panel-logo';
  logo.src = './logo.png';
  logo.alt = '';
  element.appendChild(logo);

  const heading = document.createElement('h1');
  heading.className = 'wc-panel-title';
  heading.textContent = title;
  element.appendChild(heading);

  const body = document.createElement('p');
  body.className = 'wc-panel-detail';
  body.textContent = detail;
  element.appendChild(body);

  return element;
}

function iconResolutionSurface(store: IconResolutionStore, displayedWidgetIds: () => string[]): IconResolutionSurface {
  return {
    get: () => store.get(),
    set: resolution => store.set(resolution),
    onChange: listener => {
      const offPreference = store.onChange(listener);
      const offObserved = store.onObservedChange(listener);
      return () => {
        offPreference();
        offObserved();
      };
    },
    inUse: () => store.observedRange(displayedWidgetIds()),
  };
}
