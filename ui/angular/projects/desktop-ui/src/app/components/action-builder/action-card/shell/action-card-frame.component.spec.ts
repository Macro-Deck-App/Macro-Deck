import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import { By } from '@angular/platform-browser';

import { ApiService } from '@shared';
import type { ActionBlock, ActionBlockDefinition } from '@macro-deck/runtime';
import { ActionClipboardService } from '../../../../services/action-clipboard.service';
import { IntegrationService } from '../../../../services/integration.service';
import { TooltipDirective } from '../../../overlay/tooltip/tooltip.directive';
import { ActionFlowStore } from '../../services/action-flow.store';
import { ActionCardFrameComponent } from './action-card-frame.component';

function fakeApiService(): ApiService {
  const apiSpy = jasmine.createSpyObj<ApiService>('ApiService', ['onNotification']);
  apiSpy.onNotification.and.callFake(() => new Subject());
  Object.defineProperty(apiSpy, 'connectionStateSignal', { value: signal('disconnected') });
  return apiSpy;
}

describe('ActionCardFrameComponent enable toggle', () => {
  let fixture: ComponentFixture<ActionCardFrameComponent>;
  let store: ActionFlowStore;

  const block: ActionBlock = {
    id: 'block-1',
    type: 'action',
    blockType: 'system.run',
    label: 'Run Application',
    color: '#000',
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ActionCardFrameComponent],
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    }).compileComponents();

    store = TestBed.inject(ActionFlowStore);
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children: [{ ...block }] }]);

    fixture = TestBed.createComponent(ActionCardFrameComponent);
    fixture.componentRef.setInput('block', store.flows()[0].children[0]);
    fixture.detectChanges();
  });

  function toggleInput(): HTMLInputElement {
    return fixture.nativeElement.querySelector('.action-enable-toggle input') as HTMLInputElement;
  }

  it('shows the switch on for an enabled block', () => {
    expect(toggleInput().checked).toBeTrue();
  });

  it('switches the block off through the store', () => {
    toggleInput().click();

    expect(store.flows()[0].children[0].disabled).toBeTrue();
  });

  it('marks a disabled card and labels it in the header', () => {
    fixture.componentRef.setInput('block', { ...block, disabled: true });
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.action-card.disabled')).not.toBeNull();
    expect(fixture.nativeElement.querySelector('.action-disabled-tag')?.textContent?.trim()).toBe('Off');
    expect(toggleInput().checked).toBeFalse();
  });

  it('does not expand the card when the switch is used', () => {
    expect(store.isExpanded('block-1')).toBeFalse();

    toggleInput().click();

    expect(store.isExpanded('block-1')).toBeFalse();
  });

  it('does not expand the card on a keypress inside the header', () => {
    toggleInput().dispatchEvent(new KeyboardEvent('keydown', { key: ' ', bubbles: true }));

    expect(store.isExpanded('block-1')).toBeFalse();
  });

  it('still expands the card on a keypress on the header itself', () => {
    const header = fixture.nativeElement.querySelector('.action-card-header') as HTMLElement;
    header.dispatchEvent(new KeyboardEvent('keydown', { key: 'Enter', bubbles: true }));

    expect(store.isExpanded('block-1')).toBeTrue();
  });

  it('carries the type color without repeating it as a header dot', () => {
    expect(fixture.nativeElement.querySelector('.action-color-indicator')).toBeNull();
    expect(fixture.nativeElement.querySelector('.action-card.action-color-action')).not.toBeNull();
  });
});

