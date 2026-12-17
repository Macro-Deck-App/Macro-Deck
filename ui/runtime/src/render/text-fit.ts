let measuringElement: HTMLElement | null = null;

// A second pass is what a row nested in another row needs: the outer row's shrinking moves the inner one.
const TEXT_FIT_PASSES = 2;

const TEXT_FIT_EPSILON_PX = 0.05;

// More than one because a face's advance widths are not exactly proportional to its size - rounded
// glyph advances make the first estimate a little generous, and a label a per cent too wide gets
// an ellipsis. Each step only measures the copy, so none of them disturbs the layout being fitted.
const TEXT_FIT_STEPS = 3;

// A text still wider than its room after those steps is nudged down a little past the estimate, so a
// shrunk text is never left a hair too wide, which the browser would cut off with an ellipsis.
const TEXT_FIT_NUDGE_STEPS = 4;
const TEXT_FIT_NUDGE_FACTOR = 0.995;

export interface TextFit {
  declare(): void;

  measure(): number;

  apply(available: number): number | undefined;

  settled?(): void;

  floor?(): number | null;
}

export interface MountedFit {
  element: Element;
  fit: TextFit;
  signature: string;
  lastSize: number | undefined;
  lastWidth: number;
  moved: boolean;
  floor?: number;
  floorStyle?: string;
}

export interface TextFitScope {
  keep(prior: MountedFit | null, element: Element, fit: TextFit, signature: string): MountedFit;

  drop(entry: MountedFit): void;

  markDirty(): void;

  enter(): boolean;

  leave(): void;

  settle(): void;

  onSettled(listener: () => void): () => void;
}

function elementWidth(element: Element): number {
  return (element as HTMLElement).clientWidth;
}

// The computed layout width, never a painted rect or a client width: it stays fractional, and no ancestor
// transform (a tile's scale, a rotated or zoomed ui.transform) changes the room the text actually has.
function availableTextWidth(element: HTMLElement): number {
  const view = element.ownerDocument.defaultView;
  const width = view === null ? Number.NaN : parseFloat(view.getComputedStyle(element).width);
  return Number.isFinite(width) ? width : 0;
}

// Deliberately not scrollWidth: an element that clips and ellipsizes reports a scroll width equal to
// its client width, so it always answers "no overflow" and the fit leaves the declared size in place
// while the browser cuts the text off. Only an unconstrained copy can disagree with the element.
export function naturalTextWidth(element: HTMLElement): number | null {
  const view = element.ownerDocument.defaultView;
  const own = view === null ? null : ownNaturalWidth(element, view);
  if (own !== null) return own;

  const measure = textMeasurer(element);
  if (view === null || measure === null) return null;
  const size = parseFloat(view.getComputedStyle(element).fontSize);
  return Number.isFinite(size) ? measure(size) : null;
}

// A copy of the element itself, so the width follows every style the browser paints with. The copy
// goes in the same parent and is read by its computed width, which no ancestor transform changes.
function ownNaturalWidth(element: HTMLElement, view: Window, fontSizePx?: number): number | null {
  const parent = element.parentElement;
  if (parent === null) return null;

  const copy = element.cloneNode(true) as HTMLElement;
  copy.removeAttribute('id');
  copy.removeAttribute('data-node-id');
  copy.setAttribute('aria-hidden', 'true');
  copy.style.cssText += ';position:absolute;visibility:hidden;pointer-events:none;flex:none;'
    + 'width:max-content;min-width:0;max-width:none;overflow:visible;text-overflow:clip';
  if (fontSizePx !== undefined) copy.style.fontSize = `${fontSizePx}px`;
  parent.appendChild(copy);
  const width = parseFloat(view.getComputedStyle(copy).width);
  parent.removeChild(copy);
  return Number.isFinite(width) ? width : null;
}

