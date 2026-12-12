import { UiNode } from '../ui-framework/ui-node.interface';
import { renderUiNode } from './ui-node-renderer';
import { UiRenderHost } from './ui-render-host';
import { PRESS_FEEDBACK_MIN_VISIBLE_MS } from './press-feedback';
import { DEFAULT_WIDGET_BORDER_COLOR, WIDGET_BORDER_WIDTH } from '../domain/widget.interface';
import { activationClaim, findInteractiveNode } from '../ui-framework/node-gestures';
import { createUiComponentRegistry, UI_CORE_COMPONENTS } from '../ui-framework/component-registry';

interface UiTreeFixture {
  root: UiNode;
}

interface LayoutCase {
  basis: number;
  tile: { width: number; height: number };
  nodes: Record<string, Record<string, unknown>>;
}

interface LayoutFixture {
  cases: LayoutCase[];
}

interface MeasuredFixture {
  cases: { basis: number; tile: { width: number; height: number }; nodes: Record<string, { box: { height: number } }> }[];
}

// The table states these heights to 0.1 px; the measured file rounds its boxes to 0.01 px.
const MEASURED_HEIGHT_TOLERANCE_PX = 0.05 + 1e-9;
const OWN_HEIGHT_KEYS = ['height', 'interactiveHeight', 'pressSurfaceHeight'];

declare const __loadWidgetProfileFixture: (name: string) => unknown;

function loadJson<T>(name: string): T {
  return __loadWidgetProfileFixture(name) as T;
}

function loadTree(name: string): UiNode {
  return loadJson<UiTreeFixture>(name).root;
}

function testHost(overrides: Partial<UiRenderHost> = {}): UiRenderHost {
  return {
    localization: { translate: (scope, key) => `${scope}:${key}` },
    resourceUrl: resource => (resource ? `/api/ui/resources/${resource.resourceId}` : null),
    now: () => Date.parse('2026-01-02T03:04:05.000Z'),
    culture: () => 'en-US',
    simpleRendering: () => false,
    fontFamily: () => null,
    fontReady: () => true,
    emit: () => undefined,
    ...overrides,
  };
}

const UNCHECKED_KEYS = new Set([
  'minFontSize', 'offsetY', 'pressTintAlpha', 'pressFadeInMs', 'pressFadeOutMs',
  'lineOpacity', 'areaOpacity',
  'note', 'alignNote', 'bandNote', 'binds', 'paddingBinds', 'gapBinds', 'strokeWidthBinds', 'minWidth',
]);

const ASSERTED_KEYS = new Set([
  'width', 'height', 'contentWidth', 'contentHeight', 'padding', 'gap', 'fontSize', 'role', 'color',
  'size', 'mainSize', 'mainSizeOverFontSize', 'align', 'digits', 'tabular',
  'direction', 'thickness', 'trackLength', 'trackThickness', 'cornerRadius', 'fillLength', 'fillColor',
  'interactive', 'interactiveWidth', 'interactiveHeight', 'thumbRadius', 'thumbRingWidth', 'thumbCentre',
  'fillPainted', 'fillFrom', 'fillLengthAtAnchor', 'fillLengthAt30s',
  'fillStart', 'fillEnd', 'marker',
  'fillOffset', 'originMark', 'originMarkCentre', 'originMarkLength', 'originMarkAcross',
  'background', 'backdropFit', 'backdropWidth', 'backdropOffsetX', 'backdropHeight', 'backdropOffsetY',
  'pressSurfaceWidth', 'pressSurfaceHeight',
  'backdropOpacity', 'ringStyle', 'ringColor', 'ringWidth', 'pressMinVisibleMs',
  'secondaryBackdropFit', 'secondaryBackdropWidth', 'secondaryBackdropHeight', 'secondaryBackdropOffsetX',
  'secondaryBackdropOffsetY', 'secondaryBackdropOpacity', 'secondaryPlacement',
  'fontSize', 'lines', 'textAlign', 'blockAlign',
  'geometry', 'centre', 'secondHand',
  'strokeWidth', 'line', 'area', 'draws', 'paintOrder', 'childBox', 'band',
  'imageEdge', 'transition', 'artworkFit', 'artworkOpacity',
  'secondsFontSize', 'secondsRole',
  'handColor', 'tickColor',
  'renders',
  'transform', 'transformOrigin',
  'borderRadius', 'borderWidth', 'borderStyle', 'borderColor', 'opacity',
  'followsEnd',
  'ariaLabel', 'ariaDescription', 'ariaRole', 'ariaDisabled', 'overflow', 'clipPath', 'maskImage',
  'touchAction', 'refusesEvents',
  'cell', 'cornerRadius', 'glyphEdge', 'arcRadius', 'arcStrokeWidth', 'toggleTrack', 'knobLeft', 'segmentFace',
  'trackRadius', 'faceRadius',
]);

const ROLE_COLOR: Record<string, string> = {
  primary: 'var(--color-text-primary)',
  secondary: 'var(--color-text-secondary)',
  muted: 'var(--color-text-muted)',
};

const ALIGN_TO_ITEMS: Record<string, string> = {
  start: 'flex-start',
  center: 'center',
  end: 'flex-end',
  baseline: 'baseline',
  stretch: 'stretch',
};

function num(style: string): number {
  return parseFloat(style);
}

function rgbNotation(hex: string): string {
  const r = parseInt(hex.slice(1, 3), 16);
  const g = parseInt(hex.slice(3, 5), 16);
  const b = parseInt(hex.slice(5, 7), 16);
  return `rgb(${r}, ${g}, ${b})`;
}

function sameColor(actual: string, expectedHex: string): boolean {
  return actual === expectedHex || actual === rgbNotation(expectedHex);
}

function containsColor(actual: string, expectedHex: string): boolean {
  return actual.includes(expectedHex) || actual.includes(rgbNotation(expectedHex));
}

let container: HTMLElement;

beforeEach(() => {
  container = document.createElement('div');
  document.body.appendChild(container);
});

afterEach(() => container.remove());

function mount(root: UiNode, tile: { width: number; height: number }, basis: number, host = testHost()) {
  return renderUiNode(container, root, tile, null, basis, host);
}

function byId(id: string): HTMLElement {
  const element = container.querySelector(`[data-node-id="${id}"]`);
  if (element === null) throw new Error(`no element with data-node-id="${id}"`);
  return element as HTMLElement;
}

function has(id: string): boolean {
  return container.querySelector(`[data-node-id="${id}"]`) !== null;
}

function contentSizedIds(root: UiNode): Set<string> {
  const ids = new Set<string>();
  const visit = (node: UiNode): void => {
    const stacksVertically = (node.type === 'ui.stack' || node.type === 'ui.button')
      && node.properties?.['direction'] !== 'horizontal';
    for (const child of node.children ?? []) {
      if (stacksVertically && !('mainSize' in (child.properties ?? {})) && child.properties?.['fill'] !== true) {
        ids.add(child.id);
      }
      visit(child);
    }
  };
  visit(root);
  return ids;
}

function measuredHeight(layoutFile: string, testCase: LayoutCase, id: string): number {
  const measured = loadJson<MeasuredFixture>(layoutFile.replace(/-layout\.json$/, '-measured.json'));
  const match = measured.cases.find(candidate => candidate.basis === testCase.basis
    && candidate.tile.width === testCase.tile.width && candidate.tile.height === testCase.tile.height);
  const node = match?.nodes[id];
  if (node === undefined) throw new Error(`${layoutFile}: no measured box for ${id} at basis ${testCase.basis}`);
  return node.box.height;
}

function withoutOwnHeight(spec: Record<string, unknown>): Record<string, unknown> {
  return Object.fromEntries(Object.entries(spec)
    .filter(([key]) => key !== 'contentHeight' && !OWN_HEIGHT_KEYS.includes(key)));
}

function expectHeight(actual: number, expected: number, context: string, measured: boolean): void {
  if (measured) {
    expect(Math.abs(actual - expected)).withContext(`${context}: table ${expected}, measured ${actual}`)
      .toBeLessThanOrEqual(MEASURED_HEIGHT_TOLERANCE_PX);
  } else {
    expect(actual).withContext(context).toBeCloseTo(expected, 2);
  }
}

function ownHeight(layoutFile: string, testCase: LayoutCase, id: string, contentSized: Set<string>): number {
  const el = byId(id);
  if (!contentSized.has(id)) return num(el.style.height);
  expect(el.style.height).withContext(`${id}.height (left to the browser)`).toBe('');
  return measuredHeight(layoutFile, testCase, id);
}

function assertOwnHeight(
  layoutFile: string,
  testCase: LayoutCase,
  id: string,
  spec: Record<string, unknown>,
  contentSized: Set<string>,
): void {
  const measured = contentSized.has(id);
  const height = ownHeight(layoutFile, testCase, id, contentSized);
  for (const key of OWN_HEIGHT_KEYS.filter(key => key in spec)) {
    expectHeight(height, spec[key] as number, `${id}.${key}`, measured);
  }
  if ('contentHeight' in spec) {
    const padding = num(byId(id).style.padding) || 0;
    expectHeight(height - 2 * padding, spec.contentHeight as number, `${id}.contentHeight`, measured);
  }
}

