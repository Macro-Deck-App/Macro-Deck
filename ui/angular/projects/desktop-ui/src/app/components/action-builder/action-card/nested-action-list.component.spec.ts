import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import { ApiService } from '@shared';
import { ActionClipboardService } from '../../../services/action-clipboard.service';
import type { ActionBlock } from '@macro-deck/runtime';
import { ActionDragService } from '../services/action-drag.service';
import { ActionFlowStore } from '../services/action-flow.store';
import { NestedActionListComponent } from './nested-action-list.component';

function fakeApiService(): ApiService {
  const apiSpy = jasmine.createSpyObj<ApiService>('ApiService', ['onNotification']);
  apiSpy.onNotification.and.callFake(() => new Subject());
  Object.defineProperty(apiSpy, 'connectionStateSignal', { value: signal('disconnected') });
  return apiSpy;
}

describe('NestedActionListComponent selection', () => {
  let fixture: ComponentFixture<NestedActionListComponent>;
  let store: ActionFlowStore;

  function makeBlock(id: string): ActionBlock {
    return { id, type: 'action', blockType: 'system.run', label: `Action ${id}`, color: '#000' };
  }

  beforeEach(async () => {
    await TestBed.configureTestingModule({
      imports: [NestedActionListComponent],
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        ActionDragService,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    }).compileComponents();

    store = TestBed.inject(ActionFlowStore);
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children: ['a', 'b'].map(makeBlock) }]);

    fixture = TestBed.createComponent(NestedActionListComponent);
    fixture.componentRef.setInput('listId', 'flow:t');
    fixture.componentRef.setInput('items', store.flows()[0].children);
    fixture.componentRef.setInput('variant', 'root');
    fixture.detectChanges();
  });

  it('clears the selection on a click into the empty space of the list', () => {
    store.toggleSelection('a');
    store.toggleSelection('b');

    (fixture.nativeElement.querySelector('.action-list') as HTMLElement).click();

    expect(store.selectedIds()).toEqual([]);
  });

  it('keeps the selection when a card is Ctrl-clicked inside the list', () => {
    store.toggleSelection('a');

    const headers = fixture.nativeElement.querySelectorAll('.action-card-header');
    (headers[1] as HTMLElement).dispatchEvent(new MouseEvent('click', { bubbles: true, ctrlKey: true, metaKey: true }));

    expect(store.selectedIds()).toEqual(['a', 'b']);
  });

  it('keeps the selection when a command is picked from a selected card\'s menu', () => {
    TestBed.inject(ActionClipboardService).clear();
    store.toggleSelection('a');
    store.toggleSelection('b');

    const header = fixture.nativeElement.querySelectorAll('.action-card-header')[1] as HTMLElement;
    header.dispatchEvent(new MouseEvent('contextmenu', { bubbles: true, clientX: 10, clientY: 10 }));
    fixture.detectChanges();
    const copy = Array.from((fixture.nativeElement as HTMLElement).querySelectorAll<HTMLButtonElement>('.menu-item'))
      .find(item => item.textContent!.trim() === 'Copy')!;
    copy.click();

    expect(TestBed.inject(ActionClipboardService).entry()!.blocks.map(b => b.id)).toEqual(['a', 'b']);
    expect(store.selectedIds()).toEqual(['a', 'b']);
  });
});
