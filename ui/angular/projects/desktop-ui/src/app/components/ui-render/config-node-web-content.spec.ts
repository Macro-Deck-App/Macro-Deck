import { TestBed } from '@angular/core/testing';
import { UiNode } from '@macro-deck/runtime';
import type { UiWebContentAvailability } from '@shared';
import { el, renderTree, RenderedTree, tick, updateTree } from './ui-render-test-support';
import { shellIsolatesFrames, webContentUrl } from './ui-web-content.component';

function tree(properties: Record<string, unknown>, fallback?: UiNode): UiNode {
  return {
    id: 'root',
    type: 'stack',
    children: [
      { id: 'root.device', type: 'web-content', properties: { path: '/settings', ...properties }, fallback },
      { id: 'root.name', type: 'string', properties: { label: 'Name', value: 'Desk' } },
    ],
  };
}

async function render(
  root: UiNode,
  availability: UiWebContentAvailability | null,
): Promise<RenderedTree> {
  const rendered = await renderTree(root);
  if (availability) {
    rendered.fixture.componentRef.setInput('webContentResolver', () => Promise.resolve(availability));
    await tick(rendered);
    await tick(rendered);
  }
  return rendered;
}

const frame = (host: HTMLElement) => host.querySelector<HTMLIFrameElement>('iframe');
const unavailableText = (host: HTMLElement) =>
  host.querySelector('.config-web-content-unavailable')?.textContent?.trim() ?? '';

describe('shared-ui-node web-content', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('frames the path on the providing plugin listener in a sandbox with scripts and forms only', async () => {
    const host = el(await render(tree({ height: 480, label: 'Device' }), { kind: 'available', listenerPort: 47811 }));
    const iframe = frame(host)!;

    expect(iframe).not.toBeNull();
    expect(iframe.getAttribute('sandbox')).toBe('allow-scripts allow-forms');
    expect(iframe.getAttribute('referrerpolicy')).toBe('no-referrer');
    expect(iframe.getAttribute('allow')).toBe('');
    expect(iframe.getAttribute('title')).toBe('Device');
    expect(iframe.style.height).toBe('480px');
    expect(new URL(iframe.src).port).toBe('47811');
    expect(new URL(iframe.src).pathname).toBe('/settings');
    expect(['127.0.0.1', 'localhost']).toContain(new URL(iframe.src).hostname);
    expect(new URL(iframe.src).hostname).not.toBe(window.location.hostname);
  });

  it('keeps the frame within the height bounds', async () => {
    const low = el(await render(tree({ height: 10 }), { kind: 'available', listenerPort: 47811 }));
    expect(frame(low)!.style.height).toBe('120px');

    const high = el(await render(tree({ height: 99999 }), { kind: 'available', listenerPort: 47811 }));
    expect(frame(high)!.style.height).toBe('1200px');

    const unset = el(await render(tree({}), { kind: 'available', listenerPort: 47811 }));
    expect(frame(unset)!.style.height).toBe('360px');
  });

  it('never frames a full URL or a path that leaves the plugin listener', async () => {
    for (const path of ['https://example.com/x', '//example.com/x', 'settings', '/\\example.com', '']) {
      const host = el(await render(tree({ path }), { kind: 'available', listenerPort: 47811 }));
      expect(frame(host)).withContext(path).toBeNull();
    }
  });

  it('explains that the page is only shown on the computer running Macro Deck when the host says so', async () => {
    const host = el(await render(tree({}), { kind: 'not-local' }));

    expect(frame(host)).toBeNull();
    expect(unavailableText(host)).toBe('This page can only be shown on the computer that runs Macro Deck.');
  });

  it('says the page is unavailable when the plugin has no listener or the surface cannot resolve one', async () => {
    const noPort = el(await render(tree({}), { kind: 'unavailable' }));
    expect(unavailableText(noPort)).toBe("This page isn't available right now.");

    const noResolver = el(await render(tree({}), null));
    expect(frame(noResolver)).toBeNull();
    expect(unavailableText(noResolver)).toBe("This page isn't available right now.");
  });

  it("draws the author's fallback instead of the default explanation", async () => {
    const fallback: UiNode = { id: 'root.device-hint', type: 'prose', properties: { text: 'Open it on the PC.' } };
    const host = el(await render(tree({}, fallback), { kind: 'not-local' }));

    expect(host.textContent).toContain('Open it on the PC.');
    expect(host.querySelector('.config-web-content-unavailable')).toBeNull();
  });

  it('does not reload the frame when another node of the tree is patched', async () => {
    const rendered = await render(tree({}), { kind: 'available', listenerPort: 47811 });
    const before = frame(el(rendered))!;
    const src = before.src;

    const patched = tree({});
    patched.children![1] = { id: 'root.name', type: 'string', properties: { label: 'Name', value: 'Office' } };
    await updateTree(rendered, { root: patched });

    expect(frame(el(rendered))).toBe(before);
    expect(frame(el(rendered))!.src).toBe(src);
  });

  it('follows the plugin to its new listener when the surface reopens on a new session', async () => {
    const rendered = await render(tree({}), { kind: 'available', listenerPort: 47811 });
    expect(new URL(frame(el(rendered))!.src).port).toBe('47811');

    rendered.fixture.componentRef.setInput('webContentResolver',
      () => Promise.resolve<UiWebContentAvailability>({ kind: 'available', listenerPort: 47999 }));
    await tick(rendered);
    await tick(rendered);

    expect(new URL(frame(el(rendered))!.src).port).toBe('47999');
  });

  it('draws frames only in a plain browser or the verified desktop shell', () => {
    const shell = { kind: 'tauri' };
    const mac = 'Mozilla/5.0 (Macintosh; Intel Mac OS X 10_15_7) AppleWebKit/605.1.15';
    const windows = 'Mozilla/5.0 (Windows NT 10.0; Win64; x64) AppleWebKit/537.36 Edg/131.0';
    const linux = 'Mozilla/5.0 (X11; Linux x86_64) AppleWebKit/605.1.15';

    expect(shellIsolatesFrames(undefined, windows)).toBeTrue();
    expect(shellIsolatesFrames(shell, mac)).toBeTrue();
    expect(shellIsolatesFrames(shell, windows)).toBeFalse();
    expect(shellIsolatesFrames(shell, linux)).toBeFalse();
  });

  it('puts the frame on the other loopback name than the UI so the UI cookies stay behind', () => {
    expect(webContentUrl('/a?b=1', 5000, '127.0.0.1')).toBe('http://localhost:5000/a?b=1');
    expect(webContentUrl('/a', 5000, 'localhost')).toBe('http://127.0.0.1:5000/a');
    expect(webContentUrl('/a', 0, 'localhost')).toBeNull();
  });
});