function assertCommon(id: string, spec: Record<string, unknown>): void {
  if ('renders' in spec) {
    // The unsupported node itself never gets an element - resolution jumps straight to whichever
    // fallback negotiated, which is checked separately by asserting that id's own fixture entry.
    expect(has(id)).withContext(`${id} (an unsupported node) should not itself be mounted`).toBeFalse();
    return;
  }

  const el = byId(id);

  if ('width' in spec) {
    expect(num(el.style.width)).withContext(`${id}.width`).toBeCloseTo(spec.width as number, 2);
  }
  if ('height' in spec) {
    expect(num(el.style.height)).withContext(`${id}.height`).toBeCloseTo(spec.height as number, 2);
  }
  if ('padding' in spec) {
    expect(num(el.style.padding)).withContext(`${id}.padding`).toBeCloseTo(spec.padding as number, 2);
  }
  if ('gap' in spec) {
    expect(num(el.style.gap)).withContext(`${id}.gap`).toBeCloseTo(spec.gap as number, 2);
  }
  if ('contentWidth' in spec) {
    const padding = num(el.style.padding) || 0;
    expect(num(el.style.width) - 2 * padding)
      .withContext(`${id}.contentWidth`).toBeCloseTo(spec.contentWidth as number, 2);
  }
  if ('contentHeight' in spec) {
    const padding = num(el.style.padding) || 0;
    expect(num(el.style.height) - 2 * padding)
      .withContext(`${id}.contentHeight`).toBeCloseTo(spec.contentHeight as number, 2);
  }
  if ('size' in spec || 'imageEdge' in spec) {
    // A ui.image's own root div is sized to the box its parent's layout gave it (its "width"/
    // "height" above, constrained on the cross axis by the row/column it sits in) - "size"/"imageEdge"
    // is what the drawn <img> inside is sized to instead, set directly on the <img> by repaintArtwork.
    const value = (spec.size ?? spec.imageEdge) as number;
    const image = el.querySelector('img') as HTMLElement;
    expect(num(image.style.width)).withContext(`${id}.size/imageEdge(width)`).toBeCloseTo(value, 2);
    expect(num(image.style.height)).withContext(`${id}.size/imageEdge(height)`).toBeCloseTo(value, 2);
  }
  if ('fontSize' in spec) {
    expect(num(el.style.fontSize)).withContext(`${id}.fontSize`).toBeCloseTo(spec.fontSize as number, 2);
  }
  if ('mainSize' in spec) {
    // Every fixture using this key places the node in a horizontal row, where main axis == width.
    expect(num(el.style.width)).withContext(`${id}.mainSize`).toBeCloseTo(spec.mainSize as number, 2);
  }
  if ('mainSizeOverFontSize' in spec) {
    expect(num(el.style.width) / num(el.style.fontSize))
      .withContext(`${id}.mainSizeOverFontSize`).toBeCloseTo(spec.mainSizeOverFontSize as number, 2);
  }
  if ('role' in spec && !('color' in spec)) {
    // textFillColor() lets a literal `color` override the role, so a node carrying both (the slider
    // header's label) is checked by the `color` branch below instead - `role` there is informational.
    expect(el.style.color).withContext(`${id}.role`).toBe(ROLE_COLOR[spec.role as string]);
  }
  if ('color' in spec) {
    expect(sameColor(el.style.color, spec.color as string)).withContext(`${id}.color`).toBeTrue();
  }
  if ('align' in spec) {
    expect(el.style.alignItems).withContext(`${id}.align`)
      .toBe(ALIGN_TO_ITEMS[spec.align as string]);
  }
  if ('digits' in spec) {
    expect(el.style.minWidth).withContext(`${id}.digits`).toBe(`${spec.digits}ch`);
  }
  if ('tabular' in spec) {
    expect(el.classList.contains('widget-text-tabular')).withContext(`${id}.tabular`).toBe(spec.tabular as boolean);
  }
  if ('transition' in spec) {
    const eased = el.classList.contains('widget-artwork-eased');
    expect(eased).withContext(`${id}.transition`).toBe(spec.transition === 'crossfade');
  }
  if ('renders' in spec) {
    // The unsupported node itself never gets an element - resolution jumps straight to whichever
    // fallback negotiated, which is checked separately by asserting that id's own fixture entry.
    expect(has(id)).withContext(`${id} (an unsupported node) should not itself be mounted`).toBeFalse();
  }
}

describe('component-profile conformance fixtures: weather tree', () => {
  const tree = loadTree('conformance-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-layout.json');
  const BAR_IDS = new Set(['conformance.rows.2026-07-20.bar', 'conformance.rows.2026-07-21.bar']);

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const id of Object.keys(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const spec = testCase.nodes[id];
          if (BAR_IDS.has(id)) {
            const el = byId(id);
            const track = el.querySelector('.widget-range-bar-track') as HTMLElement;
            const fill = el.querySelector('.widget-range-bar-fill') as HTMLElement;
            expect(num(el.style.width)).withContext(`${id}.width`).toBeCloseTo(spec.width as number, 2);
            expect(num(track.style.height)).withContext(`${id}.thickness`).toBeCloseTo(spec.thickness as number, 2);
            expect(num(fill.style.left)).withContext(`${id}.fillStart`)
              .toBeCloseTo((spec.fillStart as number) * 100, 2);
            expect(num(fill.style.width)).withContext(`${id}.fillEnd`)
              .toBeCloseTo(((spec.fillEnd as number) - (spec.fillStart as number)) * 100, 2);
            const marker = el.querySelector('.widget-range-bar-marker');
            if (spec.marker === null) {
              expect(marker).withContext(`${id}.marker (absent)`).toBeNull();
            } else {
              expect(marker).withContext(`${id}.marker (present)`).not.toBeNull();
            }
            return;
          }
          assertCommon(id, spec);
        });
      }
    });
  }
});

