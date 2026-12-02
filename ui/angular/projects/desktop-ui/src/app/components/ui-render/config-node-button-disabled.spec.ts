import { TestBed } from '@angular/core/testing';
import { UiNode } from '@macro-deck/runtime';
import { el, renderTree, tick, updateTree } from './ui-render-test-support';

async function until(condition: () => boolean): Promise<void> {
  for (let attempt = 0; attempt < 50 && !condition(); attempt++) {
    await new Promise(resolve => setTimeout(resolve, 20));
  }
}

function button(id: string, properties: Record<string, unknown>): UiNode {
  return { id, type: 'button', properties: { events: ['activate'], ...properties } };
}

function sharedButtonHost(scope: ParentNode, label: string): HTMLElement {
  return [...scope.querySelectorAll('shared-button')]
    .find(host => host.textContent?.trim() === label || host.getAttribute('aria-label') === label
      || host.querySelector('button')?.getAttribute('aria-label') === label) as HTMLElement;
}

describe('shared-ui-node disabled configuration button', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('draws a disabled button that raises nothing, and raises activate once the property turns false', async () => {
    const rendered = await renderTree(button('run', { label: 'Run', disabled: true }));
    const host = sharedButtonHost(el(rendered), 'Run');

    expect(host.querySelector('button')?.disabled).toBeTrue();
    host.click();
    await tick(rendered);
    expect(rendered.events).toEqual([]);

    await updateTree(rendered, { root: button('run', { label: 'Run', disabled: false }) });
    expect(host.querySelector('button')?.disabled).toBeFalse();
    sharedButtonHost(el(rendered), 'Run').click();
    await tick(rendered);
    expect(rendered.events).toEqual([{ nodeId: 'run', name: 'activate' }]);
  });

  it('disables an icon-only button and keeps one without the property enabled', async () => {
    let rendered = await renderTree(button('add', { label: 'Add', icon: 'plus', disabled: true }));
    let icon = el(rendered).querySelector('.config-chrome-icon-button') as HTMLButtonElement;
    expect(icon.disabled).toBeTrue();
    icon.dispatchEvent(new MouseEvent('click'));
    await tick(rendered);
    expect(rendered.events).toEqual([]);

    rendered = await renderTree(button('add', { label: 'Add', icon: 'plus' }));
    icon = el(rendered).querySelector('.config-chrome-icon-button') as HTMLButtonElement;
    expect(icon.disabled).toBeFalse();
    icon.click();
    await tick(rendered);
    expect(rendered.events).toEqual([{ nodeId: 'add', name: 'activate' }]);
  });

  it('disables a status line\'s trailing button', async () => {
    const root: UiNode = {
      id: 'status',
      type: 'status',
      properties: { label: 'Provided by', value: 'Mute' },
      children: [button('status.stop', { label: 'Stop using', icon: 'x', disabled: true })],
    };
    const rendered = await renderTree(root);
    const host = sharedButtonHost(el(rendered), 'Stop using');

    expect(host.querySelector('button')?.disabled).toBeTrue();
    host.click();
    await tick(rendered);
    expect(rendered.events).toEqual([]);
  });

  it('disables a menu entry', async () => {
    const root: UiNode = {
      id: 'manage',
      type: 'menu',
      properties: { label: 'Manage', icon: 'dots-vertical' },
      children: [button('manage.delete', { label: 'Delete', variant: 'danger', disabled: true })],
    };
    const rendered = await renderTree(root);

    (el(rendered).querySelector('.dropdown-trigger') as HTMLButtonElement).click();
    await tick(rendered);
    const entry = document.querySelector('.config-chrome-menu-item') as HTMLButtonElement;
    expect(entry.disabled).toBeTrue();
    entry.dispatchEvent(new MouseEvent('click'));
    await tick(rendered);
    expect(rendered.events).toEqual([]);
  });

  it('disables a dialog answer while the other answer still acts', async () => {
    const root: UiNode = {
      id: 'stop',
      type: 'dialog',
      properties: { title: 'Stop using?', text: 'Your states come back.' },
      children: [
        button('stop.keep', { label: 'Cancel' }),
        button('stop.now', { label: 'Stop using', disabled: true }),
      ],
    };
    const rendered = await renderTree(root);
    const modal = document.querySelector('shared-modal') as HTMLElement;

    const stop = sharedButtonHost(modal, 'Stop using');
    expect(stop.querySelector('button')?.disabled).toBeTrue();
    stop.click();
    sharedButtonHost(modal, 'Cancel').click();
    await tick(rendered);
    expect(rendered.events).toEqual([{ nodeId: 'stop.keep', name: 'activate' }]);
  });

  it('raises nothing when its confirmation is accepted after the button turned disabled', async () => {
    const asking = { label: 'Reset', confirmMessage: 'Everything goes back to the defaults.', confirmLabel: 'Reset all' };
    const rendered = await renderTree(button('reset', asking));

    sharedButtonHost(el(rendered), 'Reset').click();
    await tick(rendered);
    expect(document.body.textContent).toContain('Everything goes back to the defaults.');

    await updateTree(rendered, { root: button('reset', { ...asking, disabled: true }) });
    const accept = sharedButtonHost(document.querySelector('shared-confirmation-modal') as HTMLElement, 'Reset all');
    accept.click();
    await until(() => rendered.events.length > 0);
    expect(rendered.events).toEqual([]);
  });
});
