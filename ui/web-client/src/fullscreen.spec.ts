import { browserFullscreenBackend, Fullscreen, type FullscreenBackend } from './fullscreen';

interface FakeBackend extends FullscreenBackend {
  requests: number;
  exits: number;
  grant(): Promise<void>;
  refuse(): Promise<void>;
  leave(): void;
}

const settle = async (): Promise<void> => {
  for (let turn = 0; turn < 4; turn++) await Promise.resolve();
};

function fakeBackend(): FakeBackend {
  let active = false;
  const listeners: Array<() => void> = [];
  const pending: Array<{ resolve: () => void; reject: (error: Error) => void }> = [];
  const change = (next: boolean): void => {
    active = next;
    listeners.slice().forEach(listener => listener());
  };
  const backend: FakeBackend = {
    requests: 0,
    exits: 0,
    active: () => active,
    request: () => {
      backend.requests++;
      return new Promise<void>((resolve, reject) => pending.push({ resolve, reject }));
    },
    exit: () => {
      backend.exits++;
      change(false);
      return Promise.resolve();
    },
    onChange: listener => {
      listeners.push(listener);
      return () => listeners.splice(listeners.indexOf(listener), 1);
    },
    grant: async () => {
      const request = pending.shift();
      change(true);
      if (request !== undefined) request.resolve();
      await settle();
    },
    refuse: async () => {
      const request = pending.shift();
      if (request !== undefined) request.reject(new Error('refused'));
      await settle();
    },
    leave: () => change(false),
  };
  return backend;
}

describe('Fullscreen', () => {
  const KEY = 'md.fullscreen.test.enabled';
  let hidden = false;
  let deferred: Array<() => void> = [];
  const services: Fullscreen[] = [];

  const create = (backend: FullscreenBackend | null): Fullscreen => {
    const service = new Fullscreen('test', backend, callback => deferred.push(callback));
    services.push(service);
    return service;
  };

  const runDeferred = (): void => {
    const queue = deferred;
    deferred = [];
    queue.forEach(callback => callback());
  };

  const tap = (): void => {
    document.body.dispatchEvent(new Event('pointerup', { bubbles: true }));
    document.body.dispatchEvent(new Event('touchend', { bubbles: true }));
    document.body.dispatchEvent(new Event('click', { bubbles: true }));
  };

  beforeEach(() => {
    hidden = false;
    deferred = [];
    window.localStorage.clear();
    Object.defineProperty(document, 'hidden', { get: () => hidden, configurable: true });
  });

  afterEach(() => {
    while (services.length > 0) (services.pop() as Fullscreen).dispose();
  });

  it('reports a browser without the Fullscreen API as unsupported and ignores the switch', () => {
    const service = create(null);

    service.setEnabled(true);

    expect(service.currentStatus()).toBe('unsupported');
    expect(service.enabled()).toBeFalse();
  });

  it('enters full screen from the switch and remembers the choice', async () => {
    const backend = fakeBackend();
    const service = create(backend);

    service.setEnabled(true);
    await backend.grant();

    expect(backend.requests).toBe(1);
    expect(service.currentStatus()).toBe('active');
    expect(service.enabled()).toBeTrue();
    expect(window.localStorage.getItem(KEY)).toBe('1');
  });

  it('switches itself off and says so when the browser refuses', async () => {
    const backend = fakeBackend();
    const service = create(backend);

    service.setEnabled(true);
    await backend.refuse();

    expect(service.currentStatus()).toBe('denied');
    expect(service.enabled()).toBeFalse();
    expect(window.localStorage.getItem(KEY)).toBeNull();
  });

  it('leaves full screen when switched off', async () => {
    const backend = fakeBackend();
    const service = create(backend);
    service.setEnabled(true);
    await backend.grant();

    service.setEnabled(false);
    await settle();

    expect(backend.active()).toBeFalse();
    expect(service.currentStatus()).toBe('off');
    expect(window.localStorage.getItem(KEY)).toBeNull();
  });

  describe('after a reload with the choice remembered', () => {
    beforeEach(() => window.localStorage.setItem(KEY, '1'));

    it('waits for a tap, and one tap asks only once', async () => {
      const backend = fakeBackend();
      const service = create(backend);

      expect(service.currentStatus()).toBe('awaitingGesture');
      expect(backend.requests).toBe(0);

      tap();
      await backend.grant();

      expect(backend.requests).toBe(1);
      expect(service.currentStatus()).toBe('active');

      tap();

      expect(backend.requests).toBe(1);
    });

    it('never re-enters on Escape', () => {
      const backend = fakeBackend();
      create(backend);

      document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
      expect(backend.requests).toBe(0);

      document.body.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));
      expect(backend.requests).toBe(1);
    });

    it('stays armed when a tap is refused', async () => {
      const backend = fakeBackend();
      const service = create(backend);

      tap();
      await backend.refuse();

      expect(service.currentStatus()).toBe('awaitingGesture');
      expect(service.enabled()).toBeTrue();

      tap();

      expect(backend.requests).toBe(2);
    });

    it('ends out of full screen when switched off while a tap is still entering it', async () => {
      const backend = fakeBackend();
      const service = create(backend);

      tap();
      service.setEnabled(false);
      await backend.grant();

      expect(backend.active()).toBeFalse();
      expect(service.enabled()).toBeFalse();
      expect(service.currentStatus()).toBe('off');
    });
  });

  describe('leaving full screen without the switch', () => {
    let backend: FakeBackend;
    let service: Fullscreen;

    beforeEach(async () => {
      backend = fakeBackend();
      service = create(backend);
      service.setEnabled(true);
      await backend.grant();
    });

    it('turns the choice off when the user leaves on purpose', () => {
      backend.leave();
      runDeferred();

      expect(service.enabled()).toBeFalse();
      expect(service.currentStatus()).toBe('off');
      expect(window.localStorage.getItem(KEY)).toBeNull();
    });

    it('keeps the choice when the page is hidden right after the exit', () => {
      backend.leave();
      hidden = true;
      runDeferred();

      expect(service.enabled()).toBeTrue();
      expect(service.currentStatus()).toBe('awaitingGesture');
      expect(window.localStorage.getItem(KEY)).toBe('1');
    });

    it('keeps the choice when the page is being left', () => {
      window.dispatchEvent(new Event('pagehide'));
      backend.leave();
      runDeferred();

      expect(service.enabled()).toBeTrue();
    });

    it('treats an exit as the user leaving again once the page is restored from the cache', async () => {
      window.dispatchEvent(new Event('pagehide'));
      backend.leave();
      runDeferred();
      window.dispatchEvent(new Event('pageshow'));
      tap();
      await backend.grant();

      backend.leave();
      runDeferred();

      expect(service.enabled()).toBeFalse();
    });
  });
});