describe('component-profile conformance fixtures: clock tree', () => {
  const tree = loadTree('conformance-clock-tree.json');
  const layout = loadJson<LayoutFixture & {
    referenceInstant: { hourAngle: number; minuteAngle: number; secondAngle: number };
  }>('conformance-clock-layout.json');

  function dialMetrics(el: SVGElement) {
    return {
      width: Number(el.getAttribute('width')),
      height: Number(el.getAttribute('height')),
    };
  }

  function radiusOf(cx: number, cy: number, x: number, y: number): number {
    return Math.hypot(x - cx, y - cy);
  }

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const id of Object.keys(testCase.nodes)) {
        const spec = testCase.nodes[id];

        if (id === 'conformance.dial' || id === 'conformance.dialPlain') {
          it(`resolves the dial geometry of ${id}`, () => {
            const el = byId(id) as unknown as SVGElement;
            const { width, height } = dialMetrics(el);
            expect(width).withContext(`${id}.width`).toBeCloseTo(spec.width as number, 2);
            expect(height).withContext(`${id}.height`).toBeCloseTo(spec.height as number, 2);

            const face = el.querySelector('.widget-clock-dial-face') as SVGCircleElement;
            const cx = Number(face.getAttribute('cx'));
            const cy = Number(face.getAttribute('cy'));
            const geometry = spec.geometry as Record<string, number>;
            expect(Math.min(width, height)).withContext(`${id}.geometry.edge`).toBeCloseTo(geometry.edge, 2);
            expect(Number(face.getAttribute('r'))).withContext(`${id}.geometry.faceRadius`)
              .toBeCloseTo(geometry.faceRadius, 2);

            const ticks = el.querySelectorAll('.widget-clock-dial-tick');
            expect(ticks.length).withContext(`${id} tick count`).toBe(12);
            const major = ticks[0] as SVGLineElement; // index 0: major (index % 3 === 0)
            const minor = ticks[1] as SVGLineElement; // index 1: minor
            expect(radiusOf(cx, cy, Number(major.getAttribute('x1')), Number(major.getAttribute('y1'))))
              .withContext(`${id}.geometry.majorTickInnerRadius`).toBeCloseTo(geometry.majorTickInnerRadius, 2);
            expect(radiusOf(cx, cy, Number(major.getAttribute('x2')), Number(major.getAttribute('y2'))))
              .withContext(`${id}.geometry.tickOuterRadius`).toBeCloseTo(geometry.tickOuterRadius, 2);
            expect(Number(major.getAttribute('stroke-width')))
              .withContext(`${id}.geometry.majorTickStroke`).toBeCloseTo(geometry.majorTickStroke, 2);
            expect(radiusOf(cx, cy, Number(minor.getAttribute('x1')), Number(minor.getAttribute('y1'))))
              .withContext(`${id}.geometry.minorTickInnerRadius`).toBeCloseTo(geometry.minorTickInnerRadius, 2);
            expect(Number(minor.getAttribute('stroke-width')))
              .withContext(`${id}.geometry.minorTickStroke`).toBeCloseTo(geometry.minorTickStroke, 2);

            const hour = el.querySelector('.widget-clock-dial-hand-hour') as SVGLineElement;
            const minute = el.querySelector('.widget-clock-dial-hand-minute') as SVGLineElement;
            expect(radiusOf(cx, cy, Number(hour.getAttribute('x1')), Number(hour.getAttribute('y1'))))
              .withContext(`${id}.geometry.hourTail`).toBeCloseTo(geometry.hourTail, 2);
            expect(radiusOf(cx, cy, Number(hour.getAttribute('x2')), Number(hour.getAttribute('y2'))))
              .withContext(`${id}.geometry.hourTip`).toBeCloseTo(geometry.hourTip, 2);
            expect(Number(hour.getAttribute('stroke-width')))
              .withContext(`${id}.geometry.hourStroke`).toBeCloseTo(geometry.hourStroke, 2);
            expect(radiusOf(cx, cy, Number(minute.getAttribute('x2')), Number(minute.getAttribute('y2'))))
              .withContext(`${id}.geometry.minuteTip`).toBeCloseTo(geometry.minuteTip, 2);
            expect(Number(minute.getAttribute('stroke-width')))
              .withContext(`${id}.geometry.minuteStroke`).toBeCloseTo(geometry.minuteStroke, 2);

            const hub = el.querySelector('.widget-clock-dial-hub') as SVGCircleElement;
            expect(Number(hub.getAttribute('r'))).withContext(`${id}.geometry.hubRadius`)
              .toBeCloseTo(geometry.hubRadius, 2);

            expect(el.querySelector('.widget-clock-dial-hand-second') !== null)
              .withContext(`${id}.secondHand`).toBe(spec.secondHand as boolean);

            if ('centre' in spec) {
              const centre = spec.centre as { x: number; y: number };
              expect(cx).withContext(`${id}.centre.x`).toBeCloseTo(centre.x, 2);
              expect(cy).withContext(`${id}.centre.y`).toBeCloseTo(centre.y, 2);
            }
          });
          continue;
        }

        it(`resolves ${id}`, () => {
          assertCommon(id, spec);
          if ('secondsFontSize' in spec || 'secondsRole' in spec) {
            const seconds = byId(id).querySelector('.widget-dynamic-text-seconds') as HTMLElement;
            if ('secondsFontSize' in spec) {
              expect(num(getComputedStyle(seconds).fontSize)).withContext(`${id}.secondsFontSize`)
                .toBeCloseTo(spec.secondsFontSize as number, 2);
            }
            if ('secondsRole' in spec) {
              expect(seconds.style.color).withContext(`${id}.secondsRole`)
                .toBe(ROLE_COLOR[spec.secondsRole as string]);
            }
          }
        });
      }
    });
  }

  it('points the hands at the fixture\'s named instant (10:09:30 America/New_York)', () => {
    // 2026-01-15 is outside US daylight saving, so America/New_York is a fixed UTC-5 and this instant
    // is unambiguous regardless of the machine running the suite.
    const host = testHost({ now: () => Date.parse('2026-01-15T15:09:30.000Z') });
    mount(tree, { width: 240, height: 480 }, 240, host);

    const el = byId('conformance.dial') as unknown as SVGElement;
    const face = el.querySelector('.widget-clock-dial-face') as SVGCircleElement;
    const cx = Number(face.getAttribute('cx'));
    const cy = Number(face.getAttribute('cy'));

    const angleOf = (selector: string, tail: number): number => {
      const hand = el.querySelector(selector) as SVGLineElement;
      const x2 = Number(hand.getAttribute('x2'));
      const y2 = Number(hand.getAttribute('y2'));
      // Degrees clockwise from twelve, matching dialAngles()'s own convention.
      const degrees = (Math.atan2(x2 - cx, cy - y2) * 180) / Math.PI;
      return ((degrees % 360) + 360) % 360;
    };

    expect(angleOf('.widget-clock-dial-hand-hour', 0)).toBeCloseTo(layout.referenceInstant.hourAngle, 1);
    expect(angleOf('.widget-clock-dial-hand-minute', 0)).toBeCloseTo(layout.referenceInstant.minuteAngle, 1);
    expect(angleOf('.widget-clock-dial-hand-second', 0)).toBeCloseTo(layout.referenceInstant.secondAngle, 1);
  });
});

describe('component-profile conformance fixtures: slider tree', () => {
  const tree = loadTree('conformance-slider-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-slider-layout.json');
  const SLIDER_IDS = new Set([
    'conformance.track', 'conformance.column', 'conformance.plain', 'conformance.empty',
  ]);
  const contentSized = contentSizedIds(tree);

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const id of Object.keys(testCase.nodes)) {
        const spec = testCase.nodes[id];

        if (!SLIDER_IDS.has(id)) {
          it(`resolves ${id}`, () => {
            assertCommon(id, 'height' in spec ? withoutOwnHeight(spec) : spec);
            if ('height' in spec) assertOwnHeight('conformance-slider-layout.json', testCase, id, spec, contentSized);
          });
          continue;
        }

        it(`resolves the geometry of ${id}`, () => {
          const el = byId(id);
          const vertical = el.classList.contains('widget-slider-vertical');
          expect(vertical ? 'vertical' : 'horizontal').withContext(`${id}.direction`).toBe(spec.direction as string);
          expect(num(el.style.width)).withContext(`${id}.width/interactiveWidth`)
            .toBeCloseTo(spec.width as number, 2);
          expect(num(el.style.width)).withContext(`${id}.interactiveWidth`)
            .toBeCloseTo(spec.interactiveWidth as number, 2);
          assertOwnHeight('conformance-slider-layout.json', testCase, id, spec, contentSized);
          if (contentSized.has(id)) {
            expect(num(el.style.minHeight)).withContext(`${id}.height (held at the track)`)
              .toBeCloseTo(spec.trackThickness as number, 2);
          }

          const trackLength = vertical ? num(el.style.height) : num(el.style.width);
          expect(trackLength).withContext(`${id}.trackLength`).toBeCloseTo(spec.trackLength as number, 2);

          const track = el.querySelector('.widget-slider-track') as HTMLElement;
          const trackThickness = num(vertical ? track.style.width : track.style.height);
          expect(trackThickness).withContext(`${id}.trackThickness`).toBeCloseTo(spec.trackThickness as number, 2);
          expect(num(track.style.borderRadius)).withContext(`${id}.cornerRadius`)
            .toBeCloseTo(spec.cornerRadius as number, 2);

          const fill = el.querySelector('.widget-slider-fill') as HTMLElement;
          const fillFraction = num(vertical ? fill.style.height : fill.style.width) / 100;
          expect(fillFraction * trackLength).withContext(`${id}.fillLength`)
            .toBeCloseTo(spec.fillLength as number, 2);
          if ('fillOffset' in spec) {
            const offset = num(vertical ? fill.style.bottom : fill.style.left) / 100;
            expect(offset * trackLength).withContext(`${id}.fillOffset`).toBeCloseTo(spec.fillOffset as number, 2);
          }

          const mark = el.querySelector(':scope > .widget-slider-origin') as HTMLElement | null;
          if ('originMark' in spec) {
            expect(mark !== null).withContext(`${id}.originMark`).toBe(spec.originMark as boolean);
          }
          if (mark !== null && 'originMarkCentre' in spec) {
            const markLength = num(vertical ? mark.style.height : mark.style.width);
            const markOffset = num(vertical ? mark.style.bottom : mark.style.left);
            expect(markOffset + markLength / 2).withContext(`${id}.originMarkCentre`)
              .toBeCloseTo(spec.originMarkCentre as number, 2);
            expect(markLength).withContext(`${id}.originMarkLength`).toBeCloseTo(spec.originMarkLength as number, 2);
            expect(num(vertical ? mark.style.width : mark.style.height)).withContext(`${id}.originMarkAcross`)
              .toBeCloseTo(spec.originMarkAcross as number, 2);
          }

          if ('fillColor' in spec) {
            if (spec.fillColor === 'reader-accent') {
              expect(fill.style.background).withContext(`${id}.fillColor`).toContain('--color-accent');
            } else {
              expect(sameColor(fill.style.background, spec.fillColor as string))
                .withContext(`${id}.fillColor`).toBeTrue();
            }
          }

          expect(el.classList.contains('widget-pressable')).withContext(`${id}.interactive`)
            .toBe(spec.interactive as boolean);

          const thumb = el.querySelector('.widget-slider-thumb') as HTMLElement;
          // jsdom's CSSOM does not expand the `border` shorthand into `border-width` when the colour
          // is a `var(...)` reference (as it always is here), so `.borderWidth` reads back empty -
          // parsed off the shorthand string itself instead.
          const strokeMatch = /^([\d.]+)px/.exec(thumb.style.border);
          if (strokeMatch === null) throw new Error(`unparseable thumb border on ${id}: ${thumb.style.border}`);
          const stroke = Number(strokeMatch[1]);
          expect(stroke).withContext(`${id}.thumbRingWidth`).toBeCloseTo(spec.thumbRingWidth as number, 2);

          // The DOM carries the thumb's leading edge, not its centre: sliderThumbOffsetPx() pulls the
          // centre back by the element's own radius and stroke so the border box lands where the
          // centre should be. Adding both back is what recovers the centre the fixture pins.
          const offsetStyle = vertical ? thumb.style.bottom : thumb.style.left;
          const offset = num(offsetStyle);
          const diameter = num(thumb.style.width);
          const centre = offset + diameter / 2 + stroke;
          expect(centre).withContext(`${id}.thumbCentre`).toBeCloseTo(spec.thumbCentre as number, 2);
        });

        it(`draws the thumb at the pinned radius on ${id}`, () => {
          // The ring is a CSS border on a content-box element, so three radii exist and only one of
          // them is `thumbRadius`: the fixture pins the ring's centre line, which is what its own
          // inset rule refers to when it says the centre sits `radius + ringWidth / 2` from each end.
          // Measuring the content box instead would read a disc a stroke narrower and call it wrong.
          const el = byId(id);
          const thumb = el.querySelector('.widget-slider-thumb') as HTMLElement;
          // Same shorthand-parsing reason as above: jsdom will not give back `border-width` here.
          const ringMatch = /^([\d.]+)px/.exec(thumb.style.border);
          if (ringMatch === null) throw new Error(`unparseable thumb border on ${id}: ${thumb.style.border}`);
          const centreLineRadius = num(thumb.style.width) / 2 + Number(ringMatch[1]) / 2;

          expect(centreLineRadius).toBeCloseTo(spec.thumbRadius as number, 2);
        });
      }
    });
  }
});

