import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import { ActionBlock, Script } from '@macro-deck/runtime';
import { ApiService } from '@shared';
import { provideLocalizationTesting } from '../../../../testing/localization-test-support';
import { ScriptService } from '../../../services/script.service';
import { ActionFlowStore } from '../services/action-flow.store';
import { MoveToScriptDialogComponent } from './move-to-script-dialog.component';

describe('MoveToScriptDialogComponent', () => {
  let fixture: ComponentFixture<MoveToScriptDialogComponent>;
  let store: ActionFlowStore;
  let move: jasmine.Spy;
  let loadScripts: jasmine.Spy;
  const scripts = signal<Script[]>([]);

  function script(id: string, name: string): Script {
    return { id, name, description: '', flows: [], inputs: [], runsOnWidget: false } as unknown as Script;
  }

  function block(id: string, overrides: Partial<ActionBlock> = {}): ActionBlock {
    return { id, type: 'action', blockType: 'action', label: id, color: '#000', ...overrides };
  }

  function element(): HTMLElement {
    return fixture.nativeElement as HTMLElement;
  }

  function optionNames(): string[] {
    return Array.from(element().querySelectorAll('.script-option-name')).map(n => n.textContent!.trim());
  }

  async function type(text: string): Promise<void> {
    const input = element().querySelector('input') as HTMLInputElement;
    input.value = text;
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();
  }

  function submitButton(): HTMLButtonElement {
    return element().querySelector('button[type="submit"]') as HTMLButtonElement;
  }

  beforeEach(async () => {
    scripts.set([]);
    loadScripts = jasmine.createSpy('loadScripts').and.callFake(async () => {
      scripts.set([script('s1', 'Go live'), script('s2', 'Stream start'), script('s3', 'Mute mic')]);
    });

    await TestBed.configureTestingModule({
      imports: [MoveToScriptDialogComponent],
      providers: [
        provideZonelessChangeDetection(),
        ...provideLocalizationTesting(),
        ActionFlowStore,
        {
          provide: ApiService,
          useValue: { onNotification: () => new Subject(), connectionStateSignal: signal('disconnected') },
        },
        { provide: ScriptService, useValue: { scripts, isLoading: signal(false), loadScripts } },
      ],
    }).compileComponents();

    store = TestBed.inject(ActionFlowStore);
    store.flowOwner.set({ kind: 'script', scriptId: 's3' });
    store.flows.set([{ triggerId: 'onRun', triggerType: 'onRun', children: [block('a'), block('b')] }]);
    move = spyOn(store, 'moveBlocksToScript').and.resolveTo(true);

    fixture = TestBed.createComponent(MoveToScriptDialogComponent);
    fixture.componentRef.setInput('blockIds', ['a', 'b']);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  });

  it('loads the scripts when it opens and leaves out the script being edited', () => {
    expect(loadScripts).toHaveBeenCalled();
    expect(optionNames()).toEqual(['Go live', 'Stream start']);
  });

  it('narrows the list to similar names while a name is typed and flags the same name', async () => {
    await type('stream start');

    expect(optionNames()).toEqual(['Stream start']);
    expect(element().querySelector('.script-option-badge')).not.toBeNull();
  });

  it('creates a new script with the typed name', async () => {
    await type('  Lights ');
    submitButton().click();
    await fixture.whenStable();

    expect(move).toHaveBeenCalledOnceWith(['a', 'b'], { name: 'Lights' });
  });

  it('moves into the existing script the user picked', async () => {
    (element().querySelectorAll('.script-option')[0] as HTMLButtonElement).click();
    fixture.detectChanges();
    submitButton().click();
    await fixture.whenStable();

    expect(move).toHaveBeenCalledOnceWith(['a', 'b'], { scriptId: 's1' });
  });

  it('cannot be submitted before a name is typed or a script is picked', () => {
    expect(submitButton().disabled).toBeTrue();
  });

  it('shows no warning for actions that keep working in a script', () => {
    expect(element().querySelector('.move-warning')).toBeNull();
  });

  it('warns when widget actions go into a script that does not run on a widget', () => {
    store.scriptRunsOnWidget.set(true);
    scripts.set([{ ...script('s1', 'Go live'), runsOnWidget: true } as Script, script('s2', 'Stream start')]);
    fixture.detectChanges();
    const options = () => element().querySelectorAll('.script-option') as NodeListOf<HTMLButtonElement>;

    options()[0].click();
    fixture.detectChanges();
    expect(element().querySelector('.move-warning')).withContext('script runs on a widget').toBeNull();

    options()[1].click();
    fixture.detectChanges();
    expect(element().querySelector('.move-warning')).withContext('script does not run on a widget').not.toBeNull();
    expect(submitButton().disabled).toBeFalse();
  });
});