function textMeasurer(element: HTMLElement): ((fontSizePx: number) => number) | null {
  const owner = element.ownerDocument;
  const view = owner.defaultView;
  if (view === null) return null;

  if (measuringElement === null || measuringElement.ownerDocument !== owner) {
    measuringElement = owner.createElement('span');
    measuringElement.setAttribute('aria-hidden', 'true');
    measuringElement.style.position = 'fixed';
    measuringElement.style.top = '-9999px';
    measuringElement.style.left = '-9999px';
    measuringElement.style.visibility = 'hidden';
    measuringElement.style.whiteSpace = 'pre';
    owner.body.appendChild(measuringElement);
  }

  const measurer = measuringElement;
  const style = view.getComputedStyle(element);
  measurer.style.fontFamily = style.fontFamily;
  measurer.style.fontWeight = style.fontWeight;
  measurer.style.fontStyle = style.fontStyle;
  measurer.style.fontStretch = style.fontStretch;
  measurer.style.letterSpacing = style.letterSpacing;
  measurer.style.fontVariantNumeric = style.fontVariantNumeric;
  measurer.textContent = element.textContent;

  return (fontSizePx: number): number => {
    // Fit and first-fit must measure the same styled copy. An isolated span can have different
    // glyph advances (e.g. inherited text-rendering or font features), leaving the fitted text clipped.
    const own = ownNaturalWidth(element, view, fontSizePx);
    if (own !== null) return own;
    measurer.style.fontSize = `${fontSizePx}px`;
    return measurer.getBoundingClientRect().width;
  };
}

function px(value: number | null | undefined): string {
  return value === null || value === undefined ? '' : `${value}px`;
}

// Deliberately not dom-writes' setStyle, twice over: a settle writing its own result through the
// scoped helper would mark the scope dirty again from inside itself, and the bypass leaves
// setStyle's cache blind to font-size - so font-size on a fitted element is written here and
// nowhere else.
function setFontSize(element: HTMLElement, value: string | null): void {
  (element as HTMLElement).style.setProperty('font-size', value === null ? '' : value);
}

export function textFit(
  element: HTMLElement,
  declared: number | undefined,
  minimum: number | undefined,
  protectable = false,
): TextFit {
  return {
    floor: protectable && declared !== undefined && minimum !== undefined
      ? () => {
        const measure = textMeasurer(element);
        return measure === null ? null : measure(minimum);
      }
      : undefined,

    declare(): void {
      setFontSize(element, px(declared));
    },

    measure(): number {
      return availableTextWidth(element);
    },

    apply(available: number): number | undefined {
      let size = declared;
      const measure = declared === undefined || minimum === undefined || available <= 0
        ? null
        : textMeasurer(element);

      if (measure !== null) {
        for (let step = 0; step < TEXT_FIT_STEPS; step++) {
          const natural = measure(size!);
          if (natural <= available) break;

          const next = Math.max(minimum!, size! * available / natural);
          if (next >= size!) break;
          size = next;
        }

        for (let step = 0; step < TEXT_FIT_NUDGE_STEPS; step++) {
          const natural = measure(size!);
          if (natural <= available) break;

          const next = Math.max(minimum!, size! * available / natural * TEXT_FIT_NUDGE_FACTOR);
          if (next >= size!) break;
          size = next;
        }
      }

      setFontSize(element, px(size));
      return size;
    },
  };
}

function writeFloor(entry: MountedFit, floor: number): void {
  const style = `${floor}px`;
  (entry.element as HTMLElement).style.setProperty('min-width', style);
  entry.floor = floor;
  entry.floorStyle = style;
}

// Only the value the settle wrote is removed, so a digits reservation painted since stays.
function clearFloor(entry: MountedFit): void {
  if (entry.floorStyle === undefined) return;
  const style = (entry.element as HTMLElement).style;
  if (style.getPropertyValue('min-width') === entry.floorStyle) style.removeProperty('min-width');
  entry.floor = undefined;
  entry.floorStyle = undefined;
}

export function floorRow(element: Element): HTMLElement | null {
  const row = element.parentElement;
  if (row === null || !row.classList.contains('widget-stack') || row.classList.contains('widget-stack-clip-start')) {
    return null;
  }
  const view = row.ownerDocument.defaultView;
  return view !== null && view.getComputedStyle(row).flexDirection === 'row' ? row : null;
}

function floorRoom(row: HTMLElement, view: Window, candidates: ReadonlySet<Element>): number {
  const style = view.getComputedStyle(row);
  const items = Array.from(row.children).filter(child => {
    const childStyle = view.getComputedStyle(child);
    return childStyle.display !== 'none' && childStyle.position !== 'absolute' && childStyle.position !== 'fixed';
  });
  const gap = parseFloat(style.columnGap);
  const edges = ['paddingLeft', 'paddingRight', 'borderLeftWidth', 'borderRightWidth'] as const;
  let room = parseFloat(style.width) - (Number.isFinite(gap) ? gap : 0) * Math.max(0, items.length - 1);
  for (const edge of edges) room -= parseFloat(style[edge]) || 0;
  for (const item of items) room -= itemMinimum(view.getComputedStyle(item), candidates.has(item));
  return room;
}