describe('component-profile conformance fixtures: action-button tree', () => {
  const tree = loadTree('conformance-action-button-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-action-button-layout.json');
  const contentSized = contentSizedIds(tree);
  let realObserver: unknown;
  let observers: Array<{ callback: (entries: unknown[]) => void; targets: Element[] }>;

  beforeEach(() => {
    observers = [];
    realObserver = (globalThis as Record<string, unknown>)['ResizeObserver'];
    (globalThis as Record<string, unknown>)['ResizeObserver'] = function (callback: (entries: unknown[]) => void) {
      const observer = { callback, targets: [] as Element[] };
      observers.push(observer);
      return {
        observe: (target: Element) => observer.targets.push(target),
        unobserve: (target: Element) => observer.targets.splice(observer.targets.indexOf(target), 1),
        disconnect: () => observer.targets.splice(0),
      };
    };
  });

  afterEach(() => {
    (globalThis as Record<string, unknown>)['ResizeObserver'] = realObserver;
  });

  // jsdom lays nothing out, so each observed button is handed the border box the browser measured.
  function layOutButtons(testCase: LayoutCase): void {
    for (const observer of observers) {
      const entries = observer.targets
        .filter(target => target.classList.contains('widget-button'))
        .map(target => {
          const height = measuredHeight('conformance-action-button-layout.json', testCase,
            target.getAttribute('data-node-id')!);
          return { target, borderBoxSize: [{ blockSize: height, inlineSize: 0 }], contentRect: { height } };
        });
      if (entries.length > 0) observer.callback(entries);
    }
  }

  const LABEL_ID: Record<string, string> = {
    'conformance.full': 'conformance.full.title',
    'conformance.press': 'conformance.press.label',
    'conformance.boundary': 'conformance.boundary.label',
    'conformance.silent': 'conformance.silent.label',
  };

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const id of Object.keys(testCase.nodes)) {
        const spec = testCase.nodes[id];
        if (id === 'conformance') {
          it('resolves the root stack', () => assertCommon(id, spec));
          continue;
        }

        it(`resolves the box, background and label of ${id}`, () => {
          // fontSize on a button's own fixture entry describes its label's font, not the button's own
          // (buttons carry no font-size of their own) - assertCommon() below is for the button's box.
          const { fontSize: _labelFontSize, ...boxSpec } = spec;
          assertCommon(id, withoutOwnHeight(boxSpec));
          assertOwnHeight('conformance-action-button-layout.json', testCase, id, spec, contentSized);
          const el = byId(id);
          if ('pressSurfaceWidth' in spec) {
            expect(num(el.style.width)).withContext(`${id}.pressSurfaceWidth`)
              .toBeCloseTo(spec.pressSurfaceWidth as number, 2);
          }
          if ('cornerRadius' in spec) {
            layOutButtons(testCase);
            expect(num(el.style.borderRadius)).withContext(`${id}.cornerRadius`)
              .toBeCloseTo(spec.cornerRadius as number, 1);
          }

          if ('background' in spec) {
            if (spec.background === 'reader-accent') {
              expect(el.style.background).withContext(`${id}.background`).toContain('--color-accent');
            } else {
              expect(sameColor(el.style.background, spec.background as string))
                .withContext(`${id}.background`).toBeTrue();
            }
          }

          const labelId = LABEL_ID[id];
          const label = byId(labelId);
          if ('fontSize' in spec) {
            expect(num(label.style.fontSize)).withContext(`${id}.fontSize (label)`)
              .toBeCloseTo(spec.fontSize as number, 2);
          }
          if ('lines' in spec) {
            const clamped = label.classList.contains('widget-text-clamp');
            expect(clamped).withContext(`${id}.lines (clamp class)`).toBe((spec.lines as number) > 1);
          }
          if ('textAlign' in spec) {
            expect(label.style.textAlign).withContext(`${id}.textAlign`).toBe(spec.textAlign as string);
          }
          if ('blockAlign' in spec) {
            expect(el.style.alignItems).withContext(`${id}.blockAlign`)
              .toBe(ALIGN_TO_ITEMS[spec.blockAlign as string]);
          }
        });

        if ('backdropFit' in spec) {
          it(`resolves the backdrop rect of ${id}`, () => {
            const el = byId(id);
            const image = el.querySelector('.widget-button-artwork') as HTMLImageElement;
            expect(image.style.objectFit).withContext(`${id}.backdropFit`).toBe(spec.backdropFit as string);
            expect(num(image.style.opacity)).withContext(`${id}.backdropOpacity`)
              .toBeCloseTo(spec.backdropOpacity as number, 2);

            const match = /translate\(([-\d.]+)%,\s*([-\d.]+)%\)\s*scale\(([\d.]+)\)/.exec(image.style.transform);
            if (match === null) throw new Error(`unparseable transform on ${id}: ${image.style.transform}`);
            const [, offsetXPct, offsetYPct, zoom] = match.map(Number as unknown as (s: string) => number);

            const ownWidth = num(el.style.width);
            expect(ownWidth * zoom).withContext(`${id}.backdropWidth`).toBeCloseTo(spec.backdropWidth as number, 2);
            expect((offsetXPct / 100) * ownWidth).withContext(`${id}.backdropOffsetX`)
              .toBeCloseTo(spec.backdropOffsetX as number, 2);
            const height = ownHeight('conformance-action-button-layout.json', testCase, id, contentSized);
            const measured = contentSized.has(id);
            expectHeight(height * zoom, spec.backdropHeight as number, `${id}.backdropHeight`, measured);
            expectHeight((offsetYPct / 100) * height, spec.backdropOffsetY as number, `${id}.backdropOffsetY`, measured);
          });
        }

        if ('secondaryBackdropFit' in spec) {
          it(`resolves the second backdrop rect and its placement of ${id}`, () => {
            const el = byId(id);
            const image = el.querySelector('.widget-button-artwork-secondary') as HTMLImageElement;
            expect(image).withContext(`${id} draws a second artwork`).not.toBeNull();
            expect(image.classList.contains('widget-button-artwork')).withContext(`${id} keeps its own layer class`)
              .toBeFalse();
            expect(image.classList.contains(`widget-button-artwork-secondary-${spec.secondaryPlacement as string}`))
              .withContext(`${id}.secondaryPlacement`).toBeTrue();
            expect(image.style.objectFit).withContext(`${id}.secondaryBackdropFit`)
              .toBe(spec.secondaryBackdropFit as string);
            expect(image.getAttribute('data-object-fit')).withContext(`${id} data-object-fit`)
              .toBe(spec.secondaryBackdropFit as string);
            expect(num(image.style.opacity)).withContext(`${id}.secondaryBackdropOpacity`)
              .toBeCloseTo(spec.secondaryBackdropOpacity as number, 2);

            const match = /translate\(([-\d.]+)%,\s*([-\d.]+)%\)\s*scale\(([\d.]+)\)/.exec(image.style.transform);
            if (match === null) throw new Error(`unparseable transform on ${id}: ${image.style.transform}`);
            const [, offsetXPct, offsetYPct, zoom] = match.map(Number as unknown as (s: string) => number);

            const ownWidth = num(el.style.width);
            expect(ownWidth * zoom).withContext(`${id}.secondaryBackdropWidth`)
              .toBeCloseTo(spec.secondaryBackdropWidth as number, 2);
            expect((offsetXPct / 100) * ownWidth).withContext(`${id}.secondaryBackdropOffsetX`)
              .toBeCloseTo(spec.secondaryBackdropOffsetX as number, 2);
            const height = ownHeight('conformance-action-button-layout.json', testCase, id, contentSized);
            const measured = contentSized.has(id);
            expectHeight(height * zoom, spec.secondaryBackdropHeight as number, `${id}.secondaryBackdropHeight`, measured);
            expectHeight((offsetYPct / 100) * height, spec.secondaryBackdropOffsetY as number,
              `${id}.secondaryBackdropOffsetY`, measured);
          });
        }

        const ringWidthAtDeckScale = (overlay: HTMLElement, deckScale: number): number => {
          const declared = overlay.style.getPropertyValue('--wb-width');
          const divided = /^calc\(([\d.]+)px \/ var\(--deck-scale, 1\)\)$/.exec(declared);
          if (divided !== null) return Number(divided[1]) / deckScale;
          const plain = /^([\d.]+)px$/.exec(declared);
          expect(plain).withContext(`unreadable --wb-width: ${declared}`).not.toBeNull();
          return Number(plain?.[1]);
        };

        it(`resolves the ring and press feedback of ${id}`, () => {
          const el = byId(id);
          const overlay = el.querySelector('.widget-button-ring') as HTMLElement | null;

          if (spec.ringStyle === null) {
            expect(overlay).withContext(`${id}.ringStyle (none)`).toBeNull();
          } else {
            expect(overlay).withContext(`${id}.ringStyle (present)`).not.toBeNull();
            const ring = overlay!.querySelector('.ring') as HTMLElement;
            expect(ring.classList.contains(`wb-${spec.ringStyle}`)).withContext(`${id}.ringStyle`).toBeTrue();
            // The ring lives inside the tile content the deck scale is applied to, so it declares a
            // width that divides that scale back out. These fixtures are measured in reference
            // pixels - deck scale 1 - which is what the declaration has to come out as here.
            expect(ringWidthAtDeckScale(overlay!, 1)).withContext(`${id}.ringWidth`)
              .toBeCloseTo(WIDGET_BORDER_WIDTH, 6);
            expect(spec.ringWidth as number).withContext(`${id}.ringWidth (fixture constant)`)
              .toBe(WIDGET_BORDER_WIDTH);

            const expectedColor = spec.ringColor === 'reader-cycled'
              // "reader-cycled" is the hue-shift ring with no borderColor: resolveWidgetBorder() falls
              // back to this static base colour, which a stylesheet animation then hue-rotates - the
              // JS side of the contract is the base colour, not the animation.
              ? DEFAULT_WIDGET_BORDER_COLOR
              : spec.ringColor as string;
            expect(ring.style.getPropertyValue('--wb-color')).withContext(`${id}.ringColor`).toBe(expectedColor);
          }

          expect(PRESS_FEEDBACK_MIN_VISIBLE_MS).withContext(`${id}.pressMinVisibleMs`)
            .toBe(spec.pressMinVisibleMs as number);
        });
      }
    });
  }
});

