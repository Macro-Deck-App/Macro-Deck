import { UiNode } from '../ui-framework/ui-node.interface';
import { UiComponents, UiComponentSliderInteractions } from './ui-component-types';
import { emitsEvent, nodeNumber, nodeString } from '../ui-framework/node-properties.util';
import { nodeClaimsValue } from '../ui-framework/node-gestures';
import { UiComponentProperties } from './component-properties';
import { nodeThicknessPx } from './style';
import {
  sliderFillSpan,
  sliderHasOriginMark,
  sliderIsVertical,
  sliderLevel,
  sliderLevelColor,
  sliderLevelFromPointer,
  sliderOrigin,
  sliderOriginMarkAcrossPx,
  sliderOriginMarkCentrePx,
  sliderOriginMarkLengthPx,
  sliderThumbDiameterPx,
  sliderThumbOffsetPx,
  sliderThumbStrokePx,
  sliderTrackInsetPx,
  snapSliderLevel,
} from './bar';
import { UiComponentEvents } from './component-events';
import { nodeLength, resolveLength } from '../ui-framework/length';
import type { UiComponentContext, UiComponentDefinition } from '../ui-framework/component-registry';
import { px } from './px.util';

const SLIDER_ADJUST_THROTTLE_MS = 100;

const SLIDER_SETTLE_TIMEOUT_MS = 1000;

const SLIDER_DOUBLE_TAP_WINDOW_MS = 400;

const SLIDER_TAP_SLOP_PX = 8;

const SLIDER_DOUBLE_TAP_DISTANCE_PX = 24;

export interface UiSliderState {
  pointerId: number | null;
  tapStartX: number;
  tapStartY: number;
  tapMoved: boolean;
  lastTapAt: number | null;
  lastTapX: number;
  lastTapY: number;
  interactionLevel: number | null;
  settledLevel: number | null;
  producerLevelAtRelease: number;
  settleTimer: ReturnType<typeof setTimeout> | null;
  adjustTimer: ReturnType<typeof setTimeout> | null;
  pendingAdjustLevel: number | null;
  lastAdjustSentAt: number | null;
  lastSentLevel: number | null;
  relative: boolean;
  startLevel: number;
  dragLevel: number;
  lastPointerX: number;
  lastPointerY: number;
  levelMoved: boolean;
}

function sliderIsRelative(node: UiNode): boolean {
  return nodeString(node, UiComponentProperties.Interaction) === UiComponentSliderInteractions.Relative;
}

function clearTimer(timer: ReturnType<typeof setTimeout> | null): null {
  if (timer !== null) clearTimeout(timer);
  return null;
}

function sliderDisplayLevel(node: UiNode, state: UiSliderState): number {
  if (state.interactionLevel !== null) return state.interactionLevel;

  const producer = sliderLevel(node);
  // The first producer level that differs from the one in place at release is its answer, whatever it
  // says - the producer is authoritative and may well have clamped or refused the value.
  return state.settledLevel !== null && producer === state.producerLevelAtRelease ? state.settledLevel : producer;
}

function paintSliderLevel(node: UiNode, ctx: UiComponentContext<UiSliderState>): void {
  const track = ctx.part('sliderTrack', 'div');
  const fill = ctx.part('sliderFill', 'div', undefined, track);
  const thumb = ctx.part('sliderThumb', 'div');
  const state = ctx.state;

  const vertical = sliderIsVertical(node);
  const thickness = nodeThicknessPx(node, ctx);
  const extent = (vertical ? ctx.box.height ?? thickness : ctx.box.width) ?? 0;
  const level = sliderDisplayLevel(node, state);
  const dragging = state.interactionLevel !== null;

  // The parts outlive an orientation change - the renderer rebuilds a node's DOM only when its type
  // changes - so the axis just left behind is cleared, or the stale inline value keeps beating the
  // stylesheet that would otherwise span the fill across the track and centre the thumb on it.
  const origin = sliderOrigin(node);
  const span = sliderFillSpan(level, origin);
  ctx.setStyle(fill, vertical ? 'height' : 'width', `${span.length * 100}%`);
  ctx.setStyle(fill, vertical ? 'width' : 'height', null);
  ctx.setStyle(fill, vertical ? 'bottom' : 'left', origin === null ? null : `${span.start * 100}%`);
  ctx.setStyle(fill, vertical ? 'left' : 'bottom', null);
  ctx.setStyle(thumb, vertical ? 'bottom' : 'left', px(sliderThumbOffsetPx(level, extent, thickness)));
  ctx.setStyle(thumb, vertical ? 'left' : 'bottom', null);
  ctx.setClass(fill, 'widget-slider-fill-dragging', dragging);
  ctx.setClass(thumb, 'widget-slider-thumb-dragging', dragging);
}