function itemMinimum(style: CSSStyleDeclaration, candidate: boolean): number {
  const margin = (parseFloat(style.marginLeft) || 0) + (parseFloat(style.marginRight) || 0);
  if (candidate) return margin;
  const width = parseFloat(style.width);
  if (parseFloat(style.flexShrink) === 0 && Number.isFinite(width)) return width + margin;
  const edges = (parseFloat(style.paddingLeft) || 0) + (parseFloat(style.paddingRight) || 0)
    + (parseFloat(style.borderLeftWidth) || 0) + (parseFloat(style.borderRightWidth) || 0);
  const minWidth = /px$/.test(style.minWidth ?? '') ? parseFloat(style.minWidth) || 0 : 0;
  return (style.boxSizing === 'border-box' ? Math.max(minWidth, edges) : minWidth + edges) + margin;
}

function protectFloors(fits: MountedFit[], mayAdd: boolean): void {
  const rows = new Map<HTMLElement, Array<{ entry: MountedFit; floor: number }>>();
  for (const entry of fits) {
    const floor = entry.fit.floor?.();
    if (floor === null || floor === undefined || !(floor > 0)) {
      clearFloor(entry);
      continue;
    }
    const row = floorRow(entry.element);
    if (row === null) {
      clearFloor(entry);
      continue;
    }
    const candidates = rows.get(row) ?? [];
    candidates.push({ entry, floor });
    rows.set(row, candidates);
  }

  const decisions: Array<{ entry: MountedFit; floor: number | null }> = [];
  for (const [row, candidates] of rows) {
    const view = row.ownerDocument.defaultView;
    if (view === null) continue;
    let room = floorRoom(row, view, new Set(candidates.map(candidate => candidate.entry.element)));
    const held = candidates.filter(candidate => candidate.entry.floor !== undefined);
    const fresh = candidates.filter(candidate => candidate.entry.floor === undefined);
    for (const group of [held, mayAdd ? fresh : []]) {
      group.sort((a, b) => a.floor - b.floor);
      for (const candidate of group) {
        const whole = candidate.floor <= room;
        if (whole) room -= candidate.floor;
        decisions.push({ entry: candidate.entry, floor: whole ? candidate.floor : null });
      }
    }
  }

  for (const decision of decisions) {
    if (decision.floor === null) clearFloor(decision.entry);
    else writeFloor(decision.entry, decision.floor);
  }
}

// Reads the whole scope before writing any of it. Measuring only after every node is back at its
// declared size makes the result a function of the tree and its box alone, so room that comes back
// is read as room rather than as the shrunk state an earlier fit produced. Writing before every fit
// has been read would measure some nodes against a box a sibling has already started shrinking away.
function runSettle(fits: MountedFit[]): void {
  if (fits.length === 0) return;

  let previous: Array<number | undefined> = [];
  for (let index = 0; index < fits.length; index++) previous.push(fits[index].lastSize);
  let previousFloors = fits.map(entry => entry.floor);
  for (const entry of fits) clearFloor(entry);

  for (let pass = 0; pass < TEXT_FIT_PASSES; pass++) {
    for (let index = 0; index < fits.length; index++) fits[index].fit.declare();

    // The last pass only drops floors: a floor added there would squeeze a row nothing re-reads.
    protectFloors(fits, pass < TEXT_FIT_PASSES - 1);
    const floors = fits.map(entry => entry.floor);
    const floorsMoved = floors.some((floor, index) => floor !== previousFloors[index]);
    previousFloors = floors;

    const widths: number[] = [];
    for (let index = 0; index < fits.length; index++) widths.push(fits[index].fit.measure());

    const sizes: Array<number | undefined> = [];
    for (let index = 0; index < fits.length; index++) sizes.push(fits[index].fit.apply(widths[index]));

    let moved = false;
    for (let index = 0; index < fits.length; index++) {
      const before = previous[index];
      const size = sizes[index];
      if (size === undefined || before === undefined
        ? size !== before
        : Math.abs(size - before) > TEXT_FIT_EPSILON_PX) {
        moved = true;
      }
    }
    for (let index = 0; index < fits.length; index++) fits[index].lastSize = sizes[index];
    if (!moved && !floorsMoved) return;
    previous = sizes;
  }
}