describe('component-profile conformance fixtures: music-player tree', () => {
  const tree = loadTree('conformance-music-player-tree.json');
  const layout = loadJson<LayoutFixture & {
    runs: {
      atAnchor: Record<string, string>;
      at30sAfterAnchor: Record<string, string>;
    };
  }>('conformance-music-player-layout.json');
  const ANCHOR_MS = Date.parse('2026-08-25T12:00:00.000Z');

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      let nowMs: number;
      let handle: ReturnType<typeof mount>;

      beforeEach(() => {
        nowMs = ANCHOR_MS;
        handle = mount(tree, testCase.tile, testCase.basis, testHost({ now: () => nowMs }));
      });

      function retick(): void {
        nowMs = ANCHOR_MS + 30_000;
        handle.update(tree, testCase.tile, null, testCase.basis);
      }

      for (const id of Object.keys(testCase.nodes)) {
        const spec = testCase.nodes[id];

        if (id in layout.runs.atAnchor) {
          it(`formats the run for ${id} at the anchor and 30s after it`, () => {
            expect(byId(id).textContent).withContext(`${id}@anchor`).toBe(layout.runs.atAnchor[id]);
            if ('fontSize' in spec) {
              expect(num(byId(id).style.fontSize)).withContext(`${id}.fontSize`)
                .toBeCloseTo(spec.fontSize as number, 2);
            }
            retick();
            expect(byId(id).textContent).withContext(`${id}@+30s`).toBe(layout.runs.at30sAfterAnchor[id]);
          });
          continue;
        }

        if (id.endsWith('.progress')) {
          it(`resolves the progress geometry of ${id}`, () => {
            const el = byId(id);
            const track = el.querySelector('.widget-range-bar-track') as HTMLElement;
            if ('width' in spec) expect(num(el.style.width)).withContext(`${id}.width`).toBeCloseTo(spec.width as number, 2);
            expect(num(track.style.height)).withContext(`${id}.trackThickness`)
              .toBeCloseTo(spec.trackThickness as number, 2);
            expect(num(track.style.borderRadius)).withContext(`${id}.cornerRadius`)
              .toBeCloseTo(spec.cornerRadius as number, 2);

            const readFillLength = () => {
              const fill = el.querySelector('.widget-progress-fill') as HTMLElement | null;
              if (fill === null) return 0;
              expect(fill.style.left).withContext(`${id}.fillFrom`).toBe('0%');
              return (num(fill.style.width) / 100) * num(el.style.width);
            };
            expect(readFillLength()).withContext(`${id}.fillLengthAtAnchor`)
              .toBeCloseTo(spec.fillLengthAtAnchor as number, 2);

            const fillEl = () => el.querySelector('.widget-progress-fill') as HTMLElement | null;
            if ('fillColor' in spec) {
              const fill = fillEl()!;
              // progressFillStyle() always builds a two-stop gradient, even where start === end colour.
              const matched = spec.fillColor === 'reader-accent'
                ? fill.style.background.includes('--color-accent')
                : containsColor(fill.style.background, spec.fillColor as string);
              expect(matched).withContext(`${id}.fillColor ${fill.style.background}`).toBeTrue();
            }

            retick();
            expect(readFillLength()).withContext(`${id}.fillLengthAt30s`)
              .toBeCloseTo(spec.fillLengthAt30s as number, 2);
          });
          continue;
        }

        it(`resolves ${id}`, () => {
          assertCommon(id, spec);
          const el = byId(id);

          if ('artworkFit' in spec || 'artworkOpacity' in spec) {
            const image = el.querySelector('.widget-button-artwork') as HTMLImageElement;
            if ('artworkFit' in spec) {
              expect(image.style.objectFit).withContext(`${id}.artworkFit`).toBe(spec.artworkFit as string);
            }
            if ('artworkOpacity' in spec) {
              expect(num(image.style.opacity)).withContext(`${id}.artworkOpacity`)
                .toBeCloseTo(spec.artworkOpacity as number, 2);
            }
          }
        });
      }

      it('dims and desaturates the paused cover the way the fixture states', () => {
        const image = byId('conformance.paused.cover').querySelector('img') as HTMLImageElement;
        expect(image.style.filter).toBe('brightness(0.6) saturate(0.55)');
      });
    });
  }
});

describe('component-profile conformance fixtures: history-graph tree', () => {
  const tree = loadTree('conformance-history-graph-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-history-graph-layout.json');

  function parsePathPoints(d: string): Array<{ x: number; y: number }> {
    return d
      .slice(1) // drop the leading "M"
      .split('L')
      .map(segment => {
        const [x, y] = segment.trim().split(/\s+/).map(Number);
        return { x, y };
      });
  }

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      it('paints the layer\'s children in declaration order, furthest back first', () => {
        const root = byId('conformance');
        const order = Array.from(root.children)
          .filter(child => child.hasAttribute('data-node-id'))
          .map(child => child.getAttribute('data-node-id'));
        expect(order).toEqual((testCase.nodes['conformance'].paintOrder as string[]));
      });

      it('sizes the layer to the whole content box', () => {
        const root = byId('conformance');
        const box = testCase.nodes['conformance'].childBox as { width: number; height: number };
        expect(num(root.style.width)).toBeCloseTo(box.width, 2);
        expect(num(root.style.height)).toBeCloseTo(box.height, 2);
      });

      for (const id of Object.keys(testCase.nodes)) {
        if (id === 'conformance') continue;
        const spec = testCase.nodes[id];

        if ('line' in spec) {
          it(`plots the line and area of ${id}`, () => {
            const el = byId(id) as unknown as SVGElement;
            expect(Number(el.getAttribute('width'))).withContext(`${id}.width`).toBeCloseTo(spec.width as number, 2);
            expect(Number(el.getAttribute('height'))).withContext(`${id}.height`)
              .toBeCloseTo(spec.height as number, 2);

            const line = el.querySelector('.widget-chart-line') as SVGPathElement;
            expect(Number(line.getAttribute('stroke-width'))).withContext(`${id}.strokeWidth`)
              .toBeCloseTo(spec.strokeWidth as number, 2);

            const points = parsePathPoints(line.getAttribute('d')!);
            const expected = spec.line as Array<{ x: number; y: number }>;
            expect(points.length).withContext(`${id}.line.length`).toBe(expected.length);
            for (let i = 0; i < expected.length; i++) {
              expect(points[i].x).withContext(`${id}.line[${i}].x`).toBeCloseTo(expected[i].x, 1);
              expect(points[i].y).withContext(`${id}.line[${i}].y`).toBeCloseTo(expected[i].y, 1);
            }

            const area = el.querySelector('.widget-chart-area') as SVGPathElement;
            const areaD = area.getAttribute('d')!;
            const bottom = spec.height as number;
            const right = spec.width as number;
            expect(areaD.startsWith(`M0 ${bottom}`)).withContext(`${id}.area (starts at the foot)`).toBeTrue();
            expect(areaD.endsWith(`${right} ${bottom} Z`)).withContext(`${id}.area (closes at the foot)`).toBeTrue();
          });
          continue;
        }

        if ('draws' in spec) {
          it(`draws nothing at all for the empty series on ${id}`, () => {
            const el = byId(id);
            expect(el.querySelector('.widget-chart-line')).withContext(`${id} line`).toBeNull();
            expect(el.querySelector('.widget-chart-area')).withContext(`${id} area`).toBeNull();
          });
          continue;
        }

        it(`resolves ${id}`, () => assertCommon(id, spec));
      }
    });
  }
});

