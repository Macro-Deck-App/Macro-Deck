import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import { WidgetIconDisplay } from '@macro-deck/runtime';
import { ApiService } from '@shared';
import { WidgetIconDisplayControlComponent } from './widget-icon-display-control.component';

interface Handle {
  fixture: ComponentFixture<WidgetIconDisplayControlComponent>;
  changes: WidgetIconDisplay[];
  resets: number;
}

function createFixture(inputs: Partial<{
  display: WidgetIconDisplay;
  actionMode: boolean;
  aspectRatio: number;
  iconUrl: string | null;
  resetActive: boolean;
  previewTint: string;
}> = {}): Handle {
  const apiSpy = jasmine.createSpyObj<ApiService>('ApiService', ['onNotification']);
  apiSpy.onNotification.and.callFake(() => new Subject());
  Object.defineProperty(apiSpy, 'connectionStateSignal', { value: signal('disconnected') });

  TestBed.configureTestingModule({
    providers: [provideZonelessChangeDetection(), { provide: ApiService, useValue: apiSpy }],
  });

  const fixture = TestBed.createComponent(WidgetIconDisplayControlComponent);
  fixture.componentRef.setInput('iconUrl', inputs.iconUrl === undefined ? 'https://host.invalid/icon' : inputs.iconUrl);
  if (inputs.display !== undefined) fixture.componentRef.setInput('display', inputs.display);
  if (inputs.actionMode !== undefined) fixture.componentRef.setInput('actionMode', inputs.actionMode);
  if (inputs.aspectRatio !== undefined) fixture.componentRef.setInput('aspectRatio', inputs.aspectRatio);
  if (inputs.resetActive !== undefined) fixture.componentRef.setInput('resetActive', inputs.resetActive);
  if (inputs.previewTint !== undefined) fixture.componentRef.setInput('previewTint', inputs.previewTint);

  const changes: WidgetIconDisplay[] = [];
  let resets = 0;
  fixture.componentInstance.displayChange.subscribe(change => changes.push(change));
  fixture.componentInstance.resetRequested.subscribe(() => resets++);
  fixture.detectChanges();
  return { fixture, changes, get resets() { return resets; } };
}

function frame(fixture: ComponentFixture<WidgetIconDisplayControlComponent>): HTMLElement {
  return fixture.nativeElement.querySelector('.idc-frame') as HTMLElement;
}

function drag(fixture: ComponentFixture<WidgetIconDisplayControlComponent>, dx: number, dy: number): void {
  const element = frame(fixture);
  spyOn(element, 'getBoundingClientRect').and.returnValue({ width: 200, height: 100 } as DOMRect);
  element.dispatchEvent(new PointerEvent('pointerdown', { button: 0, pointerId: 1, clientX: 0, clientY: 0, bubbles: true }));
  element.dispatchEvent(new PointerEvent('pointermove', { pointerId: 1, clientX: dx, clientY: dy, bubbles: true }));
  element.dispatchEvent(new PointerEvent('pointerup', { pointerId: 1, bubbles: true }));
}

function numberBox(fixture: ComponentFixture<WidgetIconDisplayControlComponent>, label: string): HTMLInputElement {
  return fixture.nativeElement.querySelector(`input[aria-label="${label}"]`) as HTMLInputElement;
}

async function settle(fixture: ComponentFixture<WidgetIconDisplayControlComponent>): Promise<void> {
  fixture.detectChanges();
  await fixture.whenStable();
  fixture.detectChanges();
  await fixture.whenStable();
}

async function typeKeys(
  fixture: ComponentFixture<WidgetIconDisplayControlComponent>,
  box: HTMLInputElement,
  keys: string,
): Promise<string[]> {
  await settle(fixture);
  box.focus();
  const shown: string[] = [];
  for (const [index, key] of [...keys].entries()) {
    box.value = index === 0 ? key : box.value + key;
    box.dispatchEvent(new Event('input'));
    await settle(fixture);
    shown.push(box.value);
  }
  return shown;
}

async function enter(
  fixture: ComponentFixture<WidgetIconDisplayControlComponent>,
  box: HTMLInputElement,
  value: string,
): Promise<void> {
  await settle(fixture);
  box.focus();
  box.value = value;
  box.dispatchEvent(new Event('input'));
  await settle(fixture);
}