export function createTextFitScope(): TextFitScope {
  const fits: MountedFit[] = [];
  const rows = new Map<Element, number>();
  let depth = 0;
  let dirty = false;
  let observer: ResizeObserver | null = null;
  const listeners: Array<() => void> = [];

  function settleIfDirty(): void {
    if (!dirty) return;
    dirty = false;
    const sizesBefore = fits.map(entry => entry.lastSize);
    runSettle(fits);
    watchRows();
    // Only a fit whose own text, width or size moved needs settled: a ticking sibling must not redo it.
    const moved = fits.filter((entry, index) => entry.moved || entry.lastSize !== sizesBefore[index]);
    for (const entry of fits) entry.moved = false;
    for (const entry of moved) entry.fit.settled?.();
    for (const listener of [...listeners]) listener();
  }

  // A row whose texts all sit at their floors narrows without moving any of them, so the row is watched too.
  function watchRows(): void {
    if (observer === null) return;
    const current = new Set<Element>();
    for (const entry of fits) {
      const row = entry.floor === undefined ? null : floorRow(entry.element);
      if (row !== null) current.add(row);
    }
    for (const row of [...rows.keys()]) {
      if (current.has(row)) continue;
      rows.delete(row);
      observer.unobserve(row);
    }
    for (const row of current) {
      if (rows.has(row)) continue;
      rows.set(row, elementWidth(row));
      observer.observe(row);
    }
  }

  function checkWidths(): void {
    let moved = false;
    for (const [row, width] of rows) {
      const now = elementWidth(row);
      if (Math.abs(width - now) < 1) continue;
      rows.set(row, now);
      moved = true;
    }
    for (let index = 0; index < fits.length; index++) {
      const entry = fits[index];
      const width = elementWidth(entry.element);
      if (Math.abs(entry.lastWidth - width) < 1) continue;
      entry.lastWidth = width;
      entry.moved = true;
      moved = true;
    }
    if (moved) {
      dirty = true;
      settleIfDirty();
    }
  }

  function dropEntry(entry: MountedFit): void {
    const at = fits.indexOf(entry);
    if (at >= 0) fits.splice(at, 1);
    clearFloor(entry);
    if (observer === null) return;
    observer.unobserve(entry.element);
    // Nothing else ever calls disconnect, so the last fit leaving is what has to.
    if (fits.length === 0) {
      observer.disconnect();
      observer = null;
      rows.clear();
    } else {
      watchRows();
    }
  }

  return {
    keep(prior: MountedFit | null, element: Element, fit: TextFit, signature: string): MountedFit {
      if (prior !== null && prior.element === element) {
        if (prior.signature !== signature) {
          dirty = true;
          prior.moved = true;
        }
        prior.fit = fit;
        prior.signature = signature;
        return prior;
      }
      // A node rebuilt onto a fresh element re-enters as new, so the observer follows the element.
      if (prior !== null) dropEntry(prior);

      const entry: MountedFit = {
        element, fit, signature, lastSize: undefined, lastWidth: elementWidth(element), moved: true,
      };
      fits.push(entry);
      dirty = true;

      // One observer for the whole scope, not one per fit: a browser delivers an initial callback for
      // every newly observed element, so an observer per text node schedules that many whole-tree
      // settles right after every mount. It watches every fit element rather than only the tree's
      // root, because a sibling shrinking, an image finishing its decode or a face landing late all
      // move a text node's own width without moving the root's.
      if (typeof ResizeObserver !== 'undefined') {
        if (observer === null) observer = new ResizeObserver(() => checkWidths());
        observer.observe(element);
      }
      return entry;
    },

    drop: dropEntry,

    markDirty(): void {
      dirty = true;
    },

    enter(): boolean {
      const outermost = depth === 0;
      depth++;
      return outermost;
    },

    leave(): void {
      depth--;
    },

    settle: settleIfDirty,

    onSettled(listener: () => void): () => void {
      listeners.push(listener);
      return () => {
        const at = listeners.indexOf(listener);
        if (at >= 0) listeners.splice(at, 1);
      };
    },
  };
}