describe('component-profile conformance fixtures: clock formats tree', () => {
  const tree = loadTree('conformance-clock-formats-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-clock-formats-layout.json');

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const id of Object.keys(testCase.nodes)) {
        const spec = testCase.nodes[id];

        if (id === 'conformance.dialTinted') {
          it(`tints ${id}`, () => {
            const el = byId(id) as unknown as SVGElement;
            expect(Number(el.getAttribute('width'))).withContext(`${id}.width`)
              .toBeCloseTo(spec.width as number, 2);
            expect(Number(el.getAttribute('height'))).withContext(`${id}.height`)
              .toBeCloseTo(spec.height as number, 2);

            // The tint reaches every mark the dial would otherwise draw in a text colour, and stops
            // there: a second hand that followed it would stop reading against the face.
            for (const className of ['widget-clock-dial-hand-hour', 'widget-clock-dial-hand-minute']) {
              const hand = el.querySelector(`.${className}`) as SVGElement;
              expect(sameColor(hand.style.stroke, spec.handColor as string))
                .withContext(`${id}.handColor (${className})`).toBeTrue();
            }
            for (const tick of Array.from(el.querySelectorAll('.widget-clock-dial-tick'))) {
              expect(sameColor((tick as SVGElement).style.stroke, spec.tickColor as string))
                .withContext(`${id}.tickColor`).toBeTrue();
            }

            const second = el.querySelector('.widget-clock-dial-hand-second') as SVGElement;
            expect(second !== null).withContext(`${id}.secondHand`).toBe(spec.secondHand as boolean);
            expect(second.style.stroke).withContext(`${id} second hand keeps the accent`)
              .toBe('var(--color-accent)');
          });
          continue;
        }

        it(`resolves ${id}`, () => {
          if (id === 'conformance') {
            expect(sameColor(byId(id).style.backgroundColor, spec.background as string))
              .withContext(`${id}.background`).toBeTrue();
          }
          assertCommon(id, spec);
        });
      }
    });
  }
});

describe('component-profile conformance fixtures: gauge tree', () => {
  const tree = loadTree('conformance-gauge-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-gauge-layout.json');

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const [id, spec] of Object.entries(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const element = byId(id);
          for (const prefix of ['', '-webkit-']) {
            expect(element.style.getPropertyValue(`${prefix}transform`)).withContext(`${id} ${prefix}transform`)
              .toBe((spec.transform as string | null) ?? '');
            expect(element.style.getPropertyValue(`${prefix}transform-origin`))
              .withContext(`${id} ${prefix}transform-origin`).toBe((spec.transformOrigin as string | null) ?? '');
          }

          const box = spec.childBox as { width: number; height: number };
          const children = Array.from(element.children).filter(child => child.hasAttribute('data-node-id'));
          expect(children.length).withContext(`${id} children`).toBeGreaterThan(0);
          for (const child of children as HTMLElement[]) {
            expect(num(child.style.width)).withContext(`${id} child width`).toBeCloseTo(box.width, 2);
            if (child.style.height !== '') {
              expect(num(child.style.height)).withContext(`${id} child height`).toBeCloseTo(box.height, 2);
            }
          }
        });
      }
    });
  }
});

describe('component-profile conformance fixtures: building-blocks tree', () => {
  const tree = loadTree('conformance-building-blocks-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-building-blocks-layout.json');
  type Rect = { left: number; top: number; width: number; height: number };
  const arcRadius = (el: Element) => num((el.querySelector('.widget-gauge-track')!.getAttribute('d') ?? '').split(' A ')[1]);

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const [id, spec] of Object.entries(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const el = byId(id);
          const cell = spec.cell as Rect;
          expect(num(el.style.left)).withContext(`${id}.cell.left`).toBeCloseTo(cell.left, 2);
          expect(num(el.style.top)).withContext(`${id}.cell.top`).toBeCloseTo(cell.top, 2);
          const width = el.style.width !== '' ? num(el.style.width) : num(el.getAttribute('width') ?? '');
          const height = el.style.height !== '' ? num(el.style.height) : num(el.getAttribute('height') ?? '');
          expect(width).withContext(`${id}.cell.width`).toBeCloseTo(cell.width, 2);
          expect(height).withContext(`${id}.cell.height`).toBeCloseTo(cell.height, 2);

          if ('cornerRadius' in spec) {
            expect(el.querySelector('path')!.getAttribute('d')).withContext(`${id}.cornerRadius`)
              .toContain(`A ${spec.cornerRadius} ${spec.cornerRadius} 0 0 1`);
          }
          if ('strokeWidth' in spec) {
            expect(num(el.querySelector('path')!.getAttribute('stroke-width') ?? '')).withContext(`${id}.strokeWidth`)
              .toBeCloseTo(spec.strokeWidth as number, 2);
          }
          if ('glyphEdge' in spec) {
            expect(num((el.querySelector('.widget-icon-glyph') as HTMLElement).style.width))
              .withContext(`${id}.glyphEdge`).toBeCloseTo(spec.glyphEdge as number, 2);
          }
          if ('arcRadius' in spec) {
            expect(arcRadius(el)).withContext(`${id}.arcRadius`).toBeCloseTo(spec.arcRadius as number, 2);
          }
          if ('arcStrokeWidth' in spec) {
            expect(num(el.querySelector('.widget-gauge-track')!.getAttribute('stroke-width') ?? ''))
              .withContext(`${id}.arcStrokeWidth`).toBeCloseTo(spec.arcStrokeWidth as number, 2);
          }
          if ('thumbRadius' in spec) {
            expect(num(el.querySelector('.widget-dial-thumb')!.getAttribute('r') ?? ''))
              .withContext(`${id}.thumbRadius`).toBeCloseTo(spec.thumbRadius as number, 2);
          }
          if ('toggleTrack' in spec) {
            const track = el.querySelector('.widget-toggle-track') as HTMLElement;
            const rect = spec.toggleTrack as Rect;
            expect(num(track.style.left)).withContext(`${id}.toggleTrack.left`).toBeCloseTo(rect.left, 2);
            expect(num(track.style.top)).withContext(`${id}.toggleTrack.top`).toBeCloseTo(rect.top, 2);
            expect(num(track.style.width)).withContext(`${id}.toggleTrack.width`).toBeCloseTo(rect.width, 2);
            expect(num(track.style.height)).withContext(`${id}.toggleTrack.height`).toBeCloseTo(rect.height, 2);
          }
          if ('knobLeft' in spec) {
            expect(num((el.querySelector('.widget-toggle-knob') as HTMLElement).style.left))
              .withContext(`${id}.knobLeft`).toBeCloseTo(spec.knobLeft as number, 2);
          }
          if ('segmentFace' in spec) {
            const face = el.querySelector('.widget-segmented-face') as HTMLElement;
            const rect = spec.segmentFace as Rect;
            expect(num(face.style.left)).withContext(`${id}.segmentFace.left`).toBeCloseTo(rect.left, 2);
            expect(num(face.style.width)).withContext(`${id}.segmentFace.width`).toBeCloseTo(rect.width, 2);
          }
        });
      }
    });
  }

  it('paints the gauge track in its trackColor and leaves the dial track to the theme', () => {
    const first = layout.cases[0];
    mount(tree, first.tile, first.basis);

    expect((byId('conformance.gauge').querySelector('.widget-gauge-track') as SVGElement).style.stroke)
      .toBe('rgb(58, 58, 60)');
    expect((byId('conformance.dial').querySelector('.widget-gauge-track') as SVGElement).style.stroke).toBe('');
  });
});

