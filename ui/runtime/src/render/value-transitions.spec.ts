import { UiNode } from '../ui-framework/ui-node.interface';
import { renderUiNode, UiRenderTimers } from './ui-node-renderer';
import { UiRenderHost } from './ui-render-host';

const SLIDE = { duration: 600, easing: 'easeOut' };
const EASE_OUT = 'cubic-bezier(0, 0, 0.58, 1)';

function testHost(): UiRenderHost {
  return {
    localization: { translate: (scope, key) => `${scope}:${key}` },
    resourceUrl: resource => (resource ? `/api/ui/resources/${resource.resourceId}` : null),
    now: () => 0,
    culture: () => 'en-GB',
    simpleRendering: () => false,
    fontFamily: () => null,
    fontReady: () => true,
    emit: () => undefined,
  };
}

function fakeClock() {
  let now = 0;
  let pending: { at: number; callback: () => void }[] = [];
  const timers: UiRenderTimers = {
    set: (callback, delayMs) => {
      const entry = { at: now + delayMs, callback };
      pending.push(entry);
      return entry;
    },
    clear: handle => {
      pending = pending.filter(entry => entry !== handle);
    },
  };
  return {
    timers,
    advance(ms: number): void {
      const target = now + ms;
      for (;;) {
        const due = pending.filter(entry => entry.at <= target).sort((left, right) => left.at - right.at)[0];
        if (due === undefined) break;
        now = due.at;
        pending = pending.filter(entry => entry !== due);
        due.callback();
      }
      now = target;
    },
  };
}

function text(id: string, words: string, properties: Record<string, unknown> = {}): UiNode {
  return { id, type: 'ui.text', properties: { text: words, ...properties } } as UiNode;
}

function line(id: string, properties: Record<string, unknown> = {}): UiNode {
  return {
    id,
    type: 'ui.modifier',
    properties: { transition: SLIDE, ...properties },
    children: [text(`${id}.words`, `line ${id}`)],
  } as UiNode;
}

function stack(children: UiNode[]): UiNode {
  return { id: 'lyrics', type: 'ui.stack', properties: {}, children } as UiNode;
}

function animationEnd(target: Element, animationName: string): Event {
  const event = new Event('animationend', { bubbles: true }) as Event & { animationName: string };
  event.animationName = animationName;
  target.dispatchEvent(event);
  return event;
}

