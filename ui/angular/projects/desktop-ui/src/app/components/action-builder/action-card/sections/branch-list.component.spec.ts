import { CUSTOM_ELEMENTS_SCHEMA, provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import { ApiService } from '@shared';
import type { ActionBranch } from '@macro-deck/runtime';
import '../action-card.component';
import { ActionFlowStore } from '../../services/action-flow.store';
import { BranchListComponent } from './branch-list.component';
import { ConditionSectionComponent } from './condition-section.component';

function conditionBranch(id: string, kind: 'if' | 'elseif'): ActionBranch {
  return {
    id,
    kind,
    condition: { kind: 'compare', id: `condition-${id}`, left: id, operator: '==', right: '1' },
    children: [],
  };
}

describe('BranchListComponent removing the If', () => {
  let fixture: ComponentFixture<BranchListComponent>;
  let store: ActionFlowStore;

  beforeEach(() => {
    const api = jasmine.createSpyObj<ApiService>('ApiService', ['onNotification', 'getVariables', 'getIntegrations']);
    api.onNotification.and.callFake(() => new Subject());
    api.getVariables.and.resolveTo({ variables: [] });
    api.getIntegrations.and.resolveTo({ integrations: [] });

    TestBed.configureTestingModule({
      imports: [BranchListComponent],
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: api },
      ],
    }).overrideComponent(BranchListComponent, {
      set: { imports: [ConditionSectionComponent], schemas: [CUSTOM_ELEMENTS_SCHEMA] },
    });

    store = TestBed.inject(ActionFlowStore);
    fixture = TestBed.createComponent(BranchListComponent);
  });

  async function render(...branches: ActionBranch[]): Promise<void> {
    store.flows.set([{
      triggerId: 't',
      triggerType: 'onShortPress',
      children: [{ id: 'cond', type: 'condition', blockType: 'ifElse', label: 'If / Else', color: '#000', branches }],
    }]);
    await refresh();
  }

  async function refresh(): Promise<void> {
    fixture.componentRef.setInput('block', store.flows()[0].children[0]);
    await fixture.whenStable();
  }

  const conditionLabels = () =>
    [...fixture.nativeElement.querySelectorAll('shared-condition-section .block-section-label')]
      .map((label: HTMLElement) => label.textContent!.trim());

  const removeButton = (label: string) =>
    fixture.nativeElement.querySelector(`button[aria-label="Remove ${label} branch"]`) as HTMLButtonElement | null;

  it('offers it while an Else if can take its place', async () => {
    await render(conditionBranch('a', 'if'), conditionBranch('b', 'elseif'), { id: 'c', kind: 'else', children: [] });
    expect(conditionLabels()).toEqual(['If:', 'Else if:']);

    removeButton('If')!.click();
    await refresh();

    expect(conditionLabels()).toEqual(['If:']);
    expect(removeButton('If')).toBeNull();
    expect(removeButton('Otherwise')).not.toBeNull();
  });

  it('does not offer it without an Else if', async () => {
    await render(conditionBranch('a', 'if'));
    expect(removeButton('If')).toBeNull();

    await render(conditionBranch('a', 'if'), { id: 'c', kind: 'else', children: [] });
    expect(removeButton('If')).toBeNull();
  });
});