describe('component-profile conformance fixtures: container-length tree', () => {
  const tree = loadTree('conformance-container-length-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-container-length-layout.json');
  type Rect = { left: number; top: number; width: number; height: number };

  for (const testCase of layout.cases) {
    describe(`tile ${testCase.tile.width}x${testCase.tile.height}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const [id, spec] of Object.entries(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const el = byId(id);
          if ('cell' in spec) {
            const cell = spec.cell as Rect;
            expect(num(el.style.left)).withContext(`${id}.cell.left`).toBeCloseTo(cell.left, 2);
            expect(num(el.style.top)).withContext(`${id}.cell.top`).toBeCloseTo(cell.top, 2);
            expect(num(el.style.width)).withContext(`${id}.cell.width`).toBeCloseTo(cell.width, 2);
            if (el.style.height !== '') {
              expect(num(el.style.height)).withContext(`${id}.cell.height`).toBeCloseTo(cell.height, 2);
            }
          }
          if ('fontSize' in spec) {
            expect(num(el.style.fontSize)).withContext(`${id}.fontSize`).toBeCloseTo(spec.fontSize as number, 2);
          }
          if ('arcStrokeWidth' in spec) {
            expect(num(el.querySelector('.widget-gauge-track')!.getAttribute('stroke-width') ?? ''))
              .withContext(`${id}.arcStrokeWidth`).toBeCloseTo(spec.arcStrokeWidth as number, 2);
          }
          if ('glyphEdge' in spec) {
            expect(num((el.querySelector('.widget-icon-glyph') as HTMLElement).style.width))
              .withContext(`${id}.glyphEdge`).toBeCloseTo(spec.glyphEdge as number, 2);
          }
        });
      }
    });
  }
});

describe('component-profile conformance fixtures: modifier tree', () => {
  const tree = loadTree('conformance-modifier-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-modifier-layout.json');

  function normalized(name: string, value: string): string {
    const probe = document.createElement('div');
    probe.style.setProperty(name, value);
    return probe.style.getPropertyValue(name);
  }

  function pointer(type: string): Event {
    const event = new Event(type, { bubbles: true }) as Event & { pointerId: number; button: number };
    event.pointerId = 1;
    event.button = 0;
    return event;
  }

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      let emitted: string[];

      beforeEach(() => {
        emitted = [];
        mount(tree, testCase.tile, testCase.basis, testHost({ emit: (_node, name) => emitted.push(name) }));
      });

      for (const [id, spec] of Object.entries(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const el = byId(id);
          const style = (name: string) => el.style.getPropertyValue(name);
          const pixels = (key: string, name: string) => {
            if (!(key in spec)) return;
            if (spec[key] === null) expect(style(name)).withContext(`${id}.${key}`).toBe('');
            else expect(num(style(name))).withContext(`${id}.${key}`).toBeCloseTo(spec[key] as number, 2);
          };
          const literal = (key: string, name: string) => {
            if (!(key in spec)) return;
            const expected = spec[key] === null ? '' : normalized(name, spec[key] as string);
            expect(style(name)).withContext(`${id}.${key}`).toBe(expected);
          };
          const attribute = (key: string, name: string) => {
            if (key in spec) expect(el.getAttribute(name)).withContext(`${id}.${key}`).toBe(spec[key] as string | null);
          };

          pixels('width', 'width');
          pixels('height', 'height');
          pixels('padding', 'padding');
          pixels('borderRadius', 'border-radius');
          pixels('opacity', 'opacity');
          literal('background', 'background');
          literal('overflow', 'overflow');
          literal('clipPath', 'clip-path');
          literal('maskImage', 'mask-image');
          literal('touchAction', 'touch-action');
          attribute('ariaLabel', 'aria-label');
          attribute('ariaDescription', 'aria-description');
          attribute('ariaRole', 'role');
          attribute('ariaDisabled', 'aria-disabled');

          if ('borderWidth' in spec) {
            const overlay = el.querySelector(':scope > .widget-modifier-border') as HTMLElement;
            expect(overlay).withContext(`${id} border overlay`).not.toBeNull();
            expect(style('outline')).withContext(`${id} outline`).toBe('');
            expect(num(overlay.style.borderWidth)).withContext(`${id}.borderWidth`).toBeCloseTo(spec.borderWidth as number, 2);
            expect(overlay.style.borderStyle).withContext(`${id}.borderStyle`).toBe(spec.borderStyle as string);
            expect(sameColor(overlay.style.borderColor, spec.borderColor as string))
              .withContext(`${id}.borderColor`).toBeTrue();
          }

          if ('childBox' in spec) {
            const box = spec.childBox as { width: number; height: number | null };
            const child = Array.from(el.children).filter(item => item.hasAttribute('data-node-id'))[0] as HTMLElement;
            expect(num(child.style.width)).withContext(`${id} child width`).toBeCloseTo(box.width, 2);
            if (box.height === null) expect(child.style.height).withContext(`${id} child height`).toBe('');
            else if (child.style.height !== '') {
              expect(num(child.style.height)).withContext(`${id} child height`).toBeCloseTo(box.height, 2);
            }
          }

          if (spec.refusesEvents === true) {
            el.dispatchEvent(pointer('pointerdown'));
            el.dispatchEvent(pointer('pointerup'));
            expect(emitted).withContext(`${id} inside a disabled region`).toEqual([]);
          }
        });
      }
    });
  }
});

describe('component-profile conformance fixtures: video stream tree', () => {
  const tree = loadTree('conformance-video-stream-tree.json');
  const layout = loadJson<LayoutFixture>('conformance-video-stream-layout.json');

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const id of Object.keys(testCase.nodes)) {
        it(`resolves ${id}`, () => assertCommon(id, testCase.nodes[id]));
      }
    });
  }
});

describe('component-profile conformance fixtures: vertical segmented tree', () => {
  interface VerticalCase {
    basis: number;
    tile: { width: number; height: number };
    nodes: Record<string, {
      width: number;
      height: number;
      trackRadius: number;
      segmentFace: { left: number; top: number; width: number; height: number };
      faceRadius: number;
    }>;
  }

  const tree = loadTree('conformance-segmented-vertical-tree.json');
  const layout = loadJson<{ cases: VerticalCase[]; withoutSegmentedVersion2: { draws: string; notDrawn: string } }>(
    'conformance-segmented-vertical-layout.json');

  for (const testCase of layout.cases) {
    describe(`tile ${testCase.tile.width}x${testCase.tile.height}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const [id, spec] of Object.entries(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const el = byId(id);
          const track = el.querySelector('.widget-segmented-track') as HTMLElement;
          const face = el.querySelector('.widget-segmented-face') as HTMLElement;
          expect(num(el.style.width)).withContext(`${id}.width`).toBeCloseTo(spec.width, 2);
          expect(num(el.style.height)).withContext(`${id}.height`).toBeCloseTo(spec.height, 2);
          expect(num(track.style.borderRadius)).withContext(`${id}.trackRadius`).toBeCloseTo(spec.trackRadius, 2);
          expect(num(face.style.left)).withContext(`${id}.segmentFace.left`).toBeCloseTo(spec.segmentFace.left, 2);
          expect(num(face.style.top)).withContext(`${id}.segmentFace.top`).toBeCloseTo(spec.segmentFace.top, 2);
          expect(num(face.style.width)).withContext(`${id}.segmentFace.width`).toBeCloseTo(spec.segmentFace.width, 2);
          expect(num(face.style.height)).withContext(`${id}.segmentFace.height`)
            .toBeCloseTo(spec.segmentFace.height, 2);
          expect(num(face.style.borderRadius)).withContext(`${id}.faceRadius`).toBeCloseTo(spec.faceRadius, 2);
        });
      }
    });
  }

  it('draws the one-row fallback on a reader without segmented version 2', () => {
    const registry = createUiComponentRegistry(...UI_CORE_COMPONENTS.map(definition =>
      definition.type === 'ui.segmented' ? { ...definition, version: { minimum: 1, maximum: 1 } } : definition));
    renderUiNode(container, tree, { width: 240, height: 240 }, null, 240, testHost(), { registry });

    expect(has(layout.withoutSegmentedVersion2.notDrawn)).toBeFalse();
    expect(has(layout.withoutSegmentedVersion2.draws)).toBeTrue();
  });
});

describe('component-profile conformance fixtures: coverage', () => {
  const LAYOUT_FILES = [
    'conformance-layout.json',
    'conformance-clock-layout.json',
    'conformance-clock-formats-layout.json',
    'conformance-slider-layout.json',
    'conformance-action-button-layout.json',
    'conformance-music-player-layout.json',
    'conformance-history-graph-layout.json',
    'conformance-gauge-layout.json',
    'conformance-building-blocks-layout.json',
    'conformance-container-length-layout.json',
    'conformance-modifier-layout.json',
    'conformance-anchored-list-layout.json',
    'conformance-video-stream-layout.json',
    'conformance-segmented-vertical-layout.json',
  ];

  it('records every fixture key exactly once, as asserted or as a documented omission', () => {
    const seen = new Set<string>();
    for (const file of LAYOUT_FILES) {
      const layout = loadJson<LayoutFixture>(file);
      for (const testCase of layout.cases) {
        for (const spec of Object.values(testCase.nodes)) {
          for (const key of Object.keys(spec)) seen.add(key);
        }
      }
    }

    const unhandled = Array.from(seen).filter(key => !ASSERTED_KEYS.has(key) && !UNCHECKED_KEYS.has(key));
    expect(unhandled).withContext(
      'a fixture key appeared that is neither asserted in this file nor listed in UNCHECKED_KEYS - ' +
      'add it to one or the other rather than letting it go unchecked silently').toEqual([]);
  });

  it('lists every tree/layout pair this file exercises', () => {
    // conformance-picker-tree.json has no matching *-layout.json fixture, so it is out of this file's
    // scope - the wire form it pins is still checked by the C# suite.
    const exercised = [
      'conformance-tree.json', 'conformance-clock-tree.json',
      'conformance-clock-formats-tree.json', 'conformance-slider-tree.json',
      'conformance-action-button-tree.json', 'conformance-music-player-tree.json',
      'conformance-history-graph-tree.json', 'conformance-gauge-tree.json',
      'conformance-building-blocks-tree.json', 'conformance-container-length-tree.json',
      'conformance-modifier-tree.json', 'conformance-chat-tree.json', 'conformance-anchored-list-tree.json',
      'conformance-video-stream-tree.json', 'conformance-first-fit-tree.json',
      'conformance-segmented-vertical-tree.json',
    ];
    for (const name of exercised) expect(() => loadTree(name)).not.toThrow();
  });
});