function paintSliderOriginMark(
  node: UiNode,
  ctx: UiComponentContext<UiSliderState>,
  element: HTMLElement,
  thumb: HTMLElement | SVGElement,
  vertical: boolean,
  thickness: number,
): void {
  const origin = sliderOrigin(node);
  if (!sliderHasOriginMark(origin)) {
    ctx.dropPart('sliderOriginMark');
    return;
  }

  const mark = ctx.part('sliderOriginMark', 'div');
  // A part created after the first paint is appended last, so it is moved under the thumb explicitly.
  if (mark.nextSibling !== thumb) element.insertBefore(mark, thumb);
  ctx.setClassName(mark, 'widget-slider-origin');
  const length = sliderOriginMarkLengthPx(thickness);
  const across = sliderOriginMarkAcrossPx(thickness);
  const extent = (vertical ? ctx.box.height ?? thickness : ctx.box.width) ?? 0;
  ctx.setStyle(mark, vertical ? 'height' : 'width', px(length));
  ctx.setStyle(mark, vertical ? 'width' : 'height', px(across));
  ctx.setStyle(mark, 'border-radius', px(length / 2));
  const offset = sliderOriginMarkCentrePx(origin, extent, thickness) - length / 2;
  ctx.setStyle(mark, vertical ? 'bottom' : 'left', px(offset));
  ctx.setStyle(mark, vertical ? 'left' : 'bottom', null);
}

function sendSliderAdjust(ctx: UiComponentContext<UiSliderState>, node: UiNode, level: number, now: number): void {
  ctx.state.lastAdjustSentAt = now;
  ctx.state.lastSentLevel = level;
  ctx.emit(node, UiComponentEvents.Adjust, level);
}

function queueSliderAdjust(ctx: UiComponentContext<UiSliderState>, node: UiNode, level: number): void {
  const state = ctx.state;
  if (level === state.lastSentLevel && state.pendingAdjustLevel === null) return;
  if (!emitsEvent(node, UiComponentEvents.Adjust)) return;

  const now = Date.now();
  if (state.lastAdjustSentAt === null || now - state.lastAdjustSentAt >= SLIDER_ADJUST_THROTTLE_MS) {
    sendSliderAdjust(ctx, node, level, now);
    return;
  }

  state.pendingAdjustLevel = level;
  if (state.adjustTimer !== null) return;

  state.adjustTimer = setTimeout(() => {
    state.adjustTimer = null;
    const pending = state.pendingAdjustLevel;
    state.pendingAdjustLevel = null;
    if (pending === null || pending === state.lastSentLevel) return;
    sendSliderAdjust(ctx, ctx.current(), pending, Date.now());
  }, SLIDER_ADJUST_THROTTLE_MS - (now - state.lastAdjustSentAt));
}

function applySliderLevel(element: HTMLElement, event: PointerEvent, ctx: UiComponentContext<UiSliderState>): void {
  const node = ctx.current();
  const vertical = sliderIsVertical(node);
  // Measured, never taken from the resolved box: the tile scales its content, so the box is in
  // reference pixels while the pointer is in real ones. Dividing one by the other reads every position
  // short by exactly the deck scale.
  const rect = element.getBoundingClientRect();
  const extent = vertical ? rect.height : rect.width;
  if (extent <= 0) return;

  const step = nodeNumber(node, UiComponentProperties.Step);
  const position = vertical ? event.clientY - rect.top : event.clientX - rect.left;
  const level = sliderLevelFromPointer(position, extent, vertical, step);

  ctx.state.interactionLevel = level;
  paintSliderLevel(node, ctx);
  queueSliderAdjust(ctx, node, level);
}

function startRelativeInteraction(event: PointerEvent, ctx: UiComponentContext<UiSliderState>): void {
  const node = ctx.current();
  const state = ctx.state;
  const level = sliderDisplayLevel(node, state);
  state.startLevel = level;
  state.dragLevel = level;
  state.levelMoved = false;
  state.lastPointerX = event.clientX;
  state.lastPointerY = event.clientY;
  state.lastSentLevel = level;
  state.lastAdjustSentAt = null;
  state.interactionLevel = level;
  paintSliderLevel(node, ctx);
}

