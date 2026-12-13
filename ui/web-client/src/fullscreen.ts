export interface FullscreenBackend {
  active(): boolean;
  request(): Promise<void>;
  exit(): Promise<void>;
  onChange(listener: () => void): () => void;
}

interface FullscreenDocument {
  fullscreenEnabled?: boolean;
  fullscreenElement?: Element | null;
  exitFullscreen?: () => Promise<void> | void;
  webkitFullscreenEnabled?: boolean;
  webkitFullscreenElement?: Element | null;
  webkitExitFullscreen?: () => void;
}

interface FullscreenRoot {
  requestFullscreen?: () => Promise<void> | void;
  webkitRequestFullscreen?: () => void;
}

interface FullscreenApi {
  changeEvent: string;
  errorEvent: string;
  element(): Element | null | undefined;
  request(): Promise<void> | void;
  exit(): Promise<void> | void;
}

const SETTLE_TIMEOUT_MS = 3000;

function fullscreenApi(doc: Document): FullscreenApi | null {
  const fsDoc = doc as unknown as FullscreenDocument;
  const root = doc.documentElement as unknown as FullscreenRoot;
  if (fsDoc.fullscreenEnabled === true && typeof root.requestFullscreen === 'function') {
    return {
      changeEvent: 'fullscreenchange',
      errorEvent: 'fullscreenerror',
      element: () => fsDoc.fullscreenElement,
      request: () => (root.requestFullscreen as () => Promise<void> | void).call(root),
      exit: () => (fsDoc.exitFullscreen as () => Promise<void> | void).call(doc),
    };
  }
  if (fsDoc.webkitFullscreenEnabled === true && typeof root.webkitRequestFullscreen === 'function') {
    return {
      changeEvent: 'webkitfullscreenchange',
      errorEvent: 'webkitfullscreenerror',
      element: () => fsDoc.webkitFullscreenElement,
      request: () => (root.webkitRequestFullscreen as () => void).call(root),
      exit: () => (fsDoc.webkitExitFullscreen as () => void).call(doc),
    };
  }
  return null;
}

export function browserFullscreenBackend(
  doc: Document | undefined = typeof document === 'undefined' ? undefined : document,
): FullscreenBackend | null {
  if (doc === undefined || doc.documentElement === null) return null;
  const api = fullscreenApi(doc);
  if (api === null) return null;

  const active = (): boolean => {
    const element = api.element();
    return element !== null && element !== undefined;
  };

  // The prefixed calls return nothing and report only through events, so every outcome is read from
  // the events; a timeout keeps a call that never reports from blocking the next attempt forever.
  const settle = (wantActive: boolean, call: () => Promise<void> | void): Promise<void> => {
    if (active() === wantActive) return Promise.resolve();
    return new Promise<void>((resolve, reject) => {
      let done = false;
      const finish = (error: Error | null): void => {
        if (done) return;
        done = true;
        doc.removeEventListener(api.changeEvent, onChange);
        doc.removeEventListener(api.errorEvent, onError);
        clearTimeout(timer);
        if (error === null) resolve();
        else reject(error);
      };
      const onChange = (): void => {
        if (active() === wantActive) finish(null);
      };
      const onError = (): void => finish(new Error('fullscreen refused'));
      const timer = setTimeout(() => finish(new Error('fullscreen timed out')), SETTLE_TIMEOUT_MS);
      doc.addEventListener(api.changeEvent, onChange);
      doc.addEventListener(api.errorEvent, onError);

      let result: Promise<void> | void;
      try {
        result = call();
      } catch (error) {
        finish(error instanceof Error ? error : new Error('fullscreen refused'));
        return;
      }
      if (result !== undefined && typeof result.then === 'function') {
        result.then(undefined, (error: unknown) => {
          finish(error instanceof Error ? error : new Error('fullscreen refused'));
        });
      }
    });
  };

  return {
    active: active,
    request: () => settle(true, () => api.request()),
    exit: () => settle(false, () => api.exit()),
    onChange: listener => {
      doc.addEventListener(api.changeEvent, listener);
      return () => doc.removeEventListener(api.changeEvent, listener);
    },
  };
}

export type FullscreenStatus = 'unsupported' | 'off' | 'active' | 'awaitingGesture' | 'denied';

export type Defer = (callback: () => void) => void;

const GESTURES = ['pointerup', 'touchend', 'click', 'keydown'];

const DEFER_TO_NEXT_TASK: Defer = callback => {
  setTimeout(callback, 0);
};

export class Fullscreen {
  private readonly storageKey: string;
  private status: FullscreenStatus;
  private preference: boolean;
  private requesting = false;
  private armed = false;
  private unloading = false;
  private classifying = false;
  private readonly listeners: Array<() => void> = [];
  private readonly stopBackend: () => void;

