import type { CompanionCommandEvent } from '@macro-deck/runtime';
import { CompanionDevice, type CompanionDeviceEnvironment } from './companion-device';
import { LinkOpener } from './link-opener';

interface Call {
  path: string;
  body: unknown;
}

function setup(options: {
  visible?: boolean;
  clipboard?: ((text: string) => Promise<void>) | null;
  claimRefused?: boolean;
  popupBlocked?: boolean;
  reportRefused?: boolean;
} = {}) {
  const posts: Call[] = [];
  const reports: unknown[] = [];
  const opened: string[] = [];
  const delays: number[] = [];
  const copied: string[] = [];
  const environment: CompanionDeviceEnvironment = {
    visible: () => options.visible !== false,
    writeClipboard: options.clipboard === undefined
      ? text => {
        copied.push(text);
        return Promise.resolve();
      }
      : options.clipboard,
    platform: () => 'Android',
    delay: ms => {
      delays.push(ms);
      return Promise.resolve();
    },
  };
  const links = new LinkOpener(url => {
    opened.push(url);
    return options.popupBlocked ? null : ({} as Window);
  });
  const device = new CompanionDevice(
    {
      request: (type, payload) => {
        reports.push({ type, payload });
        return options.reportRefused ? Promise.reject(new Error('forbidden')) : Promise.resolve(null);
      },
      post: (path, body) => {
        posts.push({ path, body });
        return options.claimRefused && path.endsWith('/claim')
          ? Promise.reject(new Error('404'))
          : Promise.resolve(null);
      },
    },
    links,
    environment);
  return { device, posts, reports, opened, delays, copied, links };
}

function command(values: Partial<CompanionCommandEvent>): CompanionCommandEvent {
  return { command: 'openUrl', ...values };
}

describe('CompanionDevice', () => {
  it('reports the commands this browser can carry out and no app version', async () => {
    const { device, reports } = setup();

    await device.report();

    const report = reports[0] as { type: string; payload: Array<Record<string, unknown>> };
    expect(report.type).toBe('ReportCompanionState');
    expect(report.payload[0]['capabilities']).toEqual(['openUrl', 'screensaver', 'clipboard']);
    expect(report.payload[0]['requestableCapabilities']).toEqual([]);
    expect(report.payload[0]['appVersion']).toBeNull();
    expect(report.payload[0]['inFocus']).toBeNull();
  });

  it('does not offer the clipboard where the browser has none', async () => {
    const { device, reports } = setup({ clipboard: null });

    await device.report();

    const report = reports[0] as { payload: Array<Record<string, unknown>> };
    expect(report.payload[0]['capabilities']).toEqual(['openUrl', 'screensaver']);
  });

  it('stays quiet when the host refuses the report of a client without a device', async () => {
    const { device } = setup({ reportRefused: true });

    await expectAsync(device.report()).toBeResolved();
  });

  it('claims a requested link, opens it and confirms it', async () => {
    const { device, posts, opened } = setup();

    await device.handle(command({ url: 'https://example.com/a', requestId: 'r1' }));

    expect(opened).toEqual(['https://example.com/a']);
    expect(posts.map(post => post.path)).toEqual(['/api/companion/commands/r1/claim', '/api/companion/commands/r1']);
  });

  it('confirms a link the browser blocked, because the user is offered it instead', async () => {
    const { device, posts, links } = setup({ popupBlocked: true });

    await device.handle(command({ url: 'https://example.com/a', requestId: 'r1' }));

    expect(links.blocked.get()).toEqual({ url: 'https://example.com/a' });
    expect(posts[1].path).toBe('/api/companion/commands/r1');
  });

  it('reports a link that is not a web address as failed', async () => {
    const { device, posts, opened } = setup();

    await device.handle(command({ url: 'javascript:alert(1)', requestId: 'r1' }));

    expect(opened).toEqual([]);
    expect(posts[1]).toEqual({ path: '/api/companion/commands/r1/failed', body: { reason: 'failed' } });
  });

  it('leaves a command alone that another tab already took', async () => {
    const { device, posts, opened } = setup({ claimRefused: true });

    await device.handle(command({ url: 'https://example.com/a', requestId: 'r1' }));

    expect(opened).toEqual([]);
    expect(posts.length).toBe(1);
  });

  it('answers unavailable from a hidden tab after giving a visible tab time to take it', async () => {
    const { device, posts, opened, delays } = setup({ visible: false });

    await device.handle(command({ url: 'https://example.com/a', requestId: 'r1' }));

    expect(delays).toEqual([300]);
    expect(opened).toEqual([]);
    expect(posts[1]).toEqual({ path: '/api/companion/commands/r1/failed', body: { reason: 'unavailable' } });
  });

  it('carries out a command without a request id only while the tab is visible', async () => {
    const visible = setup();
    const hidden = setup({ visible: false });

    await visible.device.handle(command({ url: 'https://example.com/a' }));
    await hidden.device.handle(command({ url: 'https://example.com/a' }));

    expect(visible.opened).toEqual(['https://example.com/a']);
    expect(visible.posts).toEqual([]);
    expect(hidden.opened).toEqual([]);
    expect(hidden.posts).toEqual([]);
  });

  it('copies the text and reports a refused clipboard as failed', async () => {
    const working = setup();
    const refusing = setup({ clipboard: () => Promise.reject(new Error('NotAllowedError')) });

    await working.device.handle(command({ command: 'setClipboardText', text: 'hello', requestId: 'r1' }));
    await refusing.device.handle(command({ command: 'setClipboardText', text: 'hello', requestId: 'r2' }));

    expect(working.copied).toEqual(['hello']);
    expect(working.posts[1].path).toBe('/api/companion/commands/r1');
    expect(refusing.posts[1]).toEqual({ path: '/api/companion/commands/r2/failed', body: { reason: 'failed' } });
  });

  it('starts and stops the screensaver and says when it cannot be shown', async () => {
    const { device, posts } = setup();
    const calls: string[] = [];
    let canShow = true;
    device.screenSaver = {
      start: () => {
        calls.push('start');
        return canShow;
      },
      stop: () => calls.push('stop'),
    };

    await device.handle(command({ command: 'startScreensaver', requestId: 'r1' }));
    await device.handle(command({ command: 'stopScreensaver', requestId: 'r2' }));
    canShow = false;
    await device.handle(command({ command: 'startScreensaver', requestId: 'r3' }));

    expect(calls).toEqual(['start', 'stop', 'start']);
    expect(posts[1].path).toBe('/api/companion/commands/r1');
    expect(posts[3].path).toBe('/api/companion/commands/r2');
    expect(posts[5]).toEqual({ path: '/api/companion/commands/r3/failed', body: { reason: 'unavailable' } });
  });

  it('answers a command a browser cannot carry out as failed', async () => {
    const { device, posts } = setup();

    await device.handle(command({ command: 'setFlashlight', flashlight: 'on', requestId: 'r1' }));

    expect(posts[1]).toEqual({ path: '/api/companion/commands/r1/failed', body: { reason: 'failed' } });
  });
});
