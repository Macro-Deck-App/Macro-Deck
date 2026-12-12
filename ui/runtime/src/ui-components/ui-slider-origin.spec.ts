import { UiNode } from '../ui-framework/ui-node.interface';
import { renderUiNode, UiNodeRenderHandle } from '../render/ui-node-renderer';
import { UiRenderHost } from '../render/ui-render-host';

interface Emitted {
  name: string;
  payload: unknown;
}

function slider(properties: Record<string, unknown>): UiNode {
  return { id: 's', type: 'ui.slider', properties: { thickness: { basis: 0.1 }, ...properties } } as UiNode;
}

function pointer(type: string, clientX: number, clientY = 10): Event {
  const event = new Event(type) as Event & { clientX: number; clientY: number; pointerId: number; button: number };
  event.clientX = clientX;
  event.clientY = clientY;
  event.pointerId = 1;
  event.button = 0;
  return event;
}

describe('ui.slider origin', () => {
  const box = { width: 200, height: 20 };
  const tall = { width: 20, height: 200 };
  let container: HTMLElement;
  let emitted: Emitted[];
  let handle: UiNodeRenderHandle;

  const host = (): UiRenderHost => ({
    localization: { translate: (scope, key) => `${scope}:${key}` },
    resourceUrl: () => null,
    now: () => 0,
    culture: () => 'en-GB',
    simpleRendering: () => false,
    fontFamily: () => null,
    fontReady: () => true,
    emit: (_target, name, payload) => emitted.push({ name, payload }),
  });

  const mount = (node: UiNode, size = box): void => {
    handle = renderUiNode(container, node, size, null, 120, host());
  };

  const part = (selector: string) => container.querySelector(selector) as HTMLElement | null;
  const fill = () => part('.widget-slider-fill')!;
  const mark = () => part('.widget-slider > .widget-slider-origin');

  beforeEach(() => {
    container = document.createElement('div');
    document.body.appendChild(container);
    emitted = [];
  });

  afterEach(() => {
    handle?.destroy();
    container.remove();
  });

  it('fills from the centre toward a level above it', () => {
    mount(slider({ level: 0.8, origin: 0.5 }));

    expect(fill().style.left).toBe('50%');
    expect(parseFloat(fill().style.width)).toBeCloseTo(30, 6);
  });

  it('fills from the centre toward a level below it', () => {
    mount(slider({ level: 0.2, origin: 0.5 }));

    expect(fill().style.left).toBe('20%');
    expect(parseFloat(fill().style.width)).toBeCloseTo(30, 6);
  });

  it('fills up and down from the origin on a vertical slider', () => {
    mount(slider({ level: 0.25, origin: 0.5, direction: 'vertical' }), tall);

    expect(fill().style.bottom).toBe('25%');
    expect(fill().style.height).toBe('25%');
    expect(fill().style.left).toBe('');
  });

  it('paints no fill when the level sits on the origin', () => {
    mount(slider({ level: 0.5, origin: 0.5 }));

    expect(fill().style.width).toBe('0%');
  });

  it('marks an origin inside the track with a tick centred on it', () => {
    mount(slider({ level: 0.8, origin: 0.25 }));

    const tick = mark()!;
    const thickness = 12;
    const inset = 0.28 * thickness;
    const width = parseFloat(tick.style.width);
    expect(width).toBeCloseTo(0.2 * thickness, 6);
    expect(parseFloat(tick.style.height)).toBeCloseTo(1.6 * thickness, 6);
    expect(parseFloat(tick.style.left) + width / 2).toBeCloseTo(inset + 0.25 * (200 - 2 * inset), 6);
  });

  it('paints exactly as without an origin when the origin is absent, zero or negative', () => {
    mount(slider({ level: 0.6 }));
    const without = fill().getAttribute('style');

    for (const origin of [0, -0.4]) {
      handle.update(slider({ level: 0.6, origin }), box, null);
      expect(fill().getAttribute('style')).withContext(`origin ${origin}`).toBe(without);
      expect(mark()).withContext(`origin ${origin}`).toBeNull();
    }
    expect(fill().style.left).toBe('');
  });

  it('draws no tick for an origin at the end of the track', () => {
    mount(slider({ level: 0.4, origin: 1 }));

    expect(mark()).toBeNull();
    expect(fill().style.left).toBe('40%');
    expect(parseFloat(fill().style.width)).toBeCloseTo(60, 6);
  });

  it('puts a tick patched in later under the thumb and outside the track', () => {
    mount(slider({ level: 0.7 }));
    expect(mark()).toBeNull();

    handle.update(slider({ level: 0.7, origin: 0.5 }), box, null);

    const tick = mark()!;
    expect(tick.nextElementSibling).toBe(part('.widget-slider-thumb'));
    expect(part('.widget-slider-track .widget-slider-origin')).toBeNull();

    handle.update(slider({ level: 0.7 }), box, null);
    expect(part('.widget-slider-origin')).toBeNull();
  });

  it('leaves the level a drag sends untouched by the origin', () => {
    mount(slider({ level: 0.5, origin: 0.5, events: ['adjust', 'change'] }));
    const element = part('.widget-slider')!;
    element.getBoundingClientRect = () =>
      ({ left: 0, top: 0, width: 200, height: 20, right: 200, bottom: 20, x: 0, y: 0, toJSON: () => ({}) }) as DOMRect;

    element.dispatchEvent(pointer('pointerdown', 50));
    element.dispatchEvent(pointer('pointerup', 50));

    expect(emitted).toEqual([
      { name: 'adjust', payload: 0.25 },
      { name: 'change', payload: 0.25 },
    ]);
    expect(fill().style.left).toBe('25%');
    expect(parseFloat(fill().style.width)).toBeCloseTo(25, 6);
  });
});