describe('ActionCardFrameComponent clipboard', () => {
  let fixture: ComponentFixture<ActionCardFrameComponent>;
  let store: ActionFlowStore;
  let clipboard: ActionClipboardService;

  const block: ActionBlock = {
    id: 'block-1',
    type: 'action',
    blockType: 'system.run',
    label: 'Run Application',
    color: '#000',
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ActionCardFrameComponent],
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    }).compileComponents();

    store = TestBed.inject(ActionFlowStore);
    clipboard = TestBed.inject(ActionClipboardService);
    clipboard.clear();
    store.previewScope.set('widget');
    store.previewScopeRefId.set('widget-a');
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children: [{ ...block }] }]);

    fixture = TestBed.createComponent(ActionCardFrameComponent);
    fixture.componentRef.setInput('block', store.flows()[0].children[0]);
    fixture.detectChanges();
  });

  function header(): HTMLElement {
    return fixture.nativeElement.querySelector('.action-card-header') as HTMLElement;
  }

  function menuLabels(): string[] {
    return Array.from(document.querySelectorAll('.menu-item')).map(item => item.textContent!.trim());
  }

  function menuItem(label: string): HTMLButtonElement {
    return Array.from(document.querySelectorAll<HTMLButtonElement>('.menu-item'))
      .find(item => item.textContent!.trim() === label)!;
  }

  function openMenu(): void {
    header().dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, clientX: 10, clientY: 10 }));
    fixture.detectChanges();
  }

  it('offers the clipboard actions on right-click', () => {
    openMenu();

    expect(menuLabels()).toEqual(['Copy', 'Cut', 'Duplicate', 'Move to script…', 'Paste after', 'Delete']);
  });

  it('disables Paste while the clipboard is empty', () => {
    openMenu();

    expect(menuItem('Paste after').disabled).toBeTrue();

    clipboard.copy([block]);
    fixture.detectChanges();

    expect(menuItem('Paste after').disabled).toBeFalse();
  });

  it('copies through the menu', () => {
    openMenu();
    menuItem('Copy').click();

    expect(clipboard.entry()!.blocks.map(b => b.id)).toEqual(['block-1']);
    expect(clipboard.entry()!.isCut).toBeFalse();
  });

  it('cuts through the menu and dims the source', () => {
    openMenu();
    menuItem('Cut').click();
    fixture.detectChanges();

    expect(clipboard.entry()!.isCut).toBeTrue();
    expect(fixture.nativeElement.querySelector('.action-card.cut-source')).not.toBeNull();
  });

  it('offers the cut source a way back out of the move', () => {
    openMenu();
    menuItem('Cut').click();
    fixture.detectChanges();

    openMenu();
    menuItem('Cancel move').click();
    fixture.detectChanges();

    expect(clipboard.entry()).toBeNull();
    expect(fixture.nativeElement.querySelector('.action-card.cut-source')).toBeNull();
  });

  it('copies and cuts from the focused header', () => {
    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'c', ctrlKey: true, bubbles: true }));
    expect(clipboard.entry()!.isCut).toBeFalse();

    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'x', metaKey: true, bubbles: true }));
    expect(clipboard.entry()!.isCut).toBeTrue();
  });

  it('does not toggle the card on a clipboard shortcut', () => {
    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'c', ctrlKey: true, bubbles: true }));

    expect(store.isExpanded('block-1')).toBeFalse();
  });

  it('drops Duplicate from the header but keeps it in the right-click menu', () => {
    expect(fixture.nativeElement.querySelector('[aria-label="Duplicate action"]')).toBeNull();

    openMenu();
    expect(menuLabels()).toEqual(['Copy', 'Cut', 'Duplicate', 'Move to script…', 'Paste after', 'Delete']);
  });
});

