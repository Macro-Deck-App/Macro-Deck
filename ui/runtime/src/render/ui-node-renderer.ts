import { UiComponentBox } from '../ui-framework/layout';
import { boxExtent } from '../ui-framework/length';
import {
  nodeClaimsGesture,
  nodeDeclaresGesture,
  nodeDeclaresPointerFamily,
  nodeIsDisabledRegion,
} from '../ui-framework/node-gestures';
import { emitsEvent } from '../ui-framework/node-properties.util';
import { isUnsupportedResolution, resolveRenderableNode } from '../ui-framework/node-resolution.util';
import { UiNode } from '../ui-framework/ui-node.interface';
import {
  DEFAULT_UI_COMPONENT_REGISTRY,
  UiComponentContext,
  UiComponentDefinition,
  UiComponentRegistry,
} from '../ui-framework/component-registry';
import { UiRenderHost } from './ui-render-host';
import { disableContextMenu } from '../util/disable-context-menu';
import {
  setAttribute as writeAttribute,
  setClass as writeClass,
  setClassName as writeClassName,
  setStyle as writeStyle,
} from './dom-writes';
import { createTextFitScope, MountedFit, TextFit, TextFitScope } from './text-fit';
import { MODIFIER_BORDER_PART, planNodeModifiers, UiModifierPlan } from './node-modifiers';
import { bindNodeGestures } from './node-gesture-recognizer';
import { bindNodePointers } from './node-pointer-tracker';
import { UiComponents } from '../ui-components/ui-component-types';
import { prefersReducedMotion, UiValueTransition, valueTransitionOf } from '../ui-components/value-transition';

export interface UiNodeRenderHandle {
  element(): Element | null;

  update(node: UiNode, box: UiComponentBox | null, crossExtent: number | null, basis?: number, container?: number | null): void;
  destroy(): void;
}

export interface UiRenderTimers {
  set(callback: () => void, delayMs: number): unknown;
  clear(handle: unknown): void;
}

const REAL_TIMERS: UiRenderTimers = {
  set: (callback: () => void, delayMs: number) => setTimeout(callback, delayMs),
  clear: (handle: unknown) => clearTimeout(handle as ReturnType<typeof setTimeout>),
};

export interface UiNodeRenderOptions {
  registry?: UiComponentRegistry;

  timers?: UiRenderTimers;
}

interface ScopedRenderHandle extends UiNodeRenderHandle {
  node(): UiNode;
  enter(transition: UiValueTransition): void;
}

interface LeavingChild {
  key: string;
  finish: () => void;
}

const ENTER_ANIMATION = 'widget-enter';
const EXIT_ANIMATION = 'widget-exit';
const LEAVING_ATTRIBUTE = 'data-ui-leaving';
const ENTERING_ATTRIBUTE = 'data-ui-entering';
const ANIMATION_END_EVENTS = ['animationend', 'webkitAnimationEnd'];
const ANIMATION_BACKSTOP_MS = 100;
const FOCUSABLE = 'a[href], button, input, select, textarea, [tabindex], [contenteditable]';

function isLeaving(node: Node | null): boolean {
  return node !== null && node.nodeType === 1 && (node as Element).hasAttribute(LEAVING_ATTRIBUTE);
}

function nextLive(node: Node | null): Node | null {
  let current = node;
  while (isLeaving(current)) current = current!.nextSibling;
  return current;
}

function writeAnimation(element: HTMLElement, name: string, transition: UiValueTransition, fill: string | null): void {
  for (const prefix of ['', '-webkit-']) {
    element.style.setProperty(`${prefix}animation-name`, name);
    element.style.setProperty(`${prefix}animation-duration`, `${transition.durationMs}ms`);
    element.style.setProperty(`${prefix}animation-timing-function`, transition.curve);
    if (fill !== null) element.style.setProperty(`${prefix}animation-fill-mode`, fill);
  }
}