describe('browserFullscreenBackend', () => {
  function prefixedDocument() {
    const listeners: Record<string, Array<() => void>> = {};
    const doc = {
      webkitFullscreenEnabled: true,
      webkitFullscreenElement: null as Element | null,
      documentElement: {
        webkitRequestFullscreen: jasmine.createSpy('webkitRequestFullscreen').and.returnValue(undefined),
      },
      webkitExitFullscreen: jasmine.createSpy('webkitExitFullscreen').and.returnValue(undefined),
      addEventListener: (type: string, listener: () => void) => {
        (listeners[type] = listeners[type] || []).push(listener);
      },
      removeEventListener: (type: string, listener: () => void) => {
        const list = listeners[type] || [];
        if (list.indexOf(listener) >= 0) list.splice(list.indexOf(listener), 1);
      },
      fire: (type: string) => (listeners[type] || []).slice().forEach(listener => listener()),
    };
    return doc;
  }

  it('finds nothing in a browser without the API', () => {
    const doc = { documentElement: {} } as unknown as Document;

    expect(browserFullscreenBackend(doc)).toBeNull();
  });

  it('reads a prefixed request that succeeds only through its change event', async () => {
    const doc = prefixedDocument();
    const backend = browserFullscreenBackend(doc as unknown as Document) as FullscreenBackend;
    let entered = false;

    void backend.request().then(() => {
      entered = true;
    });
    await settle();
    expect(entered).toBeFalse();

    doc.webkitFullscreenElement = {} as Element;
    doc.fire('webkitfullscreenchange');
    await settle();

    expect(entered).toBeTrue();
    expect(backend.active()).toBeTrue();
  });

  it('reads a prefixed refusal from its error event', async () => {
    const doc = prefixedDocument();
    const backend = browserFullscreenBackend(doc as unknown as Document) as FullscreenBackend;
    let refused = false;

    backend.request().then(undefined, () => {
      refused = true;
    });
    doc.fire('webkitfullscreenerror');
    await settle();

    expect(refused).toBeTrue();
  });
});