describe('ActionCardFrameComponent selection', () => {
  let fixture: ComponentFixture<ActionCardFrameComponent>;
  let store: ActionFlowStore;
  let clipboard: ActionClipboardService;
  let platform: jasmine.Spy;

  function makeBlock(id: string): ActionBlock {
    return { id, type: 'action', blockType: 'system.run', label: `Action ${id}`, color: '#000' };
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ActionCardFrameComponent],
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    }).compileComponents();

    platform = spyOnProperty(Navigator.prototype, 'platform', 'get').and.returnValue('Win32');
    store = TestBed.inject(ActionFlowStore);
    clipboard = TestBed.inject(ActionClipboardService);
    clipboard.clear();
    store.previewScope.set('widget');
    store.previewScopeRefId.set('widget-a');
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children: ['a', 'b', 'c'].map(makeBlock) }]);

    fixture = TestBed.createComponent(ActionCardFrameComponent);
    fixture.componentRef.setInput('block', store.flows()[0].children[1]);
    fixture.detectChanges();
  });

  function header(): HTMLElement {
    return fixture.nativeElement.querySelector('.action-card-header') as HTMLElement;
  }

  function click(init: MouseEventInit = {}): void {
    header().dispatchEvent(new MouseEvent('click', { bubbles: true, ...init }));
    fixture.detectChanges();
  }

  function menuItem(label: string): HTMLButtonElement {
    return Array.from(document.querySelectorAll<HTMLButtonElement>('.menu-item'))
      .find(item => item.textContent!.trim() === label)!;
  }

  it('adds the card to the selection on Ctrl-click without expanding it', () => {
    click({ ctrlKey: true });

    expect(store.selectedIds()).toEqual(['b']);
    expect(store.isExpanded('b')).toBeFalse();
    expect(fixture.nativeElement.querySelector('.action-card.selected')).not.toBeNull();
    expect(header().textContent).toContain('Selected');
  });

  it('uses Cmd-click on macOS, where Ctrl-click is the secondary click', () => {
    platform.and.returnValue('MacIntel');

    click({ metaKey: true });
    expect(store.selectedIds()).toEqual(['b']);

    click({ ctrlKey: true });
    expect(store.selectedIds()).toEqual([]);
  });

  it('selects the range from the last toggled card on Shift-click', () => {
    store.toggleSelection('a');

    click({ shiftKey: true });

    expect(store.selectedIds()).toEqual(['a', 'b']);
    expect(store.isExpanded('b')).toBeFalse();
  });

  it('starts a Shift-click range at the card a plain click landed on', () => {
    store.anchorSelection('a');

    click({ shiftKey: true });

    expect(store.selectedIds()).toEqual(['a', 'b']);
  });

  it('sends the keyboard commands to the selection right after a Shift-click', () => {
    const other = document.createElement('button');
    document.body.appendChild(other);
    other.focus();
    store.anchorSelection('a');

    click({ shiftKey: true });
    (document.activeElement as HTMLElement).dispatchEvent(new KeyboardEvent('keydown', { key: 'Delete', bubbles: true }));

    expect(store.flows()[0].children.map(c => c.id)).toEqual(['c']);
    other.remove();
  });

  it('keeps Shift-click from starting a text selection', () => {
    const press = new PointerEvent('pointerdown', { bubbles: true, cancelable: true, shiftKey: true, button: 0 });

    header().dispatchEvent(press);

    expect(press.defaultPrevented).toBeTrue();
  });

  it('clears the selection on a plain click and expands as before', () => {
    store.toggleSelection('a');
    store.toggleSelection('c');

    click();

    expect(store.selectedIds()).toEqual([]);
    expect(store.isExpanded('b')).toBeTrue();
  });

  it('copies every selected action through the menu of a selected card', () => {
    store.toggleSelection('c');
    store.toggleSelection('b');

    header().dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, clientX: 10, clientY: 10 }));
    fixture.detectChanges();
    menuItem('Copy').click();

    expect(clipboard.entry()!.blocks.map(b => b.id)).toEqual(['b', 'c']);
  });

  it('acts on the card alone when it is right-clicked outside the selection', () => {
    store.toggleSelection('a');
    store.toggleSelection('c');

    header().dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, clientX: 10, clientY: 10 }));
    fixture.detectChanges();
    menuItem('Delete').click();

    expect(store.flows()[0].children.map(c => c.id)).toEqual(['a', 'c']);
    expect(store.selectedIds()).toEqual([]);
  });

  it('cuts and deletes the whole selection from the keyboard', () => {
    store.toggleSelection('a');
    store.toggleSelection('b');

    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'x', ctrlKey: true, bubbles: true }));
    expect(clipboard.entry()!.origin!.blockIds).toEqual(['a', 'b']);

    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'Delete', bubbles: true }));
    expect(store.flows()[0].children.map(c => c.id)).toEqual(['c']);
  });

  it('selects every card of the list with Ctrl/Cmd+A', () => {
    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'a', metaKey: true, bubbles: true }));

    expect(store.selectedIds()).toEqual(['a', 'b', 'c']);
  });

  it('deletes only its own card from the trash button, whatever is selected', () => {
    store.toggleSelection('a');
    store.toggleSelection('b');

    (fixture.nativeElement.querySelector('[aria-label="Delete action"]') as HTMLButtonElement).click();

    expect(store.flows()[0].children.map(c => c.id)).toEqual(['a', 'c']);
  });

  it('takes Escape to clear a selection, and lets it through when nothing is selected', () => {
    const outer = jasmine.createSpy('outer');
    fixture.nativeElement.addEventListener('keydown', outer);
    store.toggleSelection('b');

    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(store.selectedIds()).toEqual([]);
    expect(outer).not.toHaveBeenCalled();

    header().dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    expect(outer).toHaveBeenCalledTimes(1);
  });

  it('opens Move to script for the whole selection from the menu of a selected card', () => {
    store.availableBlocks.set([{
      blockType: 'action', type: 'action', label: 'Run Script', color: '#000', category: 'Scripts',
      integrationId: 'app.macro-deck.scripts', actionId: 'run-script', role: 'run-script',
    } as ActionBlockDefinition]);
    store.toggleSelection('a');
    store.toggleSelection('b');

    header().dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, clientX: 10, clientY: 10 }));
    fixture.detectChanges();
    menuItem('Move to script…').click();

    expect(store.moveToScriptRequest()).toEqual({ blockIds: ['a', 'b'] });
  });

  it('greys out Move to script where Run Script is not available', () => {
    header().dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, clientX: 10, clientY: 10 }));
    fixture.detectChanges();

    expect(menuItem('Move to script…').disabled).toBeTrue();
  });
});