async function leave(fixture: ComponentFixture<WidgetIconDisplayControlComponent>, box: HTMLInputElement): Promise<void> {
  box.dispatchEvent(new Event('blur'));
  await settle(fixture);
}

describe('WidgetIconDisplayControlComponent editor mode', () => {
  it('previews the icon in the icon colour on the image itself, with the same framing', () => {
    const { fixture } = createFixture({ previewTint: '#ef4444', display: { opacity: 50, fit: 'cover' } });
    const image = fixture.nativeElement.querySelector('img.idc-image') as HTMLImageElement;

    expect(fixture.nativeElement.querySelector('.idc-tint')).toBeNull();
    expect(image.style.filter.replace(/"/g, '')).toBe('url(#macro-deck-tint-ef4444)');
    expect(document.querySelector('#macro-deck-tint-ef4444 feFlood')!.getAttribute('flood-color')).toBe('rgb(239, 68, 68)');
    expect(image.style.opacity).toBe('0.5');
    expect(image.style.objectFit).toBe('cover');

    fixture.destroy();
    expect(document.getElementById('macro-deck-tint-ef4444')).toBeNull();
  });

  it('keeps the same image when the icon colour comes and goes', () => {
    const { fixture } = createFixture();
    const image = fixture.nativeElement.querySelector('img.idc-image') as HTMLImageElement;

    for (const tint of ['#ef4444', '#22c55e', undefined, '#22c55e']) {
      fixture.componentRef.setInput('previewTint', tint);
      fixture.detectChanges();
      expect(fixture.nativeElement.querySelector('img.idc-image')).toBe(image);
    }
    expect(document.getElementById('macro-deck-tint-ef4444')).toBeNull();

    fixture.destroy();
    expect(document.getElementById('macro-deck-tint-22c55e')).toBeNull();
  });

  it('shows the icon in its own colours without an icon colour', () => {
    const { fixture } = createFixture();

    expect(fixture.nativeElement.querySelector('.idc-tint')).toBeNull();
    expect(fixture.nativeElement.querySelector('img.idc-image')).not.toBeNull();
  });

  it('shows the defaults for a button with no stored framing', () => {
    const { fixture } = createFixture();
    const image = fixture.nativeElement.querySelector('.idc-image') as HTMLImageElement;

    expect(image.style.objectFit).toBe('contain');
    expect(image.style.opacity).toBe('1');
  });

  it('offers only the two real fit modes', () => {
    const { fixture } = createFixture();
    const labels = Array.from(fixture.nativeElement.querySelectorAll('.seg-option') as NodeListOf<HTMLElement>)
      .map(option => option.textContent?.trim());

    expect(labels).toEqual(['Contain', 'Cover']);
  });

  it('emits the picked fit mode alongside the framing it did not touch', () => {
    const { fixture, changes } = createFixture({ display: { zoom: 150 } });
    (fixture.nativeElement.querySelectorAll('.seg-option')[1] as HTMLElement).click();

    expect(changes).toEqual([{ zoom: 150, fit: 'cover' }]);
  });

  it('clamps a number typed beyond the allowed range', () => {
    const { fixture, changes } = createFixture();
    fixture.componentInstance['onNumberChange']('zoom', 9000);
    fixture.componentInstance['onNumberChange']('opacity', -30);

    expect(changes).toEqual([{ zoom: 400 }, { zoom: 400, opacity: 0 }]);
  });

  it('falls back to the default when a number field is cleared', () => {
    const { fixture, changes } = createFixture({ display: { opacity: 20 } });
    fixture.componentInstance['onNumberChange']('opacity', '');

    expect(changes).toEqual([{ opacity: 100 }]);
  });

  it('keeps a zoom typed digit by digit even while it is still below the minimum', async () => {
    const { fixture, changes } = createFixture({ display: { zoom: 100 } });
    const box = numberBox(fixture, 'Zoom (%)');

    const shown = await typeKeys(fixture, box, '150');
    await leave(fixture, box);

    expect(shown).toEqual(['1', '15', '150']);
    expect(box.value).toBe('150');
    expect(changes[changes.length - 1]).toEqual({ zoom: 150 });
  });

  it('limits a typed number to the allowed range once the box is left', async () => {
    const { fixture, changes } = createFixture({ display: { zoom: 100 } });
    const box = numberBox(fixture, 'Zoom (%)');

    await typeKeys(fixture, box, '1050');
    expect(box.value).toBe('1050');
    await leave(fixture, box);

    expect(box.value).toBe('400');
    expect(changes[changes.length - 1]).toEqual({ zoom: 400 });
  });

  it('raises a zoom left below the minimum to the minimum', async () => {
    const { fixture, changes } = createFixture({ display: { zoom: 100 } });
    const box = numberBox(fixture, 'Zoom (%)');

    await typeKeys(fixture, box, '5');
    await leave(fixture, box);

    expect(box.value).toBe('10');
    expect(changes).toEqual([{ zoom: 10 }]);
  });

  it('keeps a wheel zoom made after typing an out-of-range number', async () => {
    const { fixture, changes } = createFixture({ display: { zoom: 100 } });
    const box = numberBox(fixture, 'Zoom (%)');

    await typeKeys(fixture, box, '1050');
    frame(fixture).dispatchEvent(new WheelEvent('wheel', { deltaY: -1, bubbles: true, cancelable: true }));
    await leave(fixture, box);

    expect(box.value).toBe('115');
    expect(changes[changes.length - 1]).toEqual({ zoom: 115 });
  });

  it('keeps a position and zoom typed with one decimal', async () => {
    const { fixture, changes } = createFixture({ display: { zoom: 100, offsetX: 0 } });

    await enter(fixture, numberBox(fixture, 'Position X (%)'), '12.5');
    await enter(fixture, numberBox(fixture, 'Position Y (%)'), '-7.3');
    await enter(fixture, numberBox(fixture, 'Zoom (%)'), '150.5');

    expect(changes[changes.length - 1]).toEqual({ zoom: 150.5, offsetX: 12.5, offsetY: -7.3 });
  });

  it('steps position and zoom by a tenth', () => {
    const { fixture } = createFixture();

    for (const label of ['Zoom (%)', 'Position X (%)', 'Position Y (%)']) {
      expect(numberBox(fixture, label).step).withContext(label).toBe('0.1');
    }
  });

  it('rounds a finer position to one decimal, the same way in both directions', async () => {
    const { fixture, changes } = createFixture({ display: { offsetX: 0, offsetY: 0 } });
    const right = numberBox(fixture, 'Position X (%)');
    const up = numberBox(fixture, 'Position Y (%)');

    await enter(fixture, right, '12.55');
    await leave(fixture, right);
    await enter(fixture, up, '-12.55');
    await leave(fixture, up);

    expect(changes[changes.length - 1]).toEqual({ offsetX: 12.6, offsetY: -12.6 });
  });

  it('keeps opacity in whole percent', () => {
    const { fixture, changes } = createFixture();
    fixture.componentInstance['onNumberChange']('opacity', 40.5);

    expect(changes).toEqual([{ opacity: 41 }]);
  });

  it('drags to a tenth of a percent', () => {
    const { fixture, changes } = createFixture({ display: { offsetX: 0, offsetY: 0 } });
    drag(fixture, 67, 1);

    expect(changes).toEqual([{ offsetX: 33.5, offsetY: 1 }]);
  });

  it('translates a drag into both offsets at once, as a share of the frame', () => {
    const { fixture, changes } = createFixture({ display: { offsetX: 0, offsetY: 0 } });
    drag(fixture, 40, -10);

    expect(changes).toEqual([{ offsetX: 20, offsetY: -10 }]);
  });

  it('adds a drag onto the offsets already stored', () => {
    const { fixture, changes } = createFixture({ display: { offsetX: 30, offsetY: 0 } });
    drag(fixture, 40, 0);

    expect(changes).toEqual([{ offsetX: 50, offsetY: 0 }]);
  });

  it('renders no preview at all without an image to frame', () => {
    const { fixture } = createFixture({ iconUrl: null });

    expect(fixture.nativeElement.querySelector('.idc-frame')).toBeNull();
    expect(fixture.nativeElement.querySelector('.idc-controls')).not.toBeNull();
  });

  it('accumulates edits that land before the stored framing catches up', () => {
    const { fixture, changes } = createFixture();
    fixture.componentInstance['onFitChange']('cover');
    fixture.componentInstance['onNumberChange']('zoom', 250);
    fixture.componentInstance['onNumberChange']('opacity', 35);

    expect(changes[changes.length - 1]).toEqual({ fit: 'cover', zoom: 250, opacity: 35 });
  });

  it('drops its working copy once the stored framing arrives', () => {
    const { fixture, changes } = createFixture();
    fixture.componentInstance['onNumberChange']('zoom', 250);
    fixture.componentRef.setInput('display', { opacity: 10 });
    fixture.detectChanges();
    fixture.componentInstance['onNumberChange']('offsetX', 5);

    expect(changes[changes.length - 1]).toEqual({ opacity: 10, offsetX: 5 });
  });

  it('zooms on the wheel, one step per notch', () => {
    const { fixture, changes } = createFixture({ display: { zoom: 100 } });
    frame(fixture).dispatchEvent(new WheelEvent('wheel', { deltaY: -1, bubbles: true, cancelable: true }));

    expect(changes).toEqual([{ zoom: 110 }]);
  });

  it('stops zooming out at the lower bound', () => {
    const { fixture, changes } = createFixture({ display: { zoom: 10 } });
    frame(fixture).dispatchEvent(new WheelEvent('wheel', { deltaY: 1, bubbles: true, cancelable: true }));

    expect(changes).toEqual([]);
  });

  it('asks for a reset rather than emitting a framing of its own', () => {
    const handle = createFixture({ display: { fit: 'cover', zoom: 300, opacity: 10 } });
    (handle.fixture.nativeElement.querySelector('.idc-reset button') as HTMLElement).click();

    expect(handle.resets).toBe(1);
    expect(handle.changes).toEqual([]);
  });

  it('frames the preview at the widget aspect ratio', () => {
    const { fixture } = createFixture({ aspectRatio: 2.1 });

    expect(frame(fixture).style.aspectRatio).toBe('2.1 / 1');
  });
});

describe('WidgetIconDisplayControlComponent action mode', () => {
  it('offers an Unchanged fit and selects it while nothing is set', () => {
    const { fixture } = createFixture({ actionMode: true });
    const options = Array.from(fixture.nativeElement.querySelectorAll('.seg-option') as NodeListOf<HTMLElement>);

    expect(options.map(option => option.textContent?.trim())).toEqual(['Unchanged', 'Contain', 'Cover']);
    expect(options[0].classList).toContain('active');
  });

  it('leaves a cleared number unchanged instead of writing the default', () => {
    const { fixture, changes } = createFixture({ actionMode: true, display: { zoom: 200 } });
    fixture.componentInstance['onNumberChange']('zoom', '');

    expect(changes).toEqual([{ zoom: undefined }]);
  });

  it('leaves a number box cleared while typing unchanged at once', async () => {
    const { fixture, changes } = createFixture({ actionMode: true, display: { zoom: 200 } });
    const box = numberBox(fixture, 'Zoom (%)');
    await settle(fixture);

    box.value = '';
    box.dispatchEvent(new Event('input'));
    await settle(fixture);

    expect(box.value).toBe('');
    expect(changes).toEqual([{ zoom: undefined }]);
  });

  it('writes a decimal typed into a position box at once', async () => {
    const { fixture, changes } = createFixture({ actionMode: true });

    await enter(fixture, numberBox(fixture, 'Position X (%)'), '12.5');

    expect(changes).toEqual([{ offsetX: 12.5 }]);
  });

  it('shows no preview, since the target widget\'s icon is unknowable while authoring', () => {
    const { fixture } = createFixture({ actionMode: true, iconUrl: null });

    expect(fixture.nativeElement.querySelector('.idc-frame')).toBeNull();
  });

  it('marks the reset as the state the block is in, which no field value could show', () => {
    const { fixture } = createFixture({ actionMode: true, resetActive: true });

    expect(fixture.nativeElement.querySelector('.idc-reset')?.classList).toContain('active');
  });

  it('asks for a reset, which for an action means clearing the stored framing', () => {
    const handle = createFixture({ actionMode: true, display: { zoom: 200 } });
    (handle.fixture.nativeElement.querySelector('.idc-reset button') as HTMLElement).click();

    expect(handle.resets).toBe(1);
    expect(handle.changes).toEqual([]);
  });
});
