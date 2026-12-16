import { ChangeDetectionStrategy, ChangeDetectorRef, Component, EventEmitter, Input, Output, provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';

import {
  GridRect,
  GridWidget,
  PinScope,
  WidgetData,
  WidgetType,
  rectsOverlap,
} from '@macro-deck/runtime';
import {
  DECK_DRAG_THRESHOLD_PX,
  IWidgetComponent,
  NoticeModalComponent,
  WidgetContextMenuComponent,
  WidgetGridComponent,
  WidgetRegistryService,
} from '@shared';

import { DeckEditorGridComponent } from './deck-editor-grid.component';
import { provideLocalizationTesting } from '../../../testing/localization-test-support';

@Component({
  selector: 'app-test-widget',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: '<div class="test-widget"></div>',
})
class TestWidgetComponent implements IWidgetComponent {
  @Input() data: WidgetData = {};
  @Input() width = 0;
  @Input() height = 0;
  @Input() disabled = false;
  @Input() contentScale = 1;
  @Input() widgetId?: string;
  @Input() ghost = false;
  @Output() pressedChange = new EventEmitter<boolean>();
}

const PINNED_MOVE_HINT_STORAGE_KEY = 'md.hint.dismissed.pinned-widget-locked';
const PIN_SCOPE_HINT_STORAGE_KEY = 'md.hint.dismissed.pin-scope-middle-click';

const GRID_SIZE_PX = 400;
const COLS = 4;
const ROWS = 4;
const CELL_PX = GRID_SIZE_PX / COLS;

describe('DeckEditorGridComponent', () => {
  let fixture: ComponentFixture<DeckEditorGridComponent>;
  let component: DeckEditorGridComponent;

  function gridWidget(overrides: Partial<GridWidget> = {}): GridWidget {
    return {
      id: 'w1',
      folderId: 'f1',
      x: 0,
      y: 0,
      w: 1,
      h: 1,
      type: WidgetType.Weather,
      data: {},
      ...overrides,
    };
  }

  beforeEach(() => {
    localStorage.removeItem(PINNED_MOVE_HINT_STORAGE_KEY);
    localStorage.removeItem(PIN_SCOPE_HINT_STORAGE_KEY);

    TestBed.configureTestingModule({
      imports: [DeckEditorGridComponent],
      providers: [provideZonelessChangeDetection(), provideLocalizationTesting()],
    });

    TestBed.inject(WidgetRegistryService).register({
      type: WidgetType.Weather,
      component: TestWidgetComponent,
      loadEditorComponent: () => Promise.resolve(TestWidgetComponent as never),
    });

    fixture = TestBed.createComponent(DeckEditorGridComponent);
    component = fixture.componentInstance;
  });

  afterEach(() => {
    localStorage.removeItem(PINNED_MOVE_HINT_STORAGE_KEY);
    localStorage.removeItem(PIN_SCOPE_HINT_STORAGE_KEY);
  });

  interface RenderOptions {
    editMode?: boolean;
    selectedWidgetIds?: ReadonlySet<string>;
    cutWidgetIds?: ReadonlySet<string>;
    cols?: number;
    rows?: number;
    gridPx?: number;
    spacing?: number;
    borderRadius?: number;
  }

  function render(widgets: GridWidget[], options: RenderOptions = {}): void {
    const cols = options.cols ?? COLS;
    const rows = options.rows ?? ROWS;
    const gridPx = options.gridPx ?? GRID_SIZE_PX;
    const spacing = options.spacing ?? 0;
    fixture.componentRef.setInput('cols', cols);
    fixture.componentRef.setInput('rows', rows);
    if (options.borderRadius !== undefined) fixture.componentRef.setInput('borderRadius', options.borderRadius);
    fixture.componentRef.setInput('spacing', spacing);
    fixture.componentRef.setInput('outerMargin', 0);
    fixture.componentRef.setInput('editMode', options.editMode ?? true);
    fixture.componentRef.setInput('selectedWidgetIds', options.selectedWidgetIds ?? new Set<string>());
    fixture.componentRef.setInput('cutWidgetIds', options.cutWidgetIds ?? new Set<string>());
    fixture.componentRef.setInput('widgets', widgets);
    fixture.detectChanges();

    // A headless wrapper measures 0x0, which would collapse every cell to nothing. Feed the real
    // solver a fixed box instead of stubbing it, so the pointer maths under test is the maths the
    // grid ships, and pin the container's viewport origin so client coordinates are grid pixels.
    const box = {
      left: 0, top: 0, right: gridPx, bottom: gridPx,
      width: gridPx, height: gridPx, x: 0, y: 0, toJSON: () => ({}),
    } as DOMRect;
    spyOn(grid().wrapper.nativeElement, 'getBoundingClientRect').and.returnValue(box);
    spyOn(grid().gridContainer.nativeElement, 'getBoundingClientRect').and.returnValue(box);
    grid().metrics.configure({ cols, rows, spacing, outerMargin: 0 });
    grid().metrics.measure(gridPx, gridPx);
    fixture.detectChanges();
  }

  function grid(): WidgetGridComponent {
    return fixture.debugElement.query(By.directive(WidgetGridComponent)).componentInstance as WidgetGridComponent;
  }

  function host(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function tiles(): HTMLElement[] {
    return Array.from(host().querySelectorAll('shared-widget-item'));
  }

  function chrome(index = 0): HTMLElement {
    const element = tiles()[index].querySelector<HTMLElement>('.widget-chrome');
    if (!element) throw new Error(`no .widget-chrome on tile ${index}`);
    return element;
  }

  function pointer(target: EventTarget, type: string, x: number, y: number, init: PointerEventInit = {}): PointerEvent {
    const event = new PointerEvent(type, { clientX: x, clientY: y, button: 0, bubbles: true, cancelable: true, ...init });
    target.dispatchEvent(event);
    return event;
  }

  function mouse(target: EventTarget, type: string, init: MouseEventInit = {}): MouseEvent {
    const event = new MouseEvent(type, { bubbles: true, cancelable: true, ...init });
    target.dispatchEvent(event);
    return event;
  }

  function dragTile(index: number, init: PointerEventInit = {}): void {
    pointer(chrome(index), 'pointerdown', 100, 100, init);
    pointer(document, 'pointermove', 100 + DECK_DRAG_THRESHOLD_PX * 10, 100, init);
    fixture.detectChanges();
  }

  function dragIsLive(): boolean {
    return host().querySelector('.ghost-layer') !== null;
  }

  function openNoticeHeading(): string | null {
    return host().querySelector('shared-notice-modal .modal-title')?.textContent?.trim() ?? null;
  }

  function closeNotice(dontShowAgain: boolean): void {
    const notice = fixture.debugElement.query(By.directive(NoticeModalComponent));
    (notice.componentInstance as NoticeModalComponent).closed.emit(dontShowAgain);
    fixture.detectChanges();
  }

  function contextMenu(): WidgetContextMenuComponent | null {
    return (fixture.debugElement.query(By.directive(WidgetContextMenuComponent))
      ?.componentInstance as WidgetContextMenuComponent) ?? null;
  }

  function collect<T>(output: { subscribe(next: (value: T) => void): unknown }): T[] {
    const events: T[] = [];
    output.subscribe(value => events.push(value));
    return events;
  }

  // --- middle-click pin shortcut (issues #212, #245) ---------------------------------------------

  describe('middle-click pin shortcut', () => {
    it('pins without a scope, so the host applies its profile-wide default', () => {
      render([gridWidget()]);
      const pins = collect<{ widget: GridWidget; pinned: boolean; scope?: PinScope }>(component.widgetPinnedChange);

      mouse(chrome(), 'auxclick', { button: 1 });

      expect(pins.length).toBe(1);
      expect(pins[0].widget.id).toBe('w1');
      expect(pins[0].pinned).toBeTrue();
      expect(pins[0].scope).toBeUndefined();
    });

    it('unpins a pinned widget, so the shortcut is a true toggle', () => {
      render([gridWidget({ isPinned: true })]);
      const pins = collect<{ widget: GridWidget; pinned: boolean }>(component.widgetPinnedChange);

      mouse(chrome(), 'auxclick', { button: 1 });

      expect(pins.length).toBe(1);
      expect(pins[0].pinned).toBeFalse();
    });

    it('prevents the browser default so the middle click is not pasted or scrolled', () => {
      render([gridWidget()]);

      const event = mouse(chrome(), 'auxclick', { button: 1 });

      expect(event.defaultPrevented).toBeTrue();
    });

    it('explains the pin scope the first time the shortcut pins', () => {
      render([gridWidget()]);

      mouse(chrome(), 'auxclick', { button: 1 });
      fixture.detectChanges();

      expect(openNoticeHeading()).toBe('Pinned to every folder');
    });

    it('shows no scope hint when the shortcut unpins', () => {
      render([gridWidget({ isPinned: true })]);

      mouse(chrome(), 'auxclick', { button: 1 });
      fixture.detectChanges();

      expect(openNoticeHeading()).toBeNull();
    });

    it('stops explaining once the user ticks it off, and remembers that across a reload', () => {
      render([gridWidget(), gridWidget({ id: 'w2', x: 1 })]);

      mouse(chrome(0), 'auxclick', { button: 1 });
      fixture.detectChanges();
      closeNotice(true);

      mouse(chrome(1), 'auxclick', { button: 1 });
      fixture.detectChanges();

      expect(openNoticeHeading()).toBeNull();
      expect(localStorage.getItem(PIN_SCOPE_HINT_STORAGE_KEY)).not.toBeNull();
    });

    it('keeps explaining when the user closes it without ticking it off', () => {
      render([gridWidget(), gridWidget({ id: 'w2', x: 1 })]);

      mouse(chrome(0), 'auxclick', { button: 1 });
      fixture.detectChanges();
      closeNotice(false);

      mouse(chrome(1), 'auxclick', { button: 1 });
      fixture.detectChanges();

      expect(openNoticeHeading()).toBe('Pinned to every folder');
    });

    it('ignores auxiliary buttons other than the middle one', () => {
      render([gridWidget()]);
      const pins = collect(component.widgetPinnedChange);

      mouse(chrome(), 'auxclick', { button: 2 });

      expect(pins).toEqual([]);
    });

    it('starts no drag on a middle-button press, and suppresses browser autoscroll', () => {
      render([gridWidget()]);

      const press = pointer(chrome(), 'pointerdown', 100, 100, { button: 1 });
      pointer(document, 'pointermove', 200, 100);
      fixture.detectChanges();

      expect(dragIsLive()).toBeFalse();
      expect(press.defaultPrevented).toBeTrue();
    });

    it('arms no pinned-move watch on a middle-button press', () => {
      render([gridWidget({ isPinned: true })]);

      pointer(chrome(), 'pointerdown', 100, 100, { button: 1 });
      pointer(document, 'pointermove', 400, 400);
      fixture.detectChanges();

      expect(openNoticeHeading()).toBeNull();
    });

    it('changes nothing outside edit mode - the tile carries no chrome at all', () => {
      render([gridWidget()], { editMode: false });
      const pins = collect(component.widgetPinnedChange);

      expect(host().querySelector('.widget-chrome')).toBeNull();

      mouse(tiles()[0].querySelector('.widget')!, 'auxclick', { button: 1 });
      fixture.detectChanges();

      expect(pins).toEqual([]);
      expect(openNoticeHeading()).toBeNull();
    });
  });

  // --- moving widgets ---------------------------------------------------------------------------

  describe('dragging widgets', () => {
    it('starts a drag on an unmodified press of an unpinned tile', () => {
      render([gridWidget()]);

      dragTile(0);

      expect(dragIsLive()).toBeTrue();
    });

    for (const modifier of ['metaKey', 'shiftKey'] as const) {
      // A drag armed by a modifier-held press lets a few pixels of travel raise click suppression,
      // which swallows the select/deselect outright - and on an already-selected widget it drags the
      // whole group instead of toggling. A selection gesture must never arm a drag. Ctrl is not a
      // selection modifier everywhere, so it stays with isSelectionModifierEvent's own spec.
      it(`starts no drag when the press is held with ${modifier}`, () => {
        render([gridWidget()]);

        dragTile(0, { [modifier]: true });

        expect(dragIsLive()).toBeFalse();
      });
    }

    it('starts no drag and explains the block when a selected member is pinned (issue #213)', () => {
      render(
        [gridWidget({ id: 'a' }), gridWidget({ id: 'b', x: 1, isPinned: true })],
        { selectedWidgetIds: new Set(['a', 'b']) },
      );

      dragTile(0);

      expect(dragIsLive()).toBeFalse();
      expect(openNoticeHeading()).toBe('Widget is pinned');
    });
  });

  // --- pinned widgets (issue #117) --------------------------------------------------------------

  describe('pinned widgets', () => {
    it('shows the pin badge and offers no resize handle in edit mode', () => {
      render([gridWidget({ isPinned: true })]);

      expect(chrome().querySelector('.pin-badge')).not.toBeNull();
      expect(chrome().querySelector('.resize-handle')).toBeNull();
    });

    it('names the reach of a subtree pin in the badge tooltip', () => {
      render([gridWidget({ isPinned: true, pinScope: 'Subtree' })]);

      const tooltip = chrome().querySelector<HTMLElement>('.pin-badge')!.title;

      expect(tooltip).toContain('this folder and its subfolders');
      expect(tooltip).not.toContain('every folder of this profile');
    });

    it('names the reach of a profile pin in the badge tooltip', () => {
      render([gridWidget({ isPinned: true, pinScope: 'Profile' })]);

      const tooltip = chrome().querySelector<HTMLElement>('.pin-badge')!.title;

      expect(tooltip).toContain('every folder of this profile');
      expect(tooltip).not.toContain('this folder and its subfolders');
    });

    it('falls back to the profile-wide tooltip when the scope is absent', () => {
      render([gridWidget({ isPinned: true })]);

      expect(chrome().querySelector<HTMLElement>('.pin-badge')!.title)
        .toContain('every folder of this profile');
    });

    it('opens the editor on a plain click, raising neither a drag nor the pinned notice', () => {
      render([gridWidget({ isPinned: true })]);
      const edits = collect<GridWidget>(component.widgetEdit);

      pointer(chrome(), 'pointerdown', 100, 100);
      pointer(document, 'pointermove', 102, 101);
      pointer(document, 'pointerup', 102, 101);
      mouse(chrome(), 'click');
      fixture.detectChanges();

      expect(edits.length).toBe(1);
      expect(dragIsLive()).toBeFalse();
      expect(openNoticeHeading()).toBeNull();
    });

    it('reports the block once the pointer travels far enough to be a move, and not again', () => {
      render([gridWidget({ isPinned: true })]);

      pointer(chrome(), 'pointerdown', 100, 100);
      pointer(document, 'pointermove', 140, 100);
      fixture.detectChanges();
      expect(openNoticeHeading()).toBe('Widget is pinned');
      expect(dragIsLive()).toBeFalse();

      // Further travel in the same press must not raise the notice a second time.
      closeNotice(false);
      pointer(document, 'pointermove', 180, 100);
      fixture.detectChanges();

      expect(openNoticeHeading()).toBeNull();
    });

    it('stops watching after the press ends, so a later move is not mistaken for a drag', () => {
      render([gridWidget({ isPinned: true })]);

      pointer(chrome(), 'pointerdown', 100, 100);
      pointer(document, 'pointerup', 100, 100);
      pointer(document, 'pointermove', 400, 400);
      fixture.detectChanges();

      expect(openNoticeHeading()).toBeNull();
    });
  });

  // --- clicking a tile (issue #213) --------------------------------------------------------------

  describe('clicking a tile', () => {
    it('requests the editor, not a selection, on a plain click', () => {
      render([gridWidget()]);
      const edits = collect<GridWidget>(component.widgetEdit);
      const selects = collect(component.widgetSelect);

      mouse(chrome(), 'click');

      expect(edits.length).toBe(1);
      expect(selects).toEqual([]);
    });

    it('requests a toggle, not the editor, on a Cmd (meta) click', () => {
      render([gridWidget()]);
      const edits = collect(component.widgetEdit);
      const selects = collect<{ widget: GridWidget; toggle: boolean; range: boolean }>(component.widgetSelect);

      mouse(chrome(), 'click', { metaKey: true });

      expect(selects.map(s => ({ toggle: s.toggle, range: s.range }))).toEqual([{ toggle: true, range: false }]);
      expect(edits).toEqual([]);
    });

    it('requests a range on a Shift+click', () => {
      render([gridWidget()]);
      const selects = collect<{ widget: GridWidget; toggle: boolean; range: boolean }>(component.widgetSelect);

      mouse(chrome(), 'click', { shiftKey: true });

      expect(selects.map(s => ({ toggle: s.toggle, range: s.range }))).toEqual([{ toggle: false, range: true }]);
    });

    it('neither selects nor edits when the click follows a drag', () => {
      render([gridWidget()]);
      const edits = collect(component.widgetEdit);
      const selects = collect(component.widgetSelect);

      dragTile(0);
      pointer(document, 'pointerup', 100 + DECK_DRAG_THRESHOLD_PX * 10, 100);
      // Modifier held on purpose: a plain click would pass whichever order the suppression check and
      // the selection branch run in, so it would not pin the ordering this test exists for.
      mouse(chrome(), 'click', { metaKey: true });

      expect(edits).toEqual([]);
      expect(selects).toEqual([]);
    });
  });

  // --- the editing context menu ------------------------------------------------------------------

  describe('the editing context menu', () => {
    it('opens at the pointer on a right-click and suppresses the native menu', () => {
      render([gridWidget()]);

      const event = mouse(chrome(), 'contextmenu', { clientX: 37, clientY: 91 });
      fixture.detectChanges();

      const menu = contextMenu()!;
      expect(menu.isOpen()).toBeTrue();
      expect(menu.mode()).toBe('widget');
      expect([menu.x(), menu.y()]).toEqual([37, 91]);
      expect(event.defaultPrevented).toBeTrue();
    });

    it('offers editing a selection of one type together and hands it over top-left first', () => {
      render(
        [gridWidget({ id: 'b', x: 1, y: 1 }), gridWidget({ id: 'a', x: 0, y: 0 }), gridWidget({ id: 'c', x: 2, y: 0 })],
        { selectedWidgetIds: new Set(['a', 'b']) },
      );
      const edited = collect<GridWidget[]>(component.widgetsEdit);
      const single = collect(component.widgetEdit);

      mouse(chrome(0), 'contextmenu', { clientX: 5, clientY: 5 });
      fixture.detectChanges();

      expect(contextMenu()!.canEditSelection()).toBeTrue();

      component.onContextMenuAction('edit');

      expect(edited.map(widgets => widgets.map(w => w.id))).toEqual([['a', 'b']]);
      expect(single).toEqual([]);
    });

    it('does not offer editing a selection of different widget types together', () => {
      render(
        [gridWidget({ id: 'a', x: 0 }), gridWidget({ id: 'b', x: 1, type: WidgetType.Clock })],
        { selectedWidgetIds: new Set(['a', 'b']) },
      );

      mouse(chrome(0), 'contextmenu', { clientX: 5, clientY: 5 });
      fixture.detectChanges();

      expect(contextMenu()!.canEditSelection()).toBeFalse();
    });

    it('opens no editing context menu outside edit mode', () => {
      render([gridWidget()], { editMode: false });

      mouse(tiles()[0].querySelector('.widget')!, 'contextmenu', { clientX: 37, clientY: 91 });
      fixture.detectChanges();

      expect(contextMenu()).toBeNull();
      expect(host().querySelector('.op-panel')).toBeNull();
    });
  });

  // --- the edit chrome ---------------------------------------------------------------------------

  it('shows the edit chrome without a hover delete button (issue #243)', () => {
    render([gridWidget()]);

    expect(chrome().querySelector('.edit-overlay')).not.toBeNull();
    expect(chrome().querySelector('.resize-handle')).not.toBeNull();
    expect(host().querySelector('.delete-btn')).toBeNull();
  });

  describe('corner chrome at a large corner radius', () => {
    const SELECTION_RING_PX = 5;
    const LARGE_RADIUS = 60;

    interface CornerProbe {
      element: HTMLElement;
      corner: 'top-left' | 'bottom-right';
      clearance: number;
    }

    function layOut(): void {
      // Keep the hit-test probes in the viewport even when Karma's reporter grows above the fixture.
      host().style.position = 'fixed';
      host().style.left = '0';
      host().style.top = '0';
      fixture.debugElement.query(By.directive(WidgetGridComponent)).injector.get(ChangeDetectorRef).markForCheck();
      fixture.detectChanges();
    }

    function expectInsideRoundedCorner({ element, corner, clearance }: CornerProbe): void {
      const tile = tiles()[0].querySelector<HTMLElement>('.widget')!.getBoundingClientRect();
      const box = element.getBoundingClientRect();
      const radius = Math.min(LARGE_RADIUS * grid().contentScale, tile.width / 2, tile.height / 2);
      const centreX = box.left + box.width / 2;
      const centreY = box.top + box.height / 2;
      const arcX = corner === 'top-left' ? tile.left + radius : tile.right - radius;
      const arcY = corner === 'top-left' ? tile.top + radius : tile.bottom - radius;

      expect(Math.hypot(centreX - arcX, centreY - arcY) + box.width / 2).toBeLessThanOrEqual(radius - clearance);
      expect(centreX).toBeLessThan(window.innerWidth);
      expect(centreY).toBeLessThan(window.innerHeight);
      expect(element.contains(document.elementFromPoint(centreX, centreY))).toBeTrue();
    }

    it('keeps the resize dot inside the rounded corner and clear of the selection ring', () => {
      render([gridWidget()], { cols: 2, rows: 2, gridPx: 480, borderRadius: LARGE_RADIUS });
      layOut();

      expect(grid().contentScale).toBeGreaterThan(1);
      expectInsideRoundedCorner({
        element: chrome().querySelector<HTMLElement>('.resize-dot')!,
        corner: 'bottom-right',
        clearance: SELECTION_RING_PX,
      });
    });

    it('keeps the pin badge inside the rounded corner', () => {
      render([gridWidget({ isPinned: true })], { cols: 2, rows: 2, gridPx: 480, borderRadius: LARGE_RADIUS });
      layOut();

      expectInsideRoundedCorner({
        element: chrome().querySelector<HTMLElement>('.pin-badge')!,
        corner: 'top-left',
        clearance: 0,
      });
    });

    it('leaves the resize handle in the corner at the default radius', () => {
      render([gridWidget()], { gridPx: 480, borderRadius: 22 });
      layOut();

      const tile = tiles()[0].querySelector<HTMLElement>('.widget')!.getBoundingClientRect();
      const handle = chrome().querySelector<HTMLElement>('.resize-handle')!.getBoundingClientRect();

      expect(grid().contentScale).toBeCloseTo(1, 5);
      expect(tile.width).toBeGreaterThan(100);
      expect(handle.right).toBeCloseTo(tile.right, 1);
      expect(handle.bottom).toBeCloseTo(tile.bottom, 1);
    });
  });

  // --- marquee selection (issue #213) ------------------------------------------------------------

  describe('marquee selection', () => {
    // No widgets are rendered in this block, so the first cell is free.
    function emptyCell(): HTMLElement {
      return host().querySelector<HTMLElement>('.empty-cell')!;
    }

    it('emits marqueeSelect covering the dragged cells once the drag clears the threshold', () => {
      render([]);
      const events = collect<{ rect: GridRect; additive: boolean }>(component.marqueeSelect);

      pointer(grid().gridContainer.nativeElement, 'pointerdown', CELL_PX * 0.1, CELL_PX * 0.1);
      pointer(document, 'pointermove', CELL_PX * 1.5, CELL_PX * 1.5);
      pointer(document, 'pointerup', CELL_PX * 1.5, CELL_PX * 1.5);

      expect(events).toEqual([{ rect: { x: 0, y: 0, w: 2, h: 2 }, additive: false }]);
    });

    it('marks the release additive when Ctrl/Cmd is held', () => {
      render([]);
      const events = collect<{ rect: GridRect; additive: boolean }>(component.marqueeSelect);

      pointer(grid().gridContainer.nativeElement, 'pointerdown', CELL_PX * 0.1, CELL_PX * 0.1);
      pointer(document, 'pointermove', CELL_PX * 1.5, CELL_PX * 1.5);
      pointer(document, 'pointerup', CELL_PX * 1.5, CELL_PX * 1.5, { ctrlKey: true });

      expect(events[0].additive).toBeTrue();
    });

    it('treats a below-threshold press on an empty cell as a click, not a marquee', () => {
      render([]);
      const marquees = collect(component.marqueeSelect);
      const cellClicks = collect<{ x: number; y: number }>(component.cellClick);

      const startX = CELL_PX * 0.1;
      const startY = CELL_PX * 0.1;
      const jitter = Math.max(1, DECK_DRAG_THRESHOLD_PX - 1);

      pointer(emptyCell(), 'pointerdown', startX, startY);
      pointer(document, 'pointermove', startX + jitter, startY);
      pointer(document, 'pointerup', startX + jitter, startY);
      mouse(emptyCell(), 'click');

      expect(marquees).toEqual([]);
      expect(cellClicks).toEqual([{ x: 0, y: 0 }]);
    });

    it('never starts a marquee from a press on a widget', () => {
      render([gridWidget()]);
      const marquees = collect(component.marqueeSelect);

      pointer(chrome(), 'pointerdown', CELL_PX * 0.1, CELL_PX * 0.1);
      pointer(document, 'pointermove', CELL_PX * 1.5, CELL_PX * 1.5);
      pointer(document, 'pointerup', CELL_PX * 1.5, CELL_PX * 1.5);

      expect(marquees).toEqual([]);
    });
  });

  describe('box selection beside the cells', () => {
    const EVERY_CELL = Array.from({ length: COLS * ROWS }, (_, index) =>
      gridWidget({ id: `${index % COLS},${Math.floor(index / COLS)}`, x: index % COLS, y: Math.floor(index / COLS) }));

    function boxSelect(widgets: GridWidget[], from: [number, number], to: [number, number]): string[] {
      const events = collect<{ rect: GridRect; additive: boolean }>(component.marqueeSelect);
      pointer(grid().wrapper.nativeElement, 'pointerdown', ...from);
      pointer(document, 'pointermove', ...to);
      pointer(document, 'pointerup', ...to);
      expect(events.length).toBe(1);
      return widgets.filter(widget => rectsOverlap(widget, events[0].rect)).map(widget => widget.id);
    }

    const outside = GRID_SIZE_PX + 50;
    const cases: { name: string; from: [number, number]; to: [number, number]; ids: string[] }[] = [
      { name: 'top left', from: [-50, -50], to: [CELL_PX * 1.5, CELL_PX * 0.5], ids: ['0,0', '1,0'] },
      { name: 'bottom right', from: [outside, outside], to: [CELL_PX * 2.5, CELL_PX * 3.5], ids: ['2,3', '3,3'] },
      { name: 'left', from: [-50, CELL_PX * 1.2], to: [CELL_PX * 0.5, CELL_PX * 1.8], ids: ['0,1'] },
    ];
    for (const { name, from, to, ids } of cases) {
      it(`selects the widgets a box from the ${name} covers`, () => {
        render(EVERY_CELL);
        expect(boxSelect(EVERY_CELL, from, to)).toEqual(ids);
      });
    }

    for (const [side, x] of [['left', -50], ['right', outside]] as const) {
      it(`selects nothing with a box that stays on the ${side} of the grid`, () => {
        render(EVERY_CELL);
        expect(boxSelect(EVERY_CELL, [x, -50], [x + 20, outside])).toEqual([]);
      });
    }

    it('selects only a widget spanning the gap the box stays in', () => {
      const tall = gridWidget({ id: 'tall', h: 2 });
      const widgets = [tall, gridWidget({ id: 'above', x: 1 }), gridWidget({ id: 'below', x: 1, y: 1 })];
      render(widgets, { spacing: 12 });
      const { padding, cellHeight, gap } = grid().cellDimensions;
      expect(gap).toBeGreaterThan(2);
      const inGap = padding + cellHeight + gap / 2;

      expect(boxSelect(widgets, [-50, inGap], [outside, inGap + 1])).toEqual(['tall']);
    });

    it('leaves out the widget before the gap the box starts in', () => {
      render(EVERY_CELL, { spacing: 12 });
      const { padding, cellWidth, gap } = grid().cellDimensions;
      const inGap = padding + cellWidth + gap / 2;

      expect(boxSelect(EVERY_CELL, [inGap, -50], [inGap + cellWidth / 2, padding + 5])).toEqual(['1,0']);
    });

    it('starts no box on a locked deck', () => {
      render(EVERY_CELL, { editMode: false });
      const marquees = collect(component.marqueeSelect);
      pointer(grid().wrapper.nativeElement, 'pointerdown', -50, -50);
      pointer(document, 'pointermove', CELL_PX, CELL_PX);
      pointer(document, 'pointerup', CELL_PX, CELL_PX);
      expect(marquees).toEqual([]);
    });
  });

  describe('clicking beside the cells while a selection is active', () => {
    let cleared: number;

    function renderSelected(selected = ['w1'], editMode = true): void {
      render([gridWidget()], { selectedWidgetIds: new Set(selected), editMode });
      cleared = 0;
      component.selectionClear.subscribe(() => cleared++);
    }

    function press(target: HTMLElement, init: PointerEventInit = {}): void {
      pointer(target, 'pointerdown', -50, -50, init);
      pointer(target, 'pointerup', -50, -50, init);
      mouse(target, 'click', init);
    }

    it('clears the selection on a click around the grid', () => {
      renderSelected();
      press(grid().wrapper.nativeElement);
      expect(cleared).toBe(1);
    });

    it('clears the selection on a click between the cells', () => {
      renderSelected();
      press(grid().gridContainer.nativeElement);
      expect(cleared).toBe(1);
    });

    for (const modifier of ['ctrlKey', 'metaKey', 'shiftKey'] as const) {
      it(`keeps the selection when ${modifier} is held`, () => {
        renderSelected();
        press(grid().wrapper.nativeElement, { [modifier]: true });
        expect(cleared).toBe(0);
      });
    }

    it('keeps the selection when the press only closes an open menu', () => {
      renderSelected();
      mouse(chrome(), 'contextmenu', { clientX: 10, clientY: 10 });
      fixture.detectChanges();
      expect(contextMenu()!.isOpen()).toBeTrue();

      const wrapper = grid().wrapper.nativeElement;
      pointer(wrapper, 'pointerdown', -50, -50);
      mouse(wrapper, 'mousedown');
      fixture.detectChanges();
      pointer(wrapper, 'pointerup', -50, -50);
      expect(contextMenu()!.isOpen()).toBeFalse();
      expect(cleared).toBe(0);

      press(wrapper);
      expect(cleared).toBe(1);
    });

    it('keeps the selection when the browser cancels the press', () => {
      renderSelected();
      pointer(grid().wrapper.nativeElement, 'pointerdown', -50, -50);
      pointer(document, 'pointercancel', -50, -50);
      expect(cleared).toBe(0);
    });

    it('keeps the selection when a press on a widget is released around the grid', () => {
      renderSelected();
      pointer(chrome(), 'pointerdown', 10, 10);
      pointer(document, 'pointerup', -50, -50);
      mouse(grid().wrapper.nativeElement, 'click');
      expect(cleared).toBe(0);
    });

    it('does nothing on a locked deck', () => {
      renderSelected(['w1'], false);
      press(grid().wrapper.nativeElement);
      expect(cleared).toBe(0);
    });

    it('clears once and adds no widget on a full press of an empty cell', () => {
      renderSelected();
      const cells = collect(component.cellClick);
      press(host().querySelectorAll<HTMLElement>('.empty-cell')[1]);
      expect(cleared).toBe(1);
      expect(cells).toEqual([]);
    });
  });

  describe('clicking empty space while a selection is active', () => {
    // Cell 0 is where the fixture's widget sits, and the grid only reports clicks on free cells.
    function freeCell(): HTMLElement {
      return host().querySelectorAll<HTMLElement>('.empty-cell')[1];
    }

    it('clears the selection on a plain click', () => {
      render([gridWidget()], { selectedWidgetIds: new Set(['w1']) });
      const cells = collect(component.cellClick);
      let cleared = 0;
      component.selectionClear.subscribe(() => cleared++);

      mouse(freeCell(), 'click');

      expect(cleared).toBe(1);
      expect(cells).toEqual([]);
    });

    it('still offers a new widget when a modifier is held', () => {
      // A modified click on empty space is not "deselect" - the modifiers are how the user extends a
      // selection, so the click keeps its ordinary meaning and opens the type selector.
      render([gridWidget()], { selectedWidgetIds: new Set(['w1']) });
      const cells = collect(component.cellClick);
      let cleared = 0;
      component.selectionClear.subscribe(() => cleared++);

      mouse(freeCell(), 'click', { metaKey: true });

      expect(cleared).toBe(0);
      expect(cells.length).toBe(1);
    });
  });

  describe('per-tile render state', () => {
    it('dims a widget that is pending a cut, and only that widget', () => {
      render([gridWidget(), gridWidget({ id: 'w2', x: 1 })], { cutWidgetIds: new Set(['w1']) });

      const dimmed = host().querySelectorAll('shared-widget-item .widget.is-cut');
      expect(dimmed.length).toBe(1);
      expect(component.renderStates().get('w1')?.dimmed).toBeTrue();
      expect(component.renderStates().has('w2')).toBeFalse();
    });

    it('hides the widget being dragged, because its visuals move to the ghost', () => {
      render([gridWidget()]);

      dragTile(0);

      expect(component.renderStates().get('w1')?.hidden).toBeTrue();
      expect(host().querySelector('shared-widget-item .widget.drag-source')).not.toBeNull();
    });

    describe('moving a widget', () => {
      function coveredCells(): number[] {
        const cells = Array.from(host().querySelectorAll('.empty-cell'));
        return cells.flatMap((cell, index) => (cell.classList.contains('occupied') ? [index] : []));
      }

      it('shows the cells the dragged widget leaves as empty cells, and covers them again once the drag is cancelled', () => {
        render([gridWidget({ w: 2, h: 1 })]);
        expect(coveredCells()).toEqual([0, 1]);

        dragTile(0);
        expect(coveredCells()).toEqual([]);

        pointer(document, 'pointercancel', 100, 100);
        fixture.detectChanges();
        expect(coveredCells()).toEqual([0, 1]);
      });

      it('keeps the widget cells while a press has not moved past the drag threshold', () => {
        render([gridWidget({ w: 2, h: 1 })]);

        pointer(chrome(0), 'pointerdown', 100, 100);
        fixture.detectChanges();

        expect(coveredCells()).toEqual([0, 1]);
        pointer(document, 'pointerup', 100, 100);
      });
    });

    it('re-dims a cut widget after the deck it lives on comes back', () => {
      // Navigating away and back changes the widget list without the clipboard or any drag changing.
      // A render state derived from the plain input rather than a signal would stay on the map it
      // built for the other folder, and the cut widget would come back undimmed.
      render([gridWidget()], { cutWidgetIds: new Set(['w1']) });
      expect(component.renderStates().get('w1')?.dimmed).toBeTrue();

      fixture.componentRef.setInput('widgets', [gridWidget({ id: 'other' })]);
      fixture.detectChanges();
      expect(component.renderStates().has('w1')).toBeFalse();

      fixture.componentRef.setInput('widgets', [gridWidget()]);
      fixture.detectChanges();

      expect(component.renderStates().get('w1')?.dimmed).toBeTrue();
      expect(host().querySelector('shared-widget-item .widget.is-cut')).not.toBeNull();
    });

    it('leaves an untouched deck entirely undecorated', () => {
      render([gridWidget(), gridWidget({ id: 'w2', x: 1 })]);

      expect(component.renderStates().size).toBe(0);
      expect(host().querySelector('.widget.is-cut')).toBeNull();
      expect(host().querySelector('.widget.drag-source')).toBeNull();
    });
  });

  describe('resizing a widget', () => {
    function coveredCells(): number[] {
      const cells = Array.from(host().querySelectorAll('.empty-cell'));
      return cells.flatMap((cell, index) => (cell.classList.contains('occupied') ? [index] : []));
    }

    function nextFrame(): Promise<void> {
      return new Promise(resolve => requestAnimationFrame(() => resolve()));
    }

    it('shows the freed cells as empty cells before the resize is dropped, and matches the grid after it', async () => {
      render([gridWidget({ w: 2, h: 2 })]);
      const commits = collect<ReadonlyMap<string, GridRect>>(component.layoutCommit);
      expect(coveredCells()).toEqual([0, 1, 4, 5]);

      const handle = chrome().querySelector<HTMLElement>('.resize-handle')!;
      pointer(handle, 'pointerdown', 2 * CELL_PX - 10, 2 * CELL_PX - 10);
      pointer(document, 'pointermove', CELL_PX - 10, CELL_PX - 10);
      await nextFrame();
      fixture.detectChanges();

      expect(coveredCells()).toEqual([0]);

      pointer(document, 'pointerup', CELL_PX - 10, CELL_PX - 10);
      const committed = commits.at(-1)!;
      fixture.componentRef.setInput('widgets', [gridWidget({ ...committed.get('w1')! })]);
      fixture.detectChanges();

      expect(coveredCells()).toEqual([0]);
    });
  });

  describe('a device that limits widget spans', () => {
    function limitSpans(cols: number | null, rows: number | null, device = 'Stream Deck'): void {
      fixture.componentRef.setInput('maxWidgetCols', cols);
      fixture.componentRef.setInput('maxWidgetRows', rows);
      fixture.componentRef.setInput('maxWidgetColsDevice', cols === null ? null : device);
      fixture.componentRef.setInput('maxWidgetRowsDevice', rows === null ? null : device);
    }

    it('locks the resize handle of a single-cell widget and names the device', () => {
      limitSpans(1, 1);
      render([gridWidget()]);

      const handle = chrome().querySelector<HTMLElement>('.resize-handle')!;
      pointer(handle, 'pointerdown', CELL_PX - 10, CELL_PX - 10);
      pointer(document, 'pointermove', 3 * CELL_PX, CELL_PX - 10);
      fixture.detectChanges();

      expect(handle.classList).toContain('is-locked');
      expect(handle.title).toBe('Fixed by Stream Deck');
      expect(dragIsLive()).toBeFalse();
    });

    it('names both devices on the locked handle when each limits one axis', () => {
      limitSpans(1, 1);
      fixture.componentRef.setInput('maxWidgetRowsDevice', 'Macro Pad');
      render([gridWidget()]);

      expect(chrome().querySelector<HTMLElement>('.resize-handle')!.title).toBe('Fixed by Stream Deck, Macro Pad');
    });

    it('stops a resize at the limit', () => {
      limitSpans(2, null);
      render([gridWidget()]);
      const commits = collect<ReadonlyMap<string, GridRect>>(component.layoutCommit);

      const handle = chrome().querySelector<HTMLElement>('.resize-handle')!;
      pointer(handle, 'pointerdown', CELL_PX - 10, CELL_PX - 10);
      pointer(document, 'pointermove', 4 * CELL_PX - 10, CELL_PX - 10);
      pointer(document, 'pointerup', 4 * CELL_PX - 10, CELL_PX - 10);

      expect(handle.hasAttribute('title')).toBeFalse();
      expect(commits.at(-1)?.get('w1')?.w).toBe(2);
    });

    it('flags a stored widget larger than the device shows, naming that device', () => {
      limitSpans(1, 1);
      render([gridWidget({ id: 'wide', w: 2 }), gridWidget({ id: 'single', x: 3 })]);

      const badges = Array.from(host().querySelectorAll<HTMLElement>('.span-badge'));
      const wideChrome = badges[0]?.closest('.widget-chrome');

      expect(badges.length).toBe(1);
      expect(badges[0].title).toBe('Stream Deck can\'t show a widget this large.');
      expect(wideChrome?.querySelector('.resize-handle')?.classList).not.toContain('is-locked');
      expect(host().querySelectorAll('.resize-handle.is-locked').length).toBe(1);
    });

    it('changes nothing without a limit', () => {
      render([gridWidget({ w: 2 })]);

      const handle = chrome().querySelector<HTMLElement>('.resize-handle')!;

      expect(handle.classList).not.toContain('is-locked');
      expect(handle.hasAttribute('title')).toBeFalse();
      expect(chrome().querySelector('.span-badge')).toBeNull();
    });
  });

  describe('running a widget from its context menu', () => {
    const shortPress = (disabled = false) => [{
      triggerId: 'onShortPress',
      triggerType: 'onShortPress',
      children: [{ id: 'b1', type: 'action', blockType: 'action', label: 'Set label', color: '', disabled }],
    }];

    function openMenuOn(widget: GridWidget): string[] {
      component.onTileContextMenu(widget, new MouseEvent('contextmenu'));
      fixture.detectChanges();
      return fixture.debugElement.query(By.directive(WidgetContextMenuComponent))
        .componentInstance.menuItems().map((item: { id: string }) => item.id);
    }

    it('offers Run for a widget whose saved Short Press has an action, and hands that widget on', () => {
      const widget = gridWidget({ data: { flows: shortPress() } as WidgetData });
      render([widget]);
      const runs = collect<GridWidget>(component.widgetRun);

      expect(openMenuOn(widget)).toContain('run');
      component.onContextMenuAction('run');

      expect(runs).toEqual([widget]);
    });

    it('reads flows stored as a JSON string the same way', () => {
      const widget = gridWidget({ data: { flows: JSON.stringify(shortPress()) } as unknown as WidgetData });
      render([widget]);

      expect(openMenuOn(widget)).toContain('run');
    });

    it('offers no Run when the Short Press has nothing enabled to run', () => {
      const disabledOnly = gridWidget({ data: { flows: shortPress(true) } as WidgetData });
      render([disabledOnly]);

      expect(openMenuOn(disabledOnly)).not.toContain('run');
    });

    it('offers no Run for a multi-widget selection', () => {
      const a = gridWidget({ id: 'a', data: { flows: shortPress() } as WidgetData });
      const b = gridWidget({ id: 'b', x: 1, data: { flows: shortPress() } as WidgetData });
      render([a, b], { selectedWidgetIds: new Set(['a', 'b']) });

      expect(openMenuOn(a)).not.toContain('run');
    });
  });
});