  constructor(
    clientType: string,
    private readonly backend: FullscreenBackend | null = browserFullscreenBackend(),
    private readonly defer: Defer = DEFER_TO_NEXT_TASK,
  ) {
    this.storageKey = `md.fullscreen.${clientType}.enabled`;
    this.preference = this.readPreference();

    if (backend === null) {
      this.status = 'unsupported';
      this.stopBackend = () => undefined;
      return;
    }
    this.stopBackend = backend.onChange(this.onBackendChange);
    window.addEventListener('pagehide', this.onPageHide);
    window.addEventListener('pageshow', this.onPageShow);
    this.status = 'off';
    this.reconcile();
  }

  dispose(): void {
    this.disarm();
    this.stopBackend();
    if (this.backend === null) return;
    window.removeEventListener('pagehide', this.onPageHide);
    window.removeEventListener('pageshow', this.onPageShow);
  }

  currentStatus(): FullscreenStatus {
    return this.status;
  }

  enabled(): boolean {
    return this.preference;
  }

  onChange(listener: () => void): () => void {
    this.listeners.push(listener);
    return () => {
      const at = this.listeners.indexOf(listener);
      if (at >= 0) this.listeners.splice(at, 1);
    };
  }

  // Called straight from the switch's click: the request has to carry that user activation.
  setEnabled(on: boolean): void {
    const backend = this.backend;
    if (backend === null || this.preference === on) return;
    this.setPreference(on);
    this.disarm();

    if (on) {
      this.attempt(true);
      this.notify();
      return;
    }
    if (backend.active()) void backend.exit().catch(() => undefined);
    this.status = 'off';
    this.notify();
  }

  private attempt(fromSwitch: boolean): void {
    const backend = this.backend;
    if (backend === null || this.requesting || backend.active()) return;
    this.requesting = true;

    backend.request().then(
      () => {
        this.requesting = false;
        this.reconcile();
      },
      () => {
        this.requesting = false;
        if (fromSwitch && this.preference) {
          this.setPreference(false);
          this.setStatus('denied');
          return;
        }
        this.reconcile();
      });
  }

  private readonly onBackendChange = (): void => {
    const backend = this.backend;
    if (backend === null) return;
    if (backend.active() || !this.preference || this.status !== 'active') {
      this.reconcile();
      return;
    }
    // Android and iPadOS leave full screen when the app is switched or the screen turns off, and the
    // change can land before the page reports itself hidden, so the exit is judged a task later.
    if (this.classifying) return;
    this.classifying = true;
    this.defer(() => {
      this.classifying = false;
      if (backend.active() || !this.preference) {
        this.reconcile();
        return;
      }
      if (!this.unloading && !document.hidden) this.setPreference(false);
      this.reconcile();
    });
  };

  private readonly onPageHide = (): void => {
    this.unloading = true;
  };

  private readonly onPageShow = (): void => {
    this.unloading = false;
    this.reconcile();
  };

  private readonly onGesture = (event: Event): void => {
    if (event.type === 'keydown' && (event as KeyboardEvent).key === 'Escape') return;
    this.attempt(false);
  };

  private reconcile(): void {
    const backend = this.backend;
    if (backend === null) return;
    if (backend.active()) {
      this.disarm();
      if (!this.preference) {
        void backend.exit().catch(() => undefined);
        return;
      }
      this.setStatus('active');
      return;
    }
    if (this.preference) {
      this.arm();
      this.setStatus('awaitingGesture');
      return;
    }
    this.disarm();
    if (this.status !== 'denied') this.setStatus('off');
  }

  private arm(): void {
    if (this.armed) return;
    this.armed = true;
    for (let index = 0; index < GESTURES.length; index++) {
      document.addEventListener(GESTURES[index], this.onGesture, true);
    }
  }

  private disarm(): void {
    if (!this.armed) return;
    this.armed = false;
    for (let index = 0; index < GESTURES.length; index++) {
      document.removeEventListener(GESTURES[index], this.onGesture, true);
    }
  }

  private setStatus(status: FullscreenStatus): void {
    if (status === this.status) return;
    this.status = status;
    this.notify();
  }

  private notify(): void {
    for (let index = 0; index < this.listeners.length; index++) this.listeners[index]();
  }

  private setPreference(on: boolean): void {
    this.preference = on;
    try {
      if (on) window.localStorage.setItem(this.storageKey, '1');
      else window.localStorage.removeItem(this.storageKey);
    } catch {
      // Storage refused; full screen still works, the device just forgets the choice on reload.
    }
  }

  private readPreference(): boolean {
    try {
      return window.localStorage.getItem(this.storageKey) === '1';
    } catch {
      return false;
    }
  }
}
