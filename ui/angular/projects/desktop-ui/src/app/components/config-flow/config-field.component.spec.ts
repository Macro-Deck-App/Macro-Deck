import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import { ActionParameterDef, ActionParameterType } from '@macro-deck/runtime';
import { ConfigFieldComponent } from './config-field.component';
import { WidgetTargetPickerComponent } from '../forms/widget-target-picker/widget-target-picker.component';
import { HotkeyRecorderComponent } from '../forms/hotkey-recorder/hotkey-recorder.component';
import { KeyboardComboEditorComponent } from '../forms/keyboard-combo-editor/keyboard-combo-editor.component';
import { KeyboardSequenceEditorComponent } from '../forms/keyboard-sequence-editor/keyboard-sequence-editor.component';
import { FilePathInputComponent } from '../forms/file-path-input/file-path-input.component';
import { KeyValueEditorComponent } from '../forms/keyvalue-editor/keyvalue-editor.component';
import { ActionOptionsService } from '../../services/action-options.service';
import { provideLocalizationTesting } from '../../../testing/localization-test-support';

function field(type: ActionParameterType, overrides: Partial<ActionParameterDef> = {}): ActionParameterDef {
  return { name: 'field', label: 'Field', type, required: false, ...overrides } as ActionParameterDef;
}