function onOwnAnimationEnd(element: Element, name: string, done: () => void): () => void {
  const listener = (event: Event) => {
    if (event.target === element && (event as AnimationEvent).animationName === name) done();
  };
  for (const type of ANIMATION_END_EVENTS) element.addEventListener(type, listener);
  return () => {
    for (const type of ANIMATION_END_EVENTS) element.removeEventListener(type, listener);
  };
}

function px(value: number | null | undefined): string {
  return value === null || value === undefined ? '' : `${value}px`;
}

export function renderUiNode(
  container: Element,
  node: UiNode,
  box: UiComponentBox | null,
  crossExtent: number | null,
  initialBasis: number,
  host: UiRenderHost,
  options?: UiNodeRenderOptions,
): UiNodeRenderHandle {
  const registry = options?.registry ?? DEFAULT_UI_COMPONENT_REGISTRY;
  const timers = options?.timers ?? REAL_TIMERS;
  // Widget trees keep their authored left-to-right layout inside a right-to-left app.
  container.setAttribute('dir', 'ltr');
  return renderInScope(
    container, node, box, crossExtent, initialBasis, box === null ? initialBasis : boxExtent(box.width, box.height),
    host, registry, timers, createTextFitScope(), () => false, () => false, undefined);
}

function renderInScope(
  container: Element,
  node: UiNode,
  box: UiComponentBox | null,
  crossExtent: number | null,
  initialBasis: number,
  initialContainer: number | null,
  host: UiRenderHost,
  registry: UiComponentRegistry,
  timers: UiRenderTimers,
  scope: TextFitScope,
  parentDisabled: () => boolean,
  parentInsideButton: () => boolean,
  inheritedTreeRoot: boolean | undefined,
): ScopedRenderHandle {
  function setStyle(element: HTMLElement | SVGElement, name: string, value: string | null): void {
    if (writeStyle(element, name, value)) scope.markDirty();
  }

  function setClass(element: Element, name: string, on: boolean): void {
    if (writeClass(element, name, on)) scope.markDirty();
  }

  function setClassName(element: Element, value: string): void {
    if (writeClassName(element, value)) scope.markDirty();
  }

  function setAttribute(element: Element, name: string, value: string | null): void {
    if (writeAttribute(element, name, value)) scope.markDirty();
  }

  let basis = initialBasis;
  let containerExtent = initialContainer;
  let currentType: string | null = null;
  let activeDefinition: UiComponentDefinition<unknown> | undefined;
  let componentState: unknown;

  const isTreeRoot = inheritedTreeRoot ?? (typeof container.closest !== 'function'
    || container.closest('[data-node-id]') === null);
  let root: HTMLElement | SVGElement | null = null;
  let children: ScopedRenderHandle[] = [];
  let childKeys: string[] = [];
  let painted = false;
  let leaving: LeavingChild[] = [];
  let endEnter: (() => void) | null = null;
  const parts: { [name: string]: HTMLElement | SVGElement } = {};

  let renderNode: UiNode = node;
  let lastCross: number | null = crossExtent;
  let lastBox: UiComponentBox | null = box;
  let resolved: UiComponentBox = { width: basis, height: basis };

  let lastNode: UiNode = node;

  let timeTimer: unknown = null;

  let modifierWrites: UiModifierPlan = { styles: {}, attributes: {} };
  let releaseGestures: (() => void) | null = null;
  let releasePointers: (() => void) | null = null;

  function isDisabled(): boolean {
    return parentDisabled() || nodeIsDisabledRegion(renderNode);
  }

  function insideButton(): boolean {
    return parentInsideButton() || renderNode.type === UiComponents.Button;
  }

  function emit(target: UiNode, name: string, payload?: unknown): void {
    if (!emitsEvent(target, name) || isDisabled()) return;
    host.emit(target, name, payload);
  }

  let mountedFit: MountedFit | null = null;

  function releaseChildren(): void {
    for (let index = 0; index < children.length; index++) children[index].destroy();
    children = [];
    childKeys = [];
    while (leaving.length > 0) leaving[0].finish();
  }

  function enter(transition: UiValueTransition): void {
    if (root === null || prefersReducedMotion()) return;
    const element = root as HTMLElement;
    if (endEnter !== null) endEnter();
    setAttribute(element, ENTERING_ATTRIBUTE, '');
    setStyle(element, 'animation-name', ENTER_ANIMATION);
    setStyle(element, 'animation-duration', `${transition.durationMs}ms`);
    setStyle(element, 'animation-timing-function', transition.curve);
    let timer: unknown = null;
    let unlisten: (() => void) | null = null;
    const done = () => {
      if (endEnter !== done) return;
      endEnter = null;
      timers.clear(timer);
      if (unlisten !== null) unlisten();
      setAttribute(element, ENTERING_ATTRIBUTE, null);
      setStyle(element, 'animation-name', null);
      setStyle(element, 'animation-duration', null);
      setStyle(element, 'animation-timing-function', null);
    };
    endEnter = done;
    unlisten = onOwnAnimationEnd(element, ENTER_ANIMATION, done);
    timer = timers.set(done, transition.durationMs + ANIMATION_BACKSTOP_MS);
  }

  function leave(child: ScopedRenderHandle, key: string, parent: Element): void {
    const transition = valueTransitionOf(child.node());
    const element = child.element() as HTMLElement | null;
    // Measured against the parent, so a ghost is only drawn where absolute offsets mean the same box.
    if (transition === null || element === null || element.parentNode !== parent
      || element.offsetParent !== parent || prefersReducedMotion()) return;

    const ghost = element.cloneNode(true) as HTMLElement;
    const stripped = ([ghost] as Element[]).concat(Array.prototype.slice.call(ghost.querySelectorAll('[data-node-id]')));
    for (const node of stripped) {
      node.removeAttribute('data-node-id');
      node.removeAttribute('data-node-type');
    }
    const focusable = Array.prototype.slice.call(ghost.querySelectorAll(FOCUSABLE)) as Element[];
    for (const node of focusable) node.setAttribute('tabindex', '-1');
    ghost.setAttribute(LEAVING_ATTRIBUTE, '');
    ghost.setAttribute('aria-hidden', 'true');
    ghost.setAttribute('inert', '');
    ghost.removeAttribute(ENTERING_ATTRIBUTE);
    const style = ghost.style;
    style.setProperty('position', 'absolute');
    style.setProperty('left', px(element.offsetLeft));
    style.setProperty('top', px(element.offsetTop));
    style.setProperty('right', 'auto');
    style.setProperty('bottom', 'auto');
    style.setProperty('width', px(element.offsetWidth));
    style.setProperty('height', px(element.offsetHeight));
    style.setProperty('margin', '0');
    style.setProperty('pointer-events', 'none');
    writeAnimation(ghost, EXIT_ANIMATION, transition, 'forwards');
    parent.insertBefore(ghost, element);

    let timer: unknown = null;
    const entry: LeavingChild = { key, finish: () => undefined };
    const unlisten = onOwnAnimationEnd(ghost, EXIT_ANIMATION, () => entry.finish());
    entry.finish = () => {
      const at = leaving.indexOf(entry);
      if (at < 0) return;
      leaving.splice(at, 1);
      timers.clear(timer);
      unlisten();
      if (ghost.parentNode) ghost.parentNode.removeChild(ghost);
    };
    timer = timers.set(() => entry.finish(), transition.durationMs + ANIMATION_BACKSTOP_MS);
    leaving.push(entry);
  }

  function clearTimeTick(): void {
    if (timeTimer !== null) {
      timers.clear(timeTimer);
      timeTimer = null;
    }
  }

  function dropFit(): void {
    if (mountedFit === null) return;
    scope.drop(mountedFit);
    mountedFit = null;
  }

  function discardRoot(): void {
    releaseChildren();
    clearTimeTick();
    dropFit();
    if (endEnter !== null) endEnter();
    if (activeDefinition?.release) activeDefinition.release(ctx);
    if (releaseGestures !== null) releaseGestures();
    releaseGestures = null;
    if (releasePointers !== null) releasePointers();
    releasePointers = null;
    modifierWrites = { styles: {}, attributes: {} };
    for (const name in parts) {
      if (Object.prototype.hasOwnProperty.call(parts, name)) delete parts[name];
    }
    if (root !== null && root.parentNode) root.parentNode.removeChild(root);
    root = null;
    painted = false;
    activeDefinition = undefined;
    componentState = undefined;
  }

  function effectiveBox(given: UiComponentBox | null): UiComponentBox {
    return given === null ? { width: basis, height: basis } : given;
  }

  function sizeTo(element: HTMLElement | SVGElement, size: UiComponentBox): void {
    setStyle(element, 'width', px(size.width));
    setStyle(element, 'height', px(size.height));
  }

  function part(name: string, tag: string, namespace?: string, parent?: Element): HTMLElement | SVGElement {
    let element = parts[name];
    if (element === undefined) {
      element = (namespace === undefined
        ? document.createElement(tag)
        : document.createElementNS(namespace, tag)) as HTMLElement | SVGElement;
      parts[name] = element;
    }
    const target = parent ?? root!;
    if (element.parentNode !== target) target.appendChild(element);
    return element;
  }

  function dropPart(name: string): void {
    const element = parts[name];
    if (element === undefined) return;
    if (element.parentNode) element.parentNode.removeChild(element);
    delete parts[name];
  }

  function renamePart(from: string, to: string): void {
    const element = parts[from];
    if (element === undefined) return;
    if (parts[to] !== undefined && parts[to] !== element) dropPart(to);
    delete parts[from];
    parts[to] = element;
  }

  function containerOf(entry: { box: UiComponentBox; container?: number | null }): number | null {
    return entry.container === undefined ? boxExtent(entry.box.width, entry.box.height) : entry.container;
  }

  function syncChildren(
    parent: Element,
    entries: Array<{ child: UiNode; box: UiComponentBox; crossExtent: number | null; container?: number | null }>,
  ): void {
    const keys: string[] = [];
    for (let index = 0; index < entries.length; index++) {
      keys.push(`${entries[index].child.id}:${entries[index].child.type}`);
    }

    if (keys.length !== childKeys.length) {
      scope.markDirty();
    } else {
      for (let index = 0; index < keys.length; index++) {
        if (keys[index] !== childKeys[index]) {
          scope.markDirty();
          break;
        }
      }
    }

    // Where this run of children starts, so new ones land among them rather than after whatever the
    // node paints around them - a button's artwork sits before its children, its tint after them.
    const first = children.length > 0 ? children[0].element() : null;
    let before = first === null ? null : first.previousSibling;
    while (isLeaving(before)) before = before!.previousSibling;

    const reusable: { [key: string]: ScopedRenderHandle } = {};
    for (let index = 0; index < children.length; index++) {
      // A duplicate key would shadow the first holder, which then never gets destroyed below.
      if (!Object.prototype.hasOwnProperty.call(reusable, childKeys[index])) {
        reusable[childKeys[index]] = children[index];
      }
    }

    const wanted: { [key: string]: true } = {};
    for (let index = 0; index < keys.length; index++) wanted[keys[index]] = true;

    for (let index = leaving.length - 1; index >= 0; index--) {
      if (wanted[leaving[index].key]) leaving[index].finish();
    }

    for (let index = 0; index < children.length; index++) {
      if (!wanted[childKeys[index]] || reusable[childKeys[index]] !== children[index]) {
        if (painted && !wanted[childKeys[index]]) leave(children[index], childKeys[index], parent);
        children[index].destroy();
      }
    }

    const next: ScopedRenderHandle[] = [];
    for (let index = 0; index < entries.length; index++) {
      const entry = entries[index];
      const existing = reusable[keys[index]];

      if (existing !== undefined) {
        delete reusable[keys[index]];
        existing.update(entry.child, entry.box, entry.crossExtent, basis, containerOf(entry));
        next.push(existing);
        continue;
      }

      const created = renderInScope(
        parent, entry.child, entry.box, entry.crossExtent, basis, containerOf(entry), host, registry, timers, scope, isDisabled,
        insideButton, activeDefinition?.transparentRoot ? isTreeRoot : undefined);
      const transition = painted ? valueTransitionOf(created.node()) : null;
      if (transition !== null) created.enter(transition);
      next.push(created);
    }

    let cursor: Node | null = before;
    for (let index = 0; index < next.length; index++) {
      const element = next[index].element();
      if (element === null) continue;

      const expected = nextLive(cursor === null ? parent.firstChild : cursor.nextSibling);
      // Moving an element that is already where it belongs would take it out of the document and put it
      // back, which is exactly what this exists to avoid.
      if (element !== expected) parent.insertBefore(element, expected);
      cursor = element;
    }

    children = next;
    childKeys = keys;
  }

  function paintWithFits(current: UiNode, definition: UiComponentDefinition<unknown> | undefined, type: string): void {
    const outermost = scope.enter();
    try {
      const element = root!;
      // Cleared before the paint and written after it, so a component that owns the same property
      // again once a member is gone repaints it without the two writers toggling it on every paint.
      const planned = planNodeModifiers(current, ctx, element, host.localization, definition?.modifierInputs?.(current, ctx), parentDisabled());
      for (const name in modifierWrites.styles) if (!(name in planned.styles)) setStyle(element, name, null);
      for (const name in modifierWrites.attributes) if (!(name in planned.attributes)) setAttribute(element, name, null);
      if (planned.border === undefined) dropPart(MODIFIER_BORDER_PART);
      if (definition) {
        definition.paint(current, ctx);
      } else {
        setClassName(root!, 'widget-node-unsupported');
        setAttribute(root!, 'data-unsupported-type', type);
        setAttribute(root!, 'title', type);
        sizeTo(root!, resolved);
      }
      for (const name in planned.styles) setStyle(element, name, planned.styles[name]);
      for (const name in planned.attributes) setAttribute(element, name, planned.attributes[name]);
      if (planned.border !== undefined) {
        const overlay = part(MODIFIER_BORDER_PART, 'div');
        setClassName(overlay, 'widget-modifier-border');
        setStyle(overlay, 'border-width', planned.border.width);
        setStyle(overlay, 'border-style', planned.border.line);
        setStyle(overlay, 'border-color', planned.border.color);
      }
      modifierWrites = planned;
      if (releaseGestures === null && nodeDeclaresGesture(current)) releaseGestures = bindNodeGestures(element, ctx);
      if (releasePointers === null && nodeDeclaresPointerFamily(current)) releasePointers = bindNodePointers(element, ctx);
    } finally {
      scope.leave();
    }
    if (outermost) scope.settle();
  }

  function keepFit(element: Element, fit: TextFit, signature: string): void {
    mountedFit = scope.keep(mountedFit, element, fit, signature);
  }

  function pressTint(target: UiNode): void {
    const claims = nodeClaimsGesture(target) && !isDisabled();
    setClass(root!, 'widget-pressable', claims);
    if (!claims) {
      dropPart('tint');
      return;
    }
    const tint = part('tint', 'div');
    // A press is a pointer state, not a model state, so a repaint that happens mid-press must leave it
    // alone. `setClassName` rewrites the whole attribute, which would drop the active class the gesture
    // owns - and every tree holding a clock or a playing track is repainted once a second, so the tint
    // would vanish under the finger.
    const held = tint.classList.contains('widget-press-tint-active');
    setClassName(tint, 'widget-press-tint');
    setClass(tint, 'widget-press-tint-active', held);
  }

  const ctx: UiComponentContext<unknown> = {
    get element() { return root!; },
    host,
    get basis() { return basis; },
    get container() { return containerExtent; },
    get crossExtent() { return lastCross; },
    get box() { return resolved; },
    get givenBox() { return lastBox; },
    isTreeRoot,
    registry,
    current: () => renderNode,
    setStyle,
    setClass,
    setClassName,
    setAttribute,
    sizeTo,
    part,
    dropPart,
    renamePart,
    syncChildren,
    keepFit,
    onSettled: listener => scope.onSettled(listener),
    emit,
    pressTint,
    isDisabled,
    insideButton,
    repaint(): void {
      if (root !== null) render(lastNode, lastBox, lastCross);
    },
    get state() { return componentState; },
    set state(value: unknown) { componentState = value; },
  };

  function scheduleTimeTick(current: UiNode, definition: UiComponentDefinition<unknown> | undefined): void {
    clearTimeTick();

    const period = definition?.tickPeriodMs ? definition.tickPeriodMs(current) : null;
    if (period === null || period === undefined) return;

    timeTimer = timers.set(() => {
      timeTimer = null;
      if (root === null) return;
      render(lastNode, lastBox, lastCross);
    }, period - (host.now() % period));
  }

  function render(next: UiNode, nextBox: UiComponentBox | null, nextCross: number | null): void {
    const capabilities = registry.capabilities();
    const resolution = resolveRenderableNode(next, capabilities);
    const unsupported = isUnsupportedResolution(resolution);
    const current = unsupported ? next : resolution;
    const type = unsupported ? resolution.unsupportedType : current.type;
    const definition = unsupported ? undefined : registry.get(type);

    renderNode = current;
    lastNode = next;
    lastCross = nextCross;
    lastBox = nextBox;
    resolved = effectiveBox(nextBox);

    // A definition swap is a rebuild too: `register` may replace a type that is already mounted, and
    // painting the new definition onto an element the old one created - over state the old one made,
    // releasing through the old one - would half-swap the instance. Registration normally happens
    // before anything mounts, so in practice this only ever fires on the type change.
    if (type !== currentType || root === null || definition !== activeDefinition) {
      discardRoot();
      currentType = type;
      activeDefinition = definition;
      componentState = definition?.createState ? definition.createState() : undefined;
      root = definition ? definition.create(document) : document.createElement('div');
      container.appendChild(root);
      // Once per tree rather than once per node: the listener catches every node under it, and a widget
      // answers a long press itself wherever it is mounted - a deck tile, a modal, a folder view.
      if (isTreeRoot) disableContextMenu(root);
      if (definition?.bind) definition.bind(ctx);
    }

    setAttribute(root, 'data-node-id', current.id);
    setAttribute(root, 'data-node-type', type);

    paintWithFits(current, definition, type);
    scheduleTimeTick(current, definition);
    painted = true;
  }

  render(node, box, crossExtent);

  return {
    element(): Element | null {
      return root;
    },

    node(): UiNode {
      return renderNode;
    },

    enter,

    update(
      nextNode: UiNode,
      nextBox: UiComponentBox | null,
      nextCross: number | null,
      nextBasis?: number,
      nextContainer?: number | null,
    ): void {
      if (nextBasis !== undefined && nextBasis !== basis) basis = nextBasis;
      containerExtent = nextContainer !== undefined
        ? nextContainer
        : nextBox === null ? basis : boxExtent(nextBox.width, nextBox.height);
      render(nextNode, nextBox, nextCross);
    },

    destroy(): void {
      discardRoot();
      currentType = null;
    },
  };
}
