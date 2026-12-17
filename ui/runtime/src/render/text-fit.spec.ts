import { createTextFitScope, naturalTextWidth, textFit } from './text-fit';

describe('textFit', () => {
  let original: typeof Element.prototype.getBoundingClientRect;
  let label: HTMLElement | undefined;

  beforeEach(() => {
    original = Element.prototype.getBoundingClientRect;
    // Whole-pixel advances: a width that is not proportional to the size, as a hinted face's is.
    Element.prototype.getBoundingClientRect = function (this: Element): DOMRect {
      const isMeasurer = this.getAttribute('aria-hidden') === 'true' && this.parentElement === document.body;
      const width = isMeasurer ? 10 * Math.ceil(parseFloat((this as HTMLElement).style.fontSize) * 0.9) : 0;
      return { width, height: 0, top: 0, left: 0, right: width, bottom: 0, x: 0, y: 0, toJSON: () => ({}) };
    };
  });

  afterEach(() => {
    Element.prototype.getBoundingClientRect = original;
    label?.remove();
  });

  it('leaves a shrinkable text no wider than its room even when widths are not proportional to size', () => {
    label = document.createElement('div');
    label.textContent = 'Mouse';
    document.body.appendChild(label);

    for (const available of [97, 103.5, 118, 131.2]) {
      const size = textFit(label!, 20, 4).apply(available)!;
      label!.style.fontSize = `${size}px`;
      expect(naturalTextWidth(label!)!).toBeLessThanOrEqual(available, `room ${available}`);
    }
  });

  it('fits with the same styled-copy measurement that first-fit uses', () => {
    label = document.createElement('div');
    label.textContent = 'Mouse';
    document.body.appendChild(label);
    const view = document.defaultView!;
    const realStyle = view.getComputedStyle.bind(view);
    spyOn(view, 'getComputedStyle').and.callFake((element: Element) => {
      const style = realStyle(element);
      if ((element as HTMLElement).style.width !== 'max-content') return style;
      // The element's own styles give it wider advances than the isolated span above.
      const width = 12 * Math.ceil(parseFloat((element as HTMLElement).style.fontSize));
      return new Proxy(style, {
        get(target, key) {
          if (key === 'width') return `${width}px`;
          if (key === 'minWidth' && (element as HTMLElement).dataset['minWidth']) {
            return (element as HTMLElement).dataset['minWidth'];
          }
          return Reflect.get(target, key);
        },
      });
    });

    const size = textFit(label, 20, 4).apply(100)!;

    expect(size).toBeLessThan(10);
    expect(naturalTextWidth(label)!).toBeLessThanOrEqual(100);
  });
});

describe('text fit floors', () => {
  let row: HTMLElement;

  beforeEach(() => {
    row = document.createElement('div');
    row.className = 'widget-stack';
    row.style.display = 'flex';
    row.style.flexDirection = 'row';
    document.body.appendChild(row);
    const view = document.defaultView!;
    const realStyle = view.getComputedStyle.bind(view);
    spyOn(view, 'getComputedStyle').and.callFake((element: Element) => {
      const style = realStyle(element);
      const own = (element as HTMLElement).style;
      const width = element === row ? 200 : own.width === 'max-content' ? 10 * parseFloat(own.fontSize) : 50;
      return new Proxy(style, {
        get(target, key) {
          if (key === 'width') return `${width}px`;
          if (key === 'minWidth' && (element as HTMLElement).dataset['minWidth']) {
            return (element as HTMLElement).dataset['minWidth'];
          }
          return Reflect.get(target, key);
        },
      });
    });
  });

  afterEach(() => row.remove());

  function text(): HTMLElement {
    const element = document.createElement('div');
    element.textContent = 'x';
    row.appendChild(element);
    return element;
  }

  it('holds a protectable text in a row at its width at the minimum size, and no other text', () => {
    const scope = createTextFitScope();
    const value = text();
    const label = text();
    scope.keep(null, value, textFit(value, 20, 8, true), 'value');
    scope.keep(null, label, textFit(label, 20, 8, false), 'label');
    scope.settle();

    expect(value.style.minWidth).toBe('80px');
    expect(label.style.minWidth).toBe('');
  });

  it('gives no text a floor the row cannot hold', () => {
    const scope = createTextFitScope();
    const wide = text();
    scope.keep(null, wide, textFit(wide, 40, 30, true), 'wide');
    scope.settle();

    expect(wide.style.minWidth).toBe('');
  });

  it('leaves a sibling its reserved minimum width', () => {
    const scope = createTextFitScope();
    const label = text();
    const reading = text();
    reading.dataset['minWidth'] = '150px';
    scope.keep(null, label, textFit(label, 20, 10, true), 'label');
    scope.settle();

    expect(label.style.minWidth).toBe('');
  });

  it('keeps a reservation the text gains after it held a floor, and lets go of the floor when dropped', () => {
    const scope = createTextFitScope();
    const value = text();
    const entry = scope.keep(null, value, textFit(value, 20, 8, true), 'value');
    scope.settle();
    value.style.minWidth = '3ch';
    scope.keep(entry, value, textFit(value, 20, 8, false), 'value digits');
    scope.settle();

    expect(value.style.minWidth).toBe('3ch');

    const other = text();
    const held = scope.keep(null, other, textFit(other, 20, 8, true), 'other');
    scope.settle();
    expect(other.style.minWidth).toBe('80px');
    scope.drop(held);
    expect(other.style.minWidth).toBe('');
  });
});