describe('ConfigFieldComponent', () => {
  let fixture: ComponentFixture<ConfigFieldComponent>;
  let component: ConfigFieldComponent;
  let optionsRequests: Record<string, unknown>[];

  beforeEach(() => {
    optionsRequests = [];
    TestBed.configureTestingModule({
      imports: [ConfigFieldComponent],
      providers: [
        provideZonelessChangeDetection(),
        ...provideLocalizationTesting(),
        {
          provide: ActionOptionsService,
          useValue: {
            getOptions: (request: unknown) => {
              optionsRequests.push(request as Record<string, unknown>);
              return Promise.resolve({ options: [{ value: 'w1', label: 'Button (Default / Home)' }] });
            },
          },
        },
      ],
    });
    fixture = TestBed.createComponent(ConfigFieldComponent);
    component = fixture.componentInstance;
  });

  it('submits the structured combo a keyboard combo field records, not display text', () => {
    component.field = field(ActionParameterType.KeyboardCombo);
    const emitted: unknown[] = [];
    component.valueChange.subscribe(v => emitted.push(v));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('input.cf-input')).toBeNull();
    fixture.debugElement.query(By.directive(KeyboardComboEditorComponent))
      .componentInstance.valueChange.emit({ modifiers: [], key: '+' });

    expect(emitted).toEqual([{ modifiers: [], key: '+' }]);
  });

  it('pre-fills the combo editor with a stored combo', () => {
    component.field = field(ActionParameterType.KeyboardCombo);
    component.value = { modifiers: ['ctrl'], key: 'a' };
    fixture.detectChanges();

    expect(fixture.debugElement.query(By.directive(KeyboardComboEditorComponent)).componentInstance.value)
      .toEqual({ modifiers: ['ctrl'], key: 'a' });
  });

  it('renders the hotkey recorder and keyboard sequence editor for their field types', () => {
    component.field = field(ActionParameterType.Hotkey);
    fixture.detectChanges();
    expect(fixture.debugElement.query(By.directive(HotkeyRecorderComponent))).toBeTruthy();

    const sequenceFixture = TestBed.createComponent(ConfigFieldComponent);
    sequenceFixture.componentInstance.field = field(ActionParameterType.KeyboardSequence);
    sequenceFixture.detectChanges();
    expect(sequenceFixture.debugElement.query(By.directive(KeyboardSequenceEditorComponent))).toBeTruthy();
  });

  for (const [type, value] of [
    [ActionParameterType.Hotkey, '+'],
    [ActionParameterType.Hotkey, {}],
    [ActionParameterType.KeyboardCombo, '+'],
    [ActionParameterType.KeyboardSequence, '+'],
    [ActionParameterType.KeyboardSequence, { steps: {} }],
  ] as const) {
    it(`starts the ${type} editor empty for a value of the wrong shape (${JSON.stringify(value)})`, () => {
      component.field = field(type);
      component.value = value;
      expect(() => fixture.detectChanges()).not.toThrow();
      expect(fixture.nativeElement.querySelector('input.cf-input')).toBeNull();
    });
  }

  it('renders a text input for string fields', () => {
    component.field = field(ActionParameterType.String);
    fixture.detectChanges();
    const input = fixture.nativeElement.querySelector('input.cf-input');
    expect(input).toBeTruthy();
    expect(input.type).toBe('text');
  });

  it('renders a url input for url fields', () => {
    component.field = field(ActionParameterType.Url);
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('input.cf-input').type).toBe('url');
  });

  it('renders a masked secret input with a reveal toggle', () => {
    component.field = field(ActionParameterType.Password);
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('input.cf-secret-input');
    expect(input.type).toBe('password');

    const reveal = fixture.nativeElement.querySelector('.cf-reveal button');
    reveal.click();
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('input.cf-secret-input').type).toBe('text');
  });

  it('renders a select dropdown for choice fields', () => {
    component.field = field(ActionParameterType.Choice, {
      options: [{ value: 'a', label: 'A' }],
    });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('shared-select')).toBeTruthy();
    expect(fixture.nativeElement.querySelector('shared-combobox')).toBeFalsy();
  });

  it('lets the user type into a searchable choice field to filter by label and submits only the picked option', () => {
    component.field = field(ActionParameterType.Choice, {
      searchable: true,
      options: [{ value: 'id-1', label: 'Push-ups' }, { value: 'id-2', label: 'Squats' }],
    });
    const emitted: unknown[] = [];
    component.valueChange.subscribe(v => emitted.push(v));
    fixture.detectChanges();

    const input = fixture.nativeElement.querySelector('shared-combobox input.cb-input') as HTMLInputElement;
    input.dispatchEvent(new Event('focus'));
    input.value = 'squ';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();

    const visible = Array.from(document.querySelectorAll<HTMLButtonElement>('.cb-option'));
    expect(visible.map(o => o.textContent?.trim())).toEqual(['Squats']);
    expect(emitted).toEqual([]);

    visible[0].click();
    fixture.detectChanges();

    expect(emitted).toEqual(['id-2']);
  });

  it('renders a shared checkbox for boolean fields', () => {
    component.field = field(ActionParameterType.Boolean, { description: 'Enable it' });
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('shared-checkbox')).toBeTruthy();
  });

  it('renders a shared-multi-select for MultiSelect fields and submits an array', () => {
    component.field = field(ActionParameterType.MultiSelect, {
      options: [{ value: 'a', label: 'A' }, { value: 'b', label: 'B' }],
    });
    component.value = ['a'];
    fixture.detectChanges();

    const multiSelect = fixture.nativeElement.querySelector('shared-multi-select');
    expect(multiSelect).toBeTruthy();

    const emitted: unknown[] = [];
    component.valueChange.subscribe(v => emitted.push(v));
    component.emit(['a', 'b']);
    expect(emitted).toEqual([['a', 'b']]);
  });

  it('parses number input and emits null for empty or invalid values', () => {
    component.field = field(ActionParameterType.Number);
    fixture.detectChanges();

    const emitted: unknown[] = [];
    component.valueChange.subscribe(v => emitted.push(v));

    component.emitNumber('42');
    component.emitNumber('');
    component.emitNumber('abc');

    expect(emitted).toEqual([42, null, null]);
  });

  it('shows the error message when set', () => {
    component.field = field(ActionParameterType.String);
    component.error = 'Required';
    fixture.detectChanges();
    expect(fixture.nativeElement.querySelector('.cf-error').textContent).toContain('Required');
  });

  it('renders macro decks own widget picker for widget-target fields', () => {
    component.field = field(ActionParameterType.WidgetTarget, {
      optionsSourceId: 'macrodeck.widgets',
    });
    fixture.detectChanges();

    // The component instance, not markup: the requirement is that it reuses the existing picker rather
    // than growing a second one.
    expect(fixture.debugElement.query(By.directive(WidgetTargetPickerComponent))).toBeTruthy();
    expect(fixture.nativeElement.querySelector('input.cf-input')).toBeNull();
  });

  it('never offers "this widget" inside a config flow', () => {
    component.field = field(ActionParameterType.WidgetTarget, {
      optionsSourceId: 'macrodeck.widgets',
      allowSelf: false,
    });
    component.value = '$self';
    fixture.detectChanges();

    const picker = fixture.debugElement.query(By.directive(WidgetTargetPickerComponent))
      .componentInstance as WidgetTargetPickerComponent;

    expect(picker.hasOwnerWidget).toBeFalse();
    // hasOwnerWidget is false by default, so on its own it proves nothing; this is the real assertion.
    expect(picker.pickerValue).toBe('');
  });

  it('asks the host for widget options by source id, carrying any type restriction', async () => {
    component.field = field(ActionParameterType.WidgetTarget, {
      optionsSourceId: 'macrodeck.widgets',
      widgetTypes: ['ActionButton'],
    });
    fixture.detectChanges();

    await component.loadSourceOptions();

    expect(optionsRequests.length).toBe(1);
    expect(optionsRequests[0]['optionsSourceId']).toBe('macrodeck.widgets');
    expect(optionsRequests[0]['widgetTypes']).toEqual(['ActionButton']);
    expect(component.sourceOptions()).toEqual([{ value: 'w1', label: 'Button (Default / Home)' }]);
  });

  it('emits the picked widget id', () => {
    component.field = field(ActionParameterType.WidgetTarget, { optionsSourceId: 'macrodeck.widgets' });
    fixture.detectChanges();

    let emitted: unknown;
    component.valueChange.subscribe(v => (emitted = v));

    const picker = fixture.debugElement.query(By.directive(WidgetTargetPickerComponent))
      .componentInstance as WidgetTargetPickerComponent;
    picker.valueChange.emit('w1');

    expect(emitted).toBe('w1');
  });

  describe('an autocomplete field', () => {
    function comboboxInput(): HTMLInputElement {
      return fixture.nativeElement.querySelector('shared-combobox input.cb-input') as HTMLInputElement;
    }

    function suggestions(): HTMLButtonElement[] {
      return Array.from(document.querySelectorAll<HTMLButtonElement>('.cb-option'));
    }

    function typeInto(input: HTMLInputElement, text: string): void {
      input.dispatchEvent(new Event('focus'));
      input.value = text;
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
    }

    async function settle(): Promise<void> {
      await fixture.whenStable();
      fixture.detectChanges();
    }

    it('suggests what the options source returns when opened', async () => {
      component.field = field(ActionParameterType.Autocomplete, { optionsSourceId: 'system.processes' });
      fixture.detectChanges();

      expect(fixture.nativeElement.querySelector('input.cf-input')).toBeNull();
      comboboxInput().dispatchEvent(new Event('focus'));
      await settle();

      expect(optionsRequests.length).toBe(1);
      expect(optionsRequests[0]['optionsSourceId']).toBe('system.processes');
      expect(optionsRequests[0]['parameterName']).toBe('field');
      expect(suggestions().map(o => o.textContent?.trim())).toEqual(['Button (Default / Home)']);
    });

    it('submits the suggestion the user picks', async () => {
      component.field = field(ActionParameterType.Autocomplete, { optionsSourceId: 'system.processes' });
      const emitted: unknown[] = [];
      component.valueChange.subscribe(v => emitted.push(v));
      fixture.detectChanges();

      comboboxInput().dispatchEvent(new Event('focus'));
      await settle();
      suggestions()[0].click();

      expect(emitted).toEqual(['w1']);
    });

    it('submits a typed value that is not one of the suggestions', async () => {
      component.field = field(ActionParameterType.Autocomplete, { optionsSourceId: 'system.processes' });
      const emitted: unknown[] = [];
      component.valueChange.subscribe(v => emitted.push(v));
      fixture.detectChanges();

      typeInto(comboboxInput(), 'my-game.exe');

      expect(emitted[emitted.length - 1]).toBe('my-game.exe');
    });

    it('shows no suggestions instead of failing when the options source errors', async () => {
      const service = TestBed.inject(ActionOptionsService);
      spyOn(service, 'getOptions').and.returnValue(Promise.reject(new Error('offline')));
      component.field = field(ActionParameterType.Autocomplete, { optionsSourceId: 'system.processes' });
      fixture.detectChanges();

      comboboxInput().dispatchEvent(new Event('focus'));
      await settle();

      expect(suggestions().length).toBe(0);
      expect(component.sourceOptionsLoading()).toBeFalse();
    });

    it('filters its own options without asking the host when it has no options source', async () => {
      component.field = field(ActionParameterType.Autocomplete, {
        options: [{ value: 'obs64.exe', label: 'obs64.exe' }, { value: 'spotify.exe', label: 'spotify.exe' }],
      });
      fixture.detectChanges();

      typeInto(comboboxInput(), 'spot');
      await settle();

      expect(suggestions().map(o => o.textContent?.trim())).toEqual(['spotify.exe']);
      expect(optionsRequests).toEqual([]);
    });
  });

  describe('a list of folders', () => {
    function folderList(value: unknown): unknown[] {
      component.field = field(ActionParameterType.Array, {
        itemTemplate: field(ActionParameterType.Folder, { name: 'folder', label: 'Library folder' }),
      });
      component.value = value;
      const emitted: unknown[] = [];
      component.valueChange.subscribe(v => emitted.push(v));
      fixture.detectChanges();
      return emitted;
    }

    it('shows one folder control with its own browse dialog per entry', () => {
      folderList(['C:\\Games', 'D:\\Library']);

      expect(fixture.nativeElement.querySelectorAll('shared-file-path-input').length).toBe(2);
      expect(fixture.nativeElement.querySelector('input.cf-input')).toBeNull();
    });

    it('adds an empty entry to the end without touching the others', () => {
      const emitted = folderList(['C:\\Games']);

      const add = fixture.nativeElement.querySelector('.cf-list > shared-button button') as HTMLButtonElement;
      add.click();

      expect(emitted).toEqual([['C:\\Games', '']]);
    });

    it('removes only the entry whose remove button was pressed', () => {
      const emitted = folderList(['C:\\Games', 'D:\\Library']);

      const remove = fixture.nativeElement.querySelector('.cf-list-item > shared-button button') as HTMLButtonElement;
      remove.click();

      expect(emitted).toEqual([['D:\\Library']]);
    });

    it('submits the whole list when a path is picked or typed', () => {
      const emitted = folderList(['C:\\Games', 'D:\\Library']);

      const inputs = fixture.debugElement.queryAll(By.css('shared-file-path-input'));
      inputs[1].componentInstance.valueChange.emit('E:\\Other');

      expect(emitted).toEqual([['C:\\Games', 'E:\\Other']]);
    });

    it('treats a missing value as an empty list', () => {
      folderList(undefined);

      expect(fixture.nativeElement.querySelectorAll('shared-file-path-input').length).toBe(0);
    });
  });

  it('gives a single folder field the folder dialog instead of a plain text box', () => {
    component.field = field(ActionParameterType.Folder);
    component.value = 'C:\\Games';
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('shared-file-path-input')).not.toBeNull();
  });

  it('gives a file field the file dialog limited to its extensions', () => {
    component.field = field(ActionParameterType.File, { fileExtensions: ['exe'] });
    component.value = 'C:\\Tools\\AutoHotkey64.exe';
    fixture.detectChanges();

    const picker = fixture.debugElement.query(By.directive(FilePathInputComponent)).componentInstance as FilePathInputComponent;
    expect(picker.kind).toBe('file');
    expect(picker.extensions).toEqual(['exe']);
  });

  it('renders a key/value field as the key/value editor and submits a string map', () => {
    component.field = field(ActionParameterType.KeyValue);
    const emitted: unknown[] = [];
    component.valueChange.subscribe(v => emitted.push(v));
    fixture.detectChanges();

    expect(fixture.nativeElement.querySelector('input.cf-input')).toBeNull();
    const editor = fixture.debugElement.query(By.directive(KeyValueEditorComponent))
      .componentInstance as KeyValueEditorComponent;
    editor.addRow();
    editor.updateRow(0, 'Open bugs', 'type = Bug');

    expect(emitted).toEqual([{ 'Open bugs': 'type = Bug' }]);
  });

  for (const stored of [{ 'Open bugs': 'type = Bug' }, '{"Open bugs":"type = Bug"}']) {
    it(`pre-fills the key/value editor from a stored ${typeof stored === 'string' ? 'JSON text' : 'map'}`, () => {
      component.field = field(ActionParameterType.KeyValue);
      component.value = stored;
      fixture.detectChanges();

      const editor = fixture.debugElement.query(By.directive(KeyValueEditorComponent))
        .componentInstance as KeyValueEditorComponent;
      expect(editor.rows).toEqual([{ key: 'Open bugs', value: 'type = Bug' }]);
    });
  }
});