function applyRelativeLevel(element: HTMLElement, event: PointerEvent, ctx: UiComponentContext<UiSliderState>): void {
  const state = ctx.state;
  if (!state.tapMoved) return;

  const node = ctx.current();
  const vertical = sliderIsVertical(node);
  const rect = element.getBoundingClientRect();
  const extent = vertical ? rect.height : rect.width;
  const travel = vertical ? state.lastPointerY - event.clientY : event.clientX - state.lastPointerX;
  state.lastPointerX = event.clientX;
  state.lastPointerY = event.clientY;
  if (extent <= 0) return;

  state.dragLevel = snapSliderLevel(state.dragLevel + travel / extent);
  const step = nodeNumber(node, UiComponentProperties.Step);
  const level = snapSliderLevel(state.dragLevel, step);
  if (!state.levelMoved && level === snapSliderLevel(state.startLevel, step)) return;

  state.levelMoved = true;
  state.interactionLevel = level;
  paintSliderLevel(node, ctx);
  queueSliderAdjust(ctx, node, level);
}

function releaseUnmovedInteraction(ctx: UiComponentContext<UiSliderState>): void {
  const state = ctx.state;
  state.pointerId = null;
  state.lastSentLevel = null;
  state.interactionLevel = null;
  paintSliderLevel(ctx.current(), ctx);
}

function endSliderInteraction(commit: boolean, ctx: UiComponentContext<UiSliderState>): void {
  const node = ctx.current();
  const state = ctx.state;
  state.adjustTimer = clearTimer(state.adjustTimer);
  state.pendingAdjustLevel = null;

  const level = state.interactionLevel;
  state.pointerId = null;
  state.lastAdjustSentAt = null;
  state.lastSentLevel = null;

  // Read before the interaction level is released, or the display falls through to the producer's
  // pre-drag level for one frame.
  state.producerLevelAtRelease = sliderLevel(node);
  state.settledLevel = commit ? level : null;
  state.interactionLevel = null;
  state.settleTimer = clearTimer(state.settleTimer);

  if (commit && level !== null) {
    // The level the interaction landed on is held until the producer answers for it, because that
    // answer may be silence: it refuses the value while the deck is locked or while the integration
    // behind it is unreachable, and an event is fire-and-forget. Without the timeout the pill would sit
    // at a level nothing ever accepted until the next drag.
    state.settleTimer = setTimeout(() => {
      state.settleTimer = null;
      state.settledLevel = null;
      paintSliderLevel(ctx.current(), ctx);
    }, SLIDER_SETTLE_TIMEOUT_MS);
    ctx.emit(node, UiComponentEvents.Change, level);
  }

  paintSliderLevel(node, ctx);
}

function trackSliderTap(ctx: UiComponentContext<UiSliderState>, wasTap: boolean): void {
  const state = ctx.state;
  const node = ctx.current();
  if (!wasTap || !emitsEvent(node, UiComponentEvents.DoublePress)) {
    state.lastTapAt = null;
    return;
  }

  const now = Date.now();
  const near = Math.hypot(state.tapStartX - state.lastTapX, state.tapStartY - state.lastTapY) <= SLIDER_DOUBLE_TAP_DISTANCE_PX;
  if (state.lastTapAt !== null && near && now - state.lastTapAt <= SLIDER_DOUBLE_TAP_WINDOW_MS) {
    state.lastTapAt = null;
    if (ctx.host.flashPressed) ctx.host.flashPressed(node);
    ctx.emit(node, UiComponentEvents.DoublePress);
    return;
  }
  state.lastTapAt = now;
  state.lastTapX = state.tapStartX;
  state.lastTapY = state.tapStartY;
}

