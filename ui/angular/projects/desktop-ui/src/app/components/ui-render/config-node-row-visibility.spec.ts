import { TestBed } from '@angular/core/testing';
import { UiNode } from '@macro-deck/runtime';
import { el, renderTree, tick } from './ui-render-test-support';

function layoutChoice(value: string): UiNode {
  return {
    id: 'layout',
    type: 'choice',
    properties: {
      label: 'Layout',
      segmented: true,
      value,
      options: [
        { value: 'rings', label: 'Rings' },
        { value: 'list', label: 'List' },
      ],
    },
  };
}

function ringRow(): UiNode {
  return {
    id: 'ring-row',
    type: 'stack',
    properties: {
      direction: 'horizontal',
      wrap: false,
      visibleWhen: { parameterName: 'layout', values: ['rings'] },
    },
    children: [
      {
        id: 'ringStyle',
        type: 'choice',
        properties: {
          label: 'Ring style',
          segmented: true,
          rowWeight: 1,
          value: 'ring',
          visibleWhen: { parameterName: 'layout', values: ['rings'] },
          options: [
            { value: 'ring', label: 'Ring' },
            { value: 'arc', label: 'Arc' },
          ],
        },
      },
    ],
  };
}

function form(layout: string, withRow: boolean): UiNode {
  return {
    id: 'form',
    type: 'stack',
    properties: {},
    children: [
      layoutChoice(layout),
      ...(withRow ? [ringRow()] : []),
      { id: 'next', type: 'heading', properties: { text: 'Appearance' } },
    ],
  };
}

async function renderAtWidth(root: UiNode): Promise<HTMLElement> {
  const rendered = await renderTree(root);
  const host = el(rendered);
  host.style.display = 'block';
  host.style.width = '320px';
  await tick(rendered);
  return host;
}

function nextHeadingOffset(host: HTMLElement): number {
  const layout = host.querySelector('[data-node-id="layout"]') as HTMLElement;
  const next = host.querySelector('[data-node-id="next"]') as HTMLElement;
  return next.getBoundingClientRect().top - layout.getBoundingClientRect().bottom;
}

describe('shared-ui-node stack hidden by visibleWhen', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('leaves no gap where a hidden row sits, as if the row were not in the tree', async () => {
    const withoutRow = nextHeadingOffset(await renderAtWidth(form('list', false)));
    const host = await renderAtWidth(form('list', true));

    expect(Math.abs(nextHeadingOffset(host) - withoutRow)).toBeLessThan(1);
    expect((host.querySelector('[data-node-id="ring-row"]') as HTMLElement).getBoundingClientRect().height)
      .toBe(0);
  });

  it('shows the row and its full-width choice while the sibling holds a listed value', async () => {
    const host = await renderAtWidth(form('rings', true));
    const row = (host.querySelector('[data-node-id="ring-row"]') as HTMLElement).getBoundingClientRect();
    const control = (host.querySelector('[data-node-id="ringStyle"] shared-segmented-control') as HTMLElement)
      .getBoundingClientRect();

    expect(row.height).toBeGreaterThan(0);
    expect(Math.abs(control.right - row.right)).toBeLessThan(1);
    expect(nextHeadingOffset(host)).toBeGreaterThan(row.height);
  });
});
