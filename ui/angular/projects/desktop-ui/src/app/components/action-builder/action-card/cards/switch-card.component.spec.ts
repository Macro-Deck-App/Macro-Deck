import { CUSTOM_ELEMENTS_SCHEMA, provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { Subject } from 'rxjs';

import { ApiService } from '@shared';
// Loaded first, as the app does: the cards import each other in a cycle that only resolves from here.
import '../action-card.component';
import type { ActionBlock, ParameterValue, Variable } from '@macro-deck/runtime';
import { ConditionOperandInputComponent } from '../../../condition-builder/condition-operand-input/condition-operand-input.component';
import { ComboboxComponent } from '../../../forms/combobox/combobox.component';
import { VariableTextInputComponent } from '../../../forms/variable-text-input/variable-text-input.component';
import { VariablePickerComponent } from '../../../variable-picker/variable-picker.component';
import { ActionFlowStore } from '../../services/action-flow.store';
import { SwitchCardComponent } from './switch-card.component';

function variable(overrides: Partial<Variable>): Variable {
  return {
    id: 'id',
    name: 'name',
    scope: 'global',
    type: 'text',
    classification: 'user',
    value: '',
    ...overrides,
  };
}

function switchBlock(subject: ParameterValue, caseValue: ParameterValue): ActionBlock {
  return {
    id: 'sw',
    type: 'switch',
    blockType: 'switch',
    label: 'Switch',
    color: '#000',
    subject,
    branches: [{ id: 'c1', kind: 'case', value: caseValue, children: [] }],
  } as ActionBlock;
}

describe('SwitchCardComponent case values (issue #2047)', () => {
  let fixture: ComponentFixture<SwitchCardComponent>;
  let apiSpy: jasmine.SpyObj<ApiService>;
  let updateCaseValue: jasmine.Spy;

  const windowState = variable({
    id: 'var-window-state',
    name: 'system_focused_app_window_state',
    valueOptions: [{ value: 'maximized', label: 'Maximised' }, { value: 'minimized', label: 'Minimised' }],
  });
  const focusedApp = variable({ id: 'var-focused-app', name: 'system_focused_app', hasDynamicValueOptions: true });
  const plainText = variable({ id: 'var-title', name: 'title' });

  beforeEach(async () => {
    apiSpy = jasmine.createSpyObj<ApiService>('ApiService', [
      'getVariables',
      'getIntegrations',
      'onNotification',
      'getActionParameterOptions',
    ]);
    apiSpy.getVariables.and.resolveTo({ variables: [] });
    apiSpy.getIntegrations.and.resolveTo({ integrations: [] });
    apiSpy.onNotification.and.callFake(() => new Subject());
    apiSpy.getActionParameterOptions.and.resolveTo({ options: [], allowsCustomValue: true });
    updateCaseValue = jasmine.createSpy('updateCaseValue');

    await TestBed.configureTestingModule({
      imports: [SwitchCardComponent],
      providers: [
        provideZonelessChangeDetection(),
        { provide: ApiService, useValue: apiSpy },
        {
          provide: ActionFlowStore,
          useValue: {
            pickerVariables: signal([windowState, focusedApp, plainText]),
            previewScope: signal('global'),
            updateCaseValue,
          },
        },
      ],
    })
      .overrideComponent(SwitchCardComponent, {
        set: {
          imports: [VariablePickerComponent, VariableTextInputComponent, ConditionOperandInputComponent],
          schemas: [CUSTOM_ELEMENTS_SCHEMA],
        },
      })
      .compileComponents();

    fixture = TestBed.createComponent(SwitchCardComponent);
  });

  async function render(block: ActionBlock): Promise<void> {
    fixture.componentRef.setInput('block', block);
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function caseSection() {
    return fixture.debugElement.queryAll(By.css('.switch-operand'))[1];
  }

  it('offers the subject variable\'s fixed values as a closed list for a case value', async () => {
    await render(switchBlock({ $var: 'system_focused_app_window_state' }, 'maximized'));

    const combobox = caseSection().query(By.directive(ComboboxComponent));
    expect(combobox).not.toBeNull();
    const instance = combobox!.componentInstance as ComboboxComponent;
    expect(instance.pickOnly).toBeTrue();
    expect(instance.options).toEqual([
      { value: 'maximized', label: 'Maximised' },
      { value: 'minimized', label: 'Minimised' },
    ]);
    expect(caseSection().query(By.directive(VariableTextInputComponent))).toBeNull();
    expect(caseSection().query(By.directive(VariablePickerComponent)))
      .withContext('a reference can still be picked for the case value').not.toBeNull();

    instance.pick({ value: 'minimized', label: 'Minimised' });
    expect(updateCaseValue).toHaveBeenCalledWith('sw', 'c1', 'minimized');
  });

  it('requests the subject variable\'s dynamic suggestions for a typed subject reference', async () => {
    await render(switchBlock('{{ vars.system_focused_app }}', ''));

    const combobox = caseSection().query(By.directive(ComboboxComponent))!.componentInstance as ComboboxComponent;
    expect(combobox.pickOnly).toBeFalse();
    combobox.open();
    await fixture.whenStable();

    expect(apiSpy.getActionParameterOptions.calls.mostRecent().args[0].variableId).toBe('var-focused-app');
  });

  it('keeps free text when the subject has no suggestions or the case value is a reference', async () => {
    const cases: { name: string; block: ActionBlock }[] = [
      { name: 'subject without suggestions', block: switchBlock({ $var: 'title' }, 'song') },
      { name: 'literal subject', block: switchBlock('maximized', 'maximized') },
      { name: 'case value is a reference', block: switchBlock({ $var: 'system_focused_app' }, { $var: 'title' }) },
    ];

    for (const { name, block } of cases) {
      await render(block);
      expect(caseSection().query(By.directive(ComboboxComponent))).withContext(name).toBeNull();
      expect(caseSection().query(By.directive(VariableTextInputComponent))).withContext(name).not.toBeNull();
    }
  });
});