describe('component-profile conformance fixtures: first-fit tree', () => {
  it('paints every layout in order and shows the last one while nothing can be measured', () => {
    const container = document.createElement('div');
    document.body.appendChild(container);
    renderUiNode(container, loadTree('conformance-first-fit-tree.json'), { width: 240, height: 240 }, null, 120, testHost());

    const group = container.querySelector('[data-node-id="conformance.group"]')!;
    const drawn = Array.from(group.children).map(child => child.getAttribute('data-node-id'));
    expect(drawn).toEqual(['conformance.group.inline', 'conformance.group.stacked']);
    container.remove();
  });
});

describe('component-profile conformance fixtures: responsive tree', () => {
  interface ResponsiveCase {
    name: string;
    tile: { width: number; height: number | null } | null;
    chosen: Record<string, string>;
    claimed: string | null;
  }

  const tree = loadTree('conformance-responsive-tree.json');
  const layout = loadJson<{ cases: ResponsiveCase[] }>('conformance-responsive-layout.json');

  for (const testCase of layout.cases) {
    describe(testCase.name, () => {
      let container: HTMLElement;

      beforeEach(() => {
        container = document.createElement('div');
        document.body.appendChild(container);
      });

      afterEach(() => container.remove());

      it('draws the layout the fixture names and no other', () => {
        const box = testCase.tile === null ? null : { width: testCase.tile.width, height: testCase.tile.height };
        renderUiNode(container, tree, box, null, 120, testHost());

        for (const responsiveId of Object.keys(testCase.chosen)) {
          const element = container.querySelector(`[data-node-id="${responsiveId}"]`)!;
          const drawn = Array.from(element.children)
            .map(child => child.getAttribute('data-node-id'))
            .filter(id => id !== null);
          expect(drawn).toEqual([testCase.chosen[responsiveId]]);
        }
      });

      it('claims a tile-level press for the node the fixture names', () => {
        const box = testCase.tile === null ? null : { width: testCase.tile.width, height: testCase.tile.height };
        const claim = activationClaim(tree, box);
        expect(claim === 'none' || claim === 'absorbed' ? null : claim.node.id).toBe(testCase.claimed);
        expect(findInteractiveNode(tree, box)?.id ?? null).toBe(testCase.claimed);
      });
    });
  }
});

describe('component-profile conformance fixtures: chat tree', () => {
  type Run = { text?: string; color?: string | null; weight?: number | null; image?: string; alt?: string | null };
  interface ChatCase {
    basis: number;
    tile: { width: number; height: number };
    nodes: Record<string, {
      width?: number; height?: number | null; padding?: number; gap?: number; clipsStart?: boolean;
      justifyContent?: string; fontSize?: number; lines?: number; runs?: Run[];
    }>;
  }

  const tree = loadTree('conformance-chat-tree.json');
  const layout = loadJson<{ cases: ChatCase[]; withoutStackVersion2: { draws: string; notDrawn: string } }>(
    'conformance-chat-layout.json');

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const [id, spec] of Object.entries(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const el = byId(id);
          if (spec.width !== undefined) expect(num(el.style.width)).withContext(`${id}.width`).toBeCloseTo(spec.width, 2);
          if (spec.height === null) expect(el.style.height).withContext(`${id}.height`).toBe('');
          else if (spec.height !== undefined) expect(num(el.style.height)).withContext(`${id}.height`).toBeCloseTo(spec.height, 2);
          if (spec.padding !== undefined) expect(num(el.style.padding)).withContext(`${id}.padding`).toBeCloseTo(spec.padding, 2);
          if (spec.gap !== undefined) expect(num(el.style.gap)).withContext(`${id}.gap`).toBeCloseTo(spec.gap, 2);
          if (spec.clipsStart !== undefined) {
            expect(el.classList.contains('widget-stack-clip-start')).withContext(`${id}.clipsStart`).toBe(spec.clipsStart);
          }
          if (spec.justifyContent !== undefined) {
            expect(el.style.justifyContent).withContext(`${id}.justifyContent`).toBe(spec.justifyContent);
          }
          if (spec.fontSize !== undefined) {
            expect(num(el.style.fontSize)).withContext(`${id}.fontSize`).toBeCloseTo(spec.fontSize, 2);
          }
          if (spec.lines !== undefined) expect(el.style.webkitLineClamp).withContext(`${id}.lines`).toBe(String(spec.lines));
          if (spec.runs !== undefined) {
            const drawn = Array.from(el.children) as HTMLElement[];
            expect(drawn.length).withContext(`${id} runs`).toBe(spec.runs.length);
            spec.runs.forEach((run, index) => {
              const element = drawn[index];
              if (run.image !== undefined) {
                expect(element.tagName).toBe('IMG');
                expect(element.getAttribute('src')).toBe(`/api/ui/resources/${run.image}`);
                expect(element.getAttribute('alt')).toBe(run.alt ?? '');
                return;
              }
              expect(element.tagName).toBe('SPAN');
              expect(element.textContent).toBe(run.text!);
              if (run.color === null) expect(element.style.color).withContext(`${id} run ${index} color`).toBe('');
              else expect(sameColor(element.style.color, run.color!)).withContext(`${id} run ${index} color`).toBeTrue();
              expect(element.style.fontWeight).withContext(`${id} run ${index} weight`)
                .toBe(run.weight === null || run.weight === undefined ? '' : String(run.weight));
            });
          }
        });
      }
    });
  }

  it('draws the fallback in place of the clipping stack on a reader without stack version 2', () => {
    const registry = createUiComponentRegistry(...UI_CORE_COMPONENTS.map(definition =>
      definition.type === 'ui.stack' ? { ...definition, version: { minimum: 1, maximum: 1 } } : definition));
    renderUiNode(container, tree, { width: 240, height: 240 }, null, 240, testHost(), { registry });

    expect(has(layout.withoutStackVersion2.notDrawn)).toBeFalse();
    expect(has(layout.withoutStackVersion2.draws)).toBeTrue();
  });
});

describe('component-profile conformance fixtures: anchored list tree', () => {
  interface AnchoredCase {
    basis: number;
    tile: { width: number; height: number };
    nodes: Record<string, { width?: number; height?: number; padding?: number; gap?: number; followsEnd?: boolean }>;
  }

  const tree = loadTree('conformance-anchored-list-tree.json');
  const layout = loadJson<{ cases: AnchoredCase[]; withoutListVersion3: { draws: string; notDrawn: string } }>(
    'conformance-anchored-list-layout.json');

  for (const testCase of layout.cases) {
    describe(`basis ${testCase.basis}`, () => {
      beforeEach(() => mount(tree, testCase.tile, testCase.basis));

      for (const [id, spec] of Object.entries(testCase.nodes)) {
        it(`resolves ${id}`, () => {
          const el = byId(id);
          if (spec.width !== undefined) expect(num(el.style.width)).withContext(`${id}.width`).toBeCloseTo(spec.width, 2);
          if (spec.height !== undefined) expect(num(el.style.height)).withContext(`${id}.height`).toBeCloseTo(spec.height, 2);
          if (spec.padding !== undefined) expect(num(el.style.padding)).withContext(`${id}.padding`).toBeCloseTo(spec.padding, 2);
          if (spec.gap !== undefined) expect(num(el.style.gap)).withContext(`${id}.gap`).toBeCloseTo(spec.gap, 2);
          if (spec.followsEnd !== undefined) {
            expect(el.classList.contains('widget-list-anchor-end')).withContext(`${id}.followsEnd`).toBe(spec.followsEnd);
          }
        });
      }
    });
  }

  it('draws the fallback in place of the anchored list on a reader without list version 3', () => {
    const registry = createUiComponentRegistry(...UI_CORE_COMPONENTS.map(definition =>
      definition.type === 'ui.list' ? { ...definition, version: { minimum: 1, maximum: 2 } } : definition));
    renderUiNode(container, tree, { width: 240, height: 240 }, null, 240, testHost(), { registry });

    expect(has(layout.withoutListVersion3.notDrawn)).toBeFalse();
    expect(has(layout.withoutListVersion3.draws)).toBeTrue();
  });
});