describe('ActionCardFrameComponent comment', () => {
  let fixture: ComponentFixture<ActionCardFrameComponent>;
  let store: ActionFlowStore;

  const block: ActionBlock = {
    id: 'block-1',
    type: 'action',
    blockType: 'system.run',
    label: 'Run Application',
    color: '#000',
  };

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [ActionCardFrameComponent],
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    }).compileComponents();

    store = TestBed.inject(ActionFlowStore);
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children: [{ ...block }] }]);

    fixture = TestBed.createComponent(ActionCardFrameComponent);
    fixture.componentRef.setInput('block', store.flows()[0].children[0]);
    fixture.detectChanges();
  });

  function commentButton(): HTMLButtonElement {
    return fixture.nativeElement.querySelector('.action-comment-button') as HTMLButtonElement;
  }

  function popoverTextarea(): HTMLTextAreaElement | null {
    return fixture.nativeElement.querySelector('shared-overlay-panel textarea');
  }

  async function openPopover(): Promise<void> {
    commentButton().click();
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  it('opens the popover seeded with the block current comment', async () => {
    fixture.componentRef.setInput('block', { ...block, comment: 'Existing note' });
    fixture.detectChanges();

    await openPopover();

    expect(popoverTextarea()?.value).toBe('Existing note');
  });

  it('writes typed text through to the store live, with no Save button', async () => {
    await openPopover();

    const textarea = popoverTextarea()!;
    textarea.value = 'A helpful note';
    textarea.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    expect(store.flows()[0].children[0].comment).toBe('A helpful note');
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('button')) as HTMLButtonElement[];
    expect(buttons.some(b => /save/i.test(b.textContent ?? ''))).toBeFalse();
  });

  it('shows .has-comment only when a comment exists', () => {
    expect(commentButton().classList.contains('has-comment')).toBeFalse();

    fixture.componentRef.setInput('block', { ...block, comment: 'A note' });
    fixture.detectChanges();

    expect(commentButton().classList.contains('has-comment')).toBeTrue();
  });

  it('does not expand or collapse the card when clicked', () => {
    expect(store.isExpanded('block-1')).toBeFalse();

    commentButton().click();
    fixture.detectChanges();

    expect(store.isExpanded('block-1')).toBeFalse();
  });

  it('closes on Escape and returns focus to the button', async () => {
    await openPopover();

    document.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    fixture.detectChanges();
    await fixture.whenStable();

    expect(popoverTextarea()).toBeNull();
    expect(document.activeElement).toBe(commentButton());
  });

  it('labels the button "Add comment" without a comment and with the text when one exists', () => {
    expect(commentButton().getAttribute('aria-label')).toBe('Add comment');

    fixture.componentRef.setInput('block', { ...block, comment: 'Retry on failure' });
    fixture.detectChanges();

    expect(commentButton().getAttribute('aria-label')).toBe('Edit comment: Retry on failure');
  });
});