describe('value transitions', () => {
  let container: HTMLElement;
  let clock: ReturnType<typeof fakeClock>;
  const offsetParent = Object.getOwnPropertyDescriptor(HTMLElement.prototype, 'offsetParent');
  const view = window as unknown as { matchMedia?: (query: string) => { matches: boolean } };
  const matchMedia = view.matchMedia;

  beforeEach(() => {
    container = document.createElement('div');
    document.body.appendChild(container);
    clock = fakeClock();
    // jsdom lays nothing out, so every element answers that its parent is the box it is measured in.
    Object.defineProperty(HTMLElement.prototype, 'offsetParent', {
      configurable: true,
      get(this: HTMLElement) { return this.parentElement; },
    });
  });

  afterEach(() => {
    container.remove();
    if (offsetParent) Object.defineProperty(HTMLElement.prototype, 'offsetParent', offsetParent);
    view.matchMedia = matchMedia;
  });

  const mount = (tree: UiNode) =>
    renderUiNode(container, tree, { width: 200, height: 120 }, null, 120, testHost(), { timers: clock.timers });

  const byId = (id: string) => container.querySelector(`[data-node-id="${id}"]`) as HTMLElement;
  const ghosts = () => Array.from(container.querySelectorAll('[data-ui-leaving]')) as HTMLElement[];

  describe('changing values', () => {
    it('eases a transform over the declared duration and curve, prefixed for the browser floor', () => {
      mount({ id: 't', type: 'ui.transform', properties: { offsetY: 1, transition: SLIDE }, children: [] } as UiNode);

      expect(byId('t').style.getPropertyValue('transition'))
        .toBe(`transform 600ms ${EASE_OUT}, -webkit-transform 600ms ${EASE_OUT}`);
      expect(byId('t').classList).toContain('widget-value-eased');
    });

    it('keeps the pivot when an eased transform returns to identity', () => {
      const handle = mount({
        id: 't', type: 'ui.transform',
        properties: { rotation: 30, originX: 0.5, originY: 1, transition: SLIDE }, children: [],
      } as UiNode);

      handle.update({
        id: 't', type: 'ui.transform',
        properties: { rotation: 0, originX: 0.5, originY: 1, transition: SLIDE }, children: [],
      } as UiNode, { width: 200, height: 120 }, null);

      expect(byId('t').style.getPropertyValue('transform-origin')).toBe('50% 100%');
      expect(byId('t').style.getPropertyValue('transform')).toBe('translate(0%, 0%) rotate(0deg) scale(1)');
    });

    it('eases a wrapper\'s opacity and a text run\'s colour', () => {
      mount(stack([
        { ...line('fade'), properties: { opacity: 0.4, transition: SLIDE } } as UiNode,
        text('words', 'la', { color: '#ff0000', transition: { duration: 250, easing: 'linear' } }),
      ]));

      expect(byId('fade').style.getPropertyValue('transition')).toBe(`opacity 600ms ${EASE_OUT}`);
      expect(byId('words').style.getPropertyValue('transition')).toBe('color 250ms cubic-bezier(0, 0, 1, 1)');
    });

    it('draws an easing it does not know as linear and caps the duration at ten seconds', () => {
      mount({
        id: 't', type: 'ui.transform', properties: { zoom: 2, transition: { duration: 60000, easing: 'bounce' } },
        children: [],
      } as UiNode);

      expect(byId('t').style.getPropertyValue('transition'))
        .toBe('transform 10000ms cubic-bezier(0, 0, 1, 1), -webkit-transform 10000ms cubic-bezier(0, 0, 1, 1)');
    });

    it('paints exactly as before without a transition, or with one that has no duration', () => {
      mount(stack([
        { id: 't', type: 'ui.transform', properties: { zoom: 2 }, children: [] } as UiNode,
        { id: 'z', type: 'ui.transform', properties: { transition: { easing: 'easeOut' } }, children: [] } as UiNode,
      ]));

      for (const id of ['t', 'z']) {
        expect(byId(id).style.getPropertyValue('transition')).withContext(id).toBe('');
        expect(byId(id).classList).not.toContain('widget-value-eased');
      }
      expect(byId('z').style.getPropertyValue('transform')).toBe('');
    });

    it('does not read an object-valued transition on an image as a crossfade or an easing', () => {
      mount({ id: 'art', type: 'ui.image', properties: { transition: SLIDE } } as UiNode);

      expect(container.querySelector('.widget-value-eased')).toBeNull();
      expect(container.querySelector('[data-ui-entering]')).toBeNull();
    });
  });

  describe('appearing', () => {
    it('does not fade in on the tree\'s first draw', () => {
      mount(stack([line('a')]));

      expect(container.querySelector('[data-ui-entering]')).toBeNull();
    });

    it('fades in a node that appears under a drawn parent, and keeps fading through its own repaints', () => {
      const handle = mount(stack([line('a')]));
      handle.update(stack([line('a'), line('b')]), { width: 200, height: 120 }, null);

      expect(byId('b').hasAttribute('data-ui-entering')).toBeTrue();
      expect(byId('b').style.getPropertyValue('animation-name')).toBe('widget-enter');
      expect(byId('b').style.getPropertyValue('animation-duration')).toBe('600ms');
      expect(byId('a').hasAttribute('data-ui-entering')).toBeFalse();

      handle.update(stack([line('a'), line('b', { opacity: 0.5 })]), { width: 200, height: 120 }, null);
      expect(byId('b').style.getPropertyValue('animation-name')).toBe('widget-enter');

      clock.advance(700);
      expect(byId('b').hasAttribute('data-ui-entering')).toBeFalse();
      expect(byId('b').style.getPropertyValue('animation-name')).toBe('');
    });
  });

  describe('leaving', () => {
    it('leaves an inert, out-of-layout copy with the node\'s content where it was', () => {
      const handle = mount(stack([line('a'), line('b'), line('c')]));
      Object.defineProperty(byId('b'), 'offsetTop', { value: 30 });
      Object.defineProperty(byId('b'), 'offsetHeight', { value: 20 });
      const following = byId('c');
      const observer = new MutationObserver(() => undefined);
      observer.observe(following.parentElement!, { childList: true });

      handle.update(stack([line('a'), line('c')]), { width: 200, height: 120 }, null);

      const [ghost] = ghosts();
      expect(ghosts().length).toBe(1);
      expect(ghost.textContent).toContain('line b');
      expect(ghost.hasAttribute('data-node-id')).toBeFalse();
      expect(ghost.querySelector('[data-node-id]')).toBeNull();
      expect(byId('b')).toBeNull();
      expect(ghost.getAttribute('aria-hidden')).toBe('true');
      expect(ghost.style.getPropertyValue('pointer-events')).toBe('none');
      expect(ghost.style.getPropertyValue('position')).toBe('absolute');
      expect(ghost.style.getPropertyValue('top')).toBe('30px');
      expect(ghost.style.getPropertyValue('height')).toBe('20px');
      expect(ghost.style.getPropertyValue('margin')).toBe('0px');
      expect(ghost.style.getPropertyValue('animation-name')).toBe('widget-exit');
      expect(byId('c')).toBe(following);
      const moved = observer.takeRecords()
        .some(record => Array.prototype.indexOf.call(record.removedNodes, following) >= 0);
      expect(moved).withContext('the following sibling was taken out and put back').toBeFalse();
      observer.disconnect();
    });

    it('keeps a focusable descendant of the copy out of the tab order', () => {
      const field = { id: 'b.field', type: 'ui.text-field', properties: {} } as UiNode;
      const handle = mount(stack([line('a'), { ...line('b'), children: [field] } as UiNode]));

      handle.update(stack([line('a')]), { width: 200, height: 120 }, null);

      const inputs = Array.from(ghosts()[0].querySelectorAll('input')) as HTMLElement[];
      for (const input of inputs) expect(input.getAttribute('tabindex')).toBe('-1');
      expect(ghosts()[0].hasAttribute('inert')).toBeTrue();
    });

    it('drops the copy when its own exit animation ends, not when a descendant\'s does', () => {
      const handle = mount(stack([line('a'), line('b')]));
      handle.update(stack([line('a')]), { width: 200, height: 120 }, null);
      const [ghost] = ghosts();

      animationEnd(ghost.firstElementChild!, 'widget-image-incoming');
      expect(ghost.parentNode).not.toBeNull();

      animationEnd(ghost, 'widget-exit');
      expect(ghost.parentNode).toBeNull();
    });

    it('drops the copy once the duration has run out', () => {
      const handle = mount(stack([line('a'), line('b')]));
      handle.update(stack([line('a')]), { width: 200, height: 120 }, null);

      clock.advance(599);
      expect(ghosts().length).toBe(1);

      clock.advance(101);
      expect(ghosts().length).toBe(0);
    });

    it('drops the copy at once when the same key comes back', () => {
      const handle = mount(stack([line('a'), line('b')]));
      handle.update(stack([line('a')]), { width: 200, height: 120 }, null);
      handle.update(stack([line('a'), line('b')]), { width: 200, height: 120 }, null);

      expect(ghosts().length).toBe(0);
      expect(container.querySelectorAll('[data-node-id="b"]').length).toBe(1);
      expect(byId('b').hasAttribute('data-ui-entering')).toBeTrue();
    });

    it('drops every copy with the parent', () => {
      const handle = mount(stack([line('a'), line('b')]));
      handle.update(stack([line('a')]), { width: 200, height: 120 }, null);

      handle.destroy();
      expect(ghosts().length).toBe(0);
    });

    it('leaves no copy for a node without a transition', () => {
      const plain = text('b', 'plain');
      const handle = mount(stack([line('a'), plain]));
      handle.update(stack([line('a')]), { width: 200, height: 120 }, null);

      expect(ghosts().length).toBe(0);
    });

    it('leaves a list counting only its live rows when it reports how far it has been read', () => {
      jasmine.clock().install();
      try {
        const emitted: unknown[] = [];
        const host = { ...testHost(), emit: (_: UiNode, event: string, payload: unknown) => emitted.push([event, payload]) };
        const list = (ids: string[]) => ({
          id: 'lines', type: 'ui.list', properties: { events: ['reveal'] }, children: ids.map(id => line(id)),
        } as UiNode);
        const handle = renderUiNode(container, list(['a', 'b', 'c', 'd']), { width: 200, height: 120 }, null, 120,
          host, { timers: clock.timers });
        Object.defineProperty(container.querySelector('.widget-list'), 'clientHeight', { value: 120 });

        handle.update(list(['a', 'c', 'd']), { width: 200, height: 120 }, null);

        expect(ghosts().length).toBe(1);
        expect(emitted).toEqual([['reveal', 2]]);
      } finally {
        jasmine.clock().uninstall();
      }
    });

    it('jumps under reduced motion: no fade in and no copy', () => {
      view.matchMedia = query => ({ matches: query === '(prefers-reduced-motion: reduce)' });
      const handle = mount(stack([line('a'), line('b')]));

      handle.update(stack([line('a')]), { width: 200, height: 120 }, null);
      expect(ghosts().length).toBe(0);

      handle.update(stack([line('a'), line('c')]), { width: 200, height: 120 }, null);
      expect(byId('c').hasAttribute('data-ui-entering')).toBeFalse();
    });
  });
});