export const uiSliderComponent: UiComponentDefinition<UiSliderState> = {
  type: UiComponents.Slider,

  create(doc: Document) {
    return doc.createElement('div');
  },

  createState(): UiSliderState {
    return {
      pointerId: null,
      tapStartX: 0,
      tapStartY: 0,
      tapMoved: false,
      lastTapAt: null,
      lastTapX: 0,
      lastTapY: 0,
      interactionLevel: null,
      settledLevel: null,
      producerLevelAtRelease: 0,
      settleTimer: null,
      adjustTimer: null,
      pendingAdjustLevel: null,
      lastAdjustSentAt: null,
      lastSentLevel: null,
      relative: false,
      startLevel: 0,
      dragLevel: 0,
      lastPointerX: 0,
      lastPointerY: 0,
      levelMoved: false,
    };
  },

  bind(ctx) {
    const element = ctx.element as HTMLElement;
    const state = ctx.state;

    element.addEventListener('pointerdown', (event: Event) => {
      const node = ctx.current();
      // A node with no declared events offers no interaction, so it leaves the pointer to the press
      // handling on whatever encloses this tree.
      if (!nodeClaimsValue(node) || ctx.isDisabled()) return;

      const pointer = event as PointerEvent;
      if (state.pointerId !== null || pointer.button > 0) return;

      event.preventDefault();
      event.stopPropagation();

      state.pointerId = pointer.pointerId;
      state.tapStartX = pointer.clientX;
      state.tapStartY = pointer.clientY;
      state.tapMoved = false;
      state.relative = sliderIsRelative(node);
      if (!state.relative) {
        state.settleTimer = clearTimer(state.settleTimer);
        state.settledLevel = null;
      }

      try {
        // Capture is what keeps the moves arriving once the pointer leaves the box mid-drag. Where it
        // is unavailable the pointerId filter carries the drag and the settle timeout ends it.
        element.setPointerCapture(pointer.pointerId);
      } catch {
        // See above.
      }

      if (state.relative) startRelativeInteraction(pointer, ctx);
      else applySliderLevel(element, pointer, ctx);
    });

    element.addEventListener('pointermove', (event: Event) => {
      const pointer = event as PointerEvent;
      if (state.pointerId === null || pointer.pointerId !== state.pointerId) return;
      event.preventDefault();
      if (Math.hypot(pointer.clientX - state.tapStartX, pointer.clientY - state.tapStartY) > SLIDER_TAP_SLOP_PX) {
        state.tapMoved = true;
      }
      if (state.relative) applyRelativeLevel(element, pointer, ctx);
      else applySliderLevel(element, pointer, ctx);
    });

    element.addEventListener('pointerup', (event: Event) => {
      const pointer = event as PointerEvent;
      if (state.pointerId === null || pointer.pointerId !== state.pointerId) return;
      event.preventDefault();
      event.stopPropagation();
      if (state.relative && !state.levelMoved) releaseUnmovedInteraction(ctx);
      else endSliderInteraction(true, ctx);
      trackSliderTap(ctx, !state.tapMoved);
    });

    element.addEventListener('pointercancel', (event: Event) => {
      const pointer = event as PointerEvent;
      if (state.pointerId === null || pointer.pointerId !== state.pointerId) return;
      // A gesture the OS took over is not a value the user chose to land on, so a moved level is dropped
      // rather than committed; an unmoved relative press keeps the level it was holding.
      if (state.relative && !state.levelMoved) releaseUnmovedInteraction(ctx);
      else endSliderInteraction(false, ctx);
      state.lastTapAt = null;
    });
  },

  paint(node, ctx) {
    const element = ctx.element as HTMLElement;
    const vertical = sliderIsVertical(node);
    ctx.setClassName(element, 'widget-slider');
    ctx.setClass(element, 'widget-slider-vertical', vertical);
    ctx.setClass(element, 'widget-pressable', nodeClaimsValue(node) && !ctx.isDisabled());
    ctx.sizeTo(element, ctx.box);
    const thickness = nodeThicknessPx(node, ctx);
    ctx.setStyle(element, 'min-height', ctx.box.height === null ? px(thickness) : null);

    const track = ctx.part('sliderTrack', 'div');
    ctx.setClassName(track, 'widget-slider-track');
    ctx.setStyle(track, vertical ? 'width' : 'height', px(thickness));
    ctx.setStyle(track, vertical ? 'height' : 'width', null);
    const inset = px(sliderTrackInsetPx(thickness));
    ctx.setStyle(track, vertical ? 'top' : 'left', inset);
    ctx.setStyle(track, vertical ? 'bottom' : 'right', inset);
    ctx.setStyle(track, vertical ? 'left' : 'top', null);
    ctx.setStyle(track, vertical ? 'right' : 'bottom', null);
    ctx.setStyle(track, 'border-radius', px(thickness / 2));

    const fill = ctx.part('sliderFill', 'div', undefined, track);
    ctx.setClassName(fill, 'widget-slider-fill');
    ctx.setStyle(fill, 'border-radius', px(thickness / 2));
    ctx.setStyle(fill, 'background', sliderLevelColor(node));

    const thumb = ctx.part('sliderThumb', 'div');
    ctx.setClassName(thumb, 'widget-slider-thumb');
    paintSliderOriginMark(node, ctx, element, thumb, vertical, thickness);
    const diameter = sliderThumbDiameterPx(thickness);
    ctx.setStyle(thumb, 'width', px(diameter));
    ctx.setStyle(thumb, 'height', px(diameter));
    ctx.setStyle(thumb, 'border', `${sliderThumbStrokePx(thickness)}px solid var(--color-bg-secondary)`);

    paintSliderLevel(node, ctx);
  },

  release(ctx) {
    ctx.state.settleTimer = clearTimer(ctx.state.settleTimer);
    ctx.state.adjustTimer = clearTimer(ctx.state.adjustTimer);
  },

  intrinsicMainPx(node, m) {
    return m.horizontal
      ? 0
      : resolveLength(nodeLength(node, UiComponentProperties.Thickness), m) ?? 0;
  },
};