describe('ActionCardFrameComponent source icon', () => {
  const installed = [
    { id: 'obs', name: 'OBS Studio', hasIcon: true, iconVersion: 'v7' },
    { id: 'app.macro-deck.widget', name: 'Widget', hasIcon: false, iconVersion: null },
  ];
  const systemNames = new Map([['app.macro-deck.deck', 'Deck']]);

  function render(block: ActionBlock, definitions: ActionBlockDefinition[] = []): ComponentFixture<ActionCardFrameComponent> {
    const api = fakeApiService() as jasmine.SpyObj<ApiService>;
    Object.defineProperty(api, 'getIntegrationIconUrl', {
      value: (id: string, version?: string | null) => `/api/integrations/${id}/icon?v=${version}`,
    });
    TestBed.configureTestingModule({
      imports: [ActionCardFrameComponent],
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: api },
        {
          provide: IntegrationService,
          useValue: {
            integrations: signal(installed),
            displayName: (id: string) => installed.find(i => i.id === id)?.name ?? systemNames.get(id) ?? id,
          },
        },
      ],
    });
    const store = TestBed.inject(ActionFlowStore);
    store.availableBlocks.set(definitions);
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children: [block] }]);
    const fixture = TestBed.createComponent(ActionCardFrameComponent);
    fixture.componentRef.setInput('block', block);
    fixture.detectChanges();
    return fixture;
  }

  function header(fixture: ComponentFixture<ActionCardFrameComponent>): HTMLElement {
    return fixture.nativeElement.querySelector('.action-card-header') as HTMLElement;
  }

  function sourceName(fixture: ComponentFixture<ActionCardFrameComponent>): string | null {
    const source = fixture.debugElement.query(By.css('.action-source'));
    return source ? source.injector.get(TooltipDirective).sharedTooltip : null;
  }

  function action(integrationId: string): ActionBlock {
    return {
      id: `block-${integrationId}`,
      type: 'action',
      blockType: `${integrationId}.set-volume`,
      label: 'Set Volume',
      color: '#000',
      integrationId,
      actionId: 'set-volume',
      parameters: [{ name: 'volume', type: 'number', label: 'Volume', value: 50 }],
    };
  }

  it('leads the header with the integration icon, before the enable switch', () => {
    const fixture = render(action('obs'));

    const first = header(fixture).firstElementChild as HTMLElement;
    expect(first.classList).toContain('action-source');
    expect(first.querySelector('img')?.getAttribute('src')).toBe('/api/integrations/obs/icon?v=v7');
    expect(header(fixture).querySelector('.action-source + shared-toggle-switch')).not.toBeNull();
  });

  it('names the providing integration on hover and in the header accessible name', () => {
    const fixture = render(action('obs'), [{
      blockType: 'obs.set-volume', type: 'action', label: 'Set Volume', color: '#000',
      category: 'OBS Studio', categoryId: 'obs', integrationId: 'obs', actionId: 'set-volume',
    }]);

    expect(sourceName(fixture)).toBe('OBS Studio');
    expect(fixture.nativeElement.querySelector('.action-source').getAttribute('aria-label')).toBe('OBS Studio');
  });

  it('falls back to the glyph the action picker shows when the integration has no icon', () => {
    const widget = render(action('app.macro-deck.widget'));
    expect(widget.nativeElement.querySelector('.action-source img')).toBeNull();
    expect(widget.nativeElement.querySelector('.action-source .icon-action-button-type')).not.toBeNull();
    expect(sourceName(widget)).toBe('Widget');
  });

  it('names a system integration and shows its glyph', () => {
    const deck = render(action('app.macro-deck.deck'));

    expect(deck.nativeElement.querySelector('.action-source .icon-grid')).not.toBeNull();
    expect(sourceName(deck)).toBe('Deck');
  });

  it('shows a generic glyph and the id for an integration that is not installed', () => {
    const fixture = render(action('com.example.gone'));

    expect(fixture.nativeElement.querySelector('.action-source .icon-puzzle')).not.toBeNull();
    expect(sourceName(fixture)).toBe('com.example.gone');
  });

  it('marks logic blocks as Logic', () => {
    const fixture = render({ id: 'wait-1', type: 'delay', blockType: 'wait', label: 'Wait', color: '#000' });

    expect(fixture.nativeElement.querySelector('.action-source .icon-code')).not.toBeNull();
    expect(sourceName(fixture)).toBe('Logic');
  });

  it('keeps the icon when the card is expanded', () => {
    const fixture = render(action('obs'));
    expect(header(fixture).querySelector('.action-source img')).not.toBeNull();

    header(fixture).click();
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('.action-card.collapsed')).toBeNull();
    expect(header(fixture).querySelector('.action-source img')).not.toBeNull();
  });
});
