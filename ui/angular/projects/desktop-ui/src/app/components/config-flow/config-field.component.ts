import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  Output,
  Injector,
  OnDestroy,
  computed,
  inject,
  signal,
} from '@angular/core';
import { FormsModule } from '@angular/forms';

import { ActionParameterDef, ActionParameterType, AppStrings, HotkeyValue, KeyboardComboValue, KeyboardSequenceValue, LocalizedText, isHotkeyValue, resolveLocalizedText } from '@macro-deck/runtime';
import { ButtonComponent, CheckboxComponent, LocalizationService, LocalizedTextPipe, TranslatePipe } from '@shared';
import { SelectComponent, SelectOption } from '../forms/select/select.component';
import { MultiSelectComponent, MultiSelectOption } from '../forms/multi-select/multi-select.component';
import { WidgetTargetPickerComponent } from '../forms/widget-target-picker/widget-target-picker.component';
import { HotkeyRecorderComponent } from '../forms/hotkey-recorder/hotkey-recorder.component';
import { KeyboardComboEditorComponent } from '../forms/keyboard-combo-editor/keyboard-combo-editor.component';
import { KeyboardSequenceEditorComponent } from '../forms/keyboard-sequence-editor/keyboard-sequence-editor.component';
import { ComboboxComponent, ComboboxOption } from '../forms/combobox/combobox.component';
import { FilePathInputComponent } from '../forms/file-path-input/file-path-input.component';
import { KeyValueEditorComponent } from '../forms/keyvalue-editor/keyvalue-editor.component';
import { ActionOptionsService } from '../../services/action-options.service';

@Component({
  selector: 'shared-config-field',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    FormsModule,
    SelectComponent,
    ComboboxComponent,
    CheckboxComponent,
    ButtonComponent,
    MultiSelectComponent,
    WidgetTargetPickerComponent,
    HotkeyRecorderComponent,
    KeyboardComboEditorComponent,
    KeyboardSequenceEditorComponent,
    FilePathInputComponent,
    KeyValueEditorComponent,
    LocalizedTextPipe,
    TranslatePipe,
  ],
  template: `
    <div class="cf-field">
      <label class="cf-label" [attr.for]="field.name">
        {{ (field.label ?? field.name) | localizedText }}
        @if (field.required) {
          <span class="cf-required" aria-hidden="true">*</span>
        }
      </label>

      @switch (controlType) {
        @case ('secret') {
          <div class="cf-secret">
            <input
              class="cf-input cf-secret-input"
              [type]="secretRevealed ? 'text' : 'password'"
              autocomplete="new-password"
              [id]="field.name"
              [placeholder]="(field.placeholder | localizedText) || enterValuePlaceholder()"
              [ngModel]="stringValue"
              (ngModelChange)="emit($event)">
            <shared-button
              class="cf-reveal"
              variant="ghost"
              size="icon"
              [attr.aria-label]="secretRevealed ? hideValueLabel() : revealValueLabel()"
              (click)="secretRevealed = !secretRevealed">
              @if (secretRevealed) {
                <svg class="cf-reveal-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                  <path d="M10.733 5.076a10.744 10.744 0 0 1 11.205 6.575 1 1 0 0 1 0 .696 10.747 10.747 0 0 1-1.444 2.49"/>
                  <path d="M14.084 14.158a3 3 0 0 1-4.242-4.242"/>
                  <path d="M17.479 17.499a10.75 10.75 0 0 1-15.417-5.151 1 1 0 0 1 0-.696 10.75 10.75 0 0 1 4.446-5.143"/>
                  <path d="m2 2 20 20"/>
                </svg>
              } @else {
                <svg class="cf-reveal-icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round" aria-hidden="true">
                  <path d="M2.062 12.348a1 1 0 0 1 0-.696 10.75 10.75 0 0 1 19.876 0 1 1 0 0 1 0 .696 10.75 10.75 0 0 1-19.876 0"/>
                  <circle cx="12" cy="12" r="3"/>
                </svg>
              }
            </shared-button>
          </div>
        }
        @case ('choice') {
          @if (field.searchable) {
            <shared-combobox
              [value]="stringValue"
              [placeholder]="(field.placeholder | localizedText) || ('macrodeck:Common.Select' | translate)"
              [options]="options"
              [clearable]="false"
              [pickOnly]="true"
              (valueChange)="emit($event)" />
          } @else {
            <shared-select
              [options]="options"
              [placeholder]="(field.placeholder | localizedText) || ('macrodeck:Common.Select' | translate)"
              [ngModel]="stringValue"
              (ngModelChange)="emit($event)" />
          }
        }
        @case ('boolean') {
          <shared-checkbox
            [label]="field.description | localizedText"
            [ngModel]="booleanValue"
            (ngModelChange)="emit($event)" />
        }
        @case ('widget-target') {
          <shared-widget-target-picker
            [value]="stringValue"
            [options]="sourceOptions()"
            [loading]="sourceOptionsLoading()"
            [hasOwnerWidget]="false"
            (valueChange)="emit($event)"
            (filterChange)="loadSourceOptions($event)"
            (opened)="loadSourceOptions()" />
        }
        @case ('autocomplete') {
          <shared-combobox
            [ariaLabel]="(field.label ?? field.name) | localizedText"
            [value]="stringValue"
            [placeholder]="field.placeholder | localizedText"
            [options]="autocompleteOptions"
            [loading]="sourceOptionsLoading()"
            [filterLocally]="!field.optionsSourceId"
            [clearable]="!field.required"
            (valueChange)="emit($event)"
            (filterChange)="onAutocompleteFilterChange($event)"
            (opened)="loadSourceOptions(stringValue || undefined)" />
        }
        @case ('hotkey') {
          <shared-hotkey-recorder [value]="hotkeyValue" (valueChange)="emit($event)" />
        }
        @case ('keyboard-combo') {
          <shared-keyboard-combo-editor [value]="keyboardComboValue" (valueChange)="emit($event)" />
        }
        @case ('keyboard-sequence') {
          <shared-keyboard-sequence-editor [value]="keyboardSequenceValue" (valueChange)="emit($event)" />
        }
        @case ('multiselect') {
          <shared-multi-select
            [options]="multiSelectOptions"
            [value]="arrayValue"
            (valueChange)="emit($event)" />
        }
        @case ('folder') {
          <div class="cf-path">
            <shared-file-path-input
              kind="folder"
              [value]="stringValue"
              [placeholder]="(field.placeholder | localizedText)"
              (valueChange)="emit($event)" />
          </div>
        }
        @case ('file') {
          <div class="cf-path">
            <shared-file-path-input
              kind="file"
              [extensions]="field.fileExtensions"
              [value]="stringValue"
              [placeholder]="(field.placeholder | localizedText)"
              (valueChange)="emit($event)" />
          </div>
        }
        @case ('folder-list') {
          <div class="cf-list">
            @for (item of arrayValue; track $index) {
              <div class="cf-list-item">
                <div class="cf-path">
                  <shared-file-path-input
                    kind="folder"
                    [value]="item"
                    [placeholder]="(field.itemTemplate?.label | localizedText)"
                    (valueChange)="setListItem($index, $event)" />
                </div>
                <shared-button
                  variant="ghost"
                  size="icon"
                  [ariaLabel]="'macrodeck.app:ActionBuilder.Param.RemoveItem' | translate"
                  (click)="removeListItem($index)">
                  <span class="icon icon-x icon-sm" aria-hidden="true"></span>
                </shared-button>
              </div>
            }
            <shared-button variant="add" (click)="addListItem()">
              <span class="icon icon-plus icon-sm" aria-hidden="true"></span>
              {{ 'macrodeck:Common.Add' | translate }}
            </shared-button>
          </div>
        }
        @case ('text-list') {
          <div class="cf-list">
            @for (item of arrayValue; track $index) {
              <div class="cf-list-item">
                <input
                  class="cf-input"
                  type="text"
                  [placeholder]="(field.itemTemplate?.label | localizedText)"
                  [ngModel]="item"
                  (ngModelChange)="setListItem($index, $event)">
                <shared-button
                  variant="ghost"
                  size="icon"
                  [ariaLabel]="'macrodeck.app:ActionBuilder.Param.RemoveItem' | translate"
                  (click)="removeListItem($index)">
                  <span class="icon icon-x icon-sm" aria-hidden="true"></span>
                </shared-button>
              </div>
            }
            <shared-button variant="add" (click)="addListItem()">
              <span class="icon icon-plus icon-sm" aria-hidden="true"></span>
              {{ 'macrodeck:Common.Add' | translate }}
            </shared-button>
          </div>
        }
        @case ('keyvalue') {
          <shared-keyvalue-editor [value]="keyValueMap" (valueChange)="emit($event)" />
        }
        @case ('number') {
          <input
            class="cf-input"
            type="number"
            [id]="field.name"
            [placeholder]="field.placeholder | localizedText"
            [min]="field.min ?? null"
            [max]="field.max ?? null"
            [step]="field.step ?? null"
            [ngModel]="stringValue"
            (ngModelChange)="emitNumber($event)">
        }
        @default {
          <input
            class="cf-input"
            [type]="inputType"
            [id]="field.name"
            [placeholder]="field.placeholder | localizedText"
            [maxlength]="field.maxLength ?? null"
            [ngModel]="stringValue"
            (ngModelChange)="emit($event)">
        }
      }

      @if (field.description && controlType !== 'boolean') {
        <p class="cf-description">{{ field.description | localizedText }}</p>
      }
      @if (controlType === 'secret' && secretStored) {
        <div class="cf-stored-secret">
          <span>{{ storedSecretLabel() }}</span>
          <shared-button variant="ghost" size="compact" (click)="clearSecret.emit()">
            {{ clearStoredSecretLabel() }}
          </shared-button>
        </div>
      }
      @if (error) {
        <p class="cf-error">{{ error }}</p>
      }
    </div>
  `,
  styleUrls: ['./config-field.component.scss'],
})
export class ConfigFieldComponent implements OnDestroy {
  @Input({ required: true }) field!: ActionParameterDef;
  @Input() value: unknown;
  @Input() error: string | null = null;
  @Input() secretStored = false;

  @Output() valueChange = new EventEmitter<unknown>();
  @Output() clearSecret = new EventEmitter<void>();

  secretRevealed = false;

  readonly sourceOptions = signal<ComboboxOption[]>([]);
  readonly sourceOptionsLoading = signal(false);

  private filterDebounce: ReturnType<typeof setTimeout> | null = null;
  private latestOptionsRequest = 0;

  // Resolved on demand rather than in a field: only a field with an options source ever needs it, and
  // injecting it eagerly would put the whole API stack behind every config field a flow renders.
  private readonly injector = inject(Injector);
  private readonly localization = inject(LocalizationService);

  protected readonly enterValuePlaceholder = computed(() =>
    this.localization.translateKey(AppStrings.ConfigFlow.EnterValuePlaceholder));
  protected readonly hideValueLabel = computed(() =>
    this.localization.translateKey(AppStrings.ConfigFlow.HideValue));
  protected readonly revealValueLabel = computed(() =>
    this.localization.translateKey(AppStrings.ConfigFlow.RevealValue));
  protected readonly storedSecretLabel = computed(() =>
    this.localization.translateKey(AppStrings.ConfigFlow.StoredSecret));
  protected readonly clearStoredSecretLabel = computed(() =>
    this.localization.translateKey(AppStrings.ConfigFlow.ClearStoredSecret));

  get controlType(): 'secret' | 'choice' | 'boolean' | 'number' | 'multiselect' | 'widget-target' | 'hotkey' | 'file' | 'folder' | 'folder-list' | 'text-list'
    | 'keyboard-combo' | 'keyboard-sequence' | 'autocomplete' | 'keyvalue' | 'text' {
    switch (this.field.type) {
      case ActionParameterType.Password:
      case ActionParameterType.Secret:
        return 'secret';
      case ActionParameterType.Choice:
        return 'choice';
      case ActionParameterType.Boolean:
        return 'boolean';
      case ActionParameterType.Number:
        return 'number';
      case ActionParameterType.MultiSelect:
        return 'multiselect';
      case ActionParameterType.WidgetTarget:
        return 'widget-target';
      case ActionParameterType.Autocomplete:
        return 'autocomplete';
      case ActionParameterType.Hotkey:
        return 'hotkey';
      case ActionParameterType.KeyboardCombo:
        return 'keyboard-combo';
      case ActionParameterType.KeyboardSequence:
        return 'keyboard-sequence';
      case ActionParameterType.File:
        return 'file';
      case ActionParameterType.Folder:
        return 'folder';
      case ActionParameterType.KeyValue:
        return 'keyvalue';
      case ActionParameterType.Array:
        return this.field.itemTemplate?.type === ActionParameterType.Folder ? 'folder-list' : 'text-list';
      default:
        return 'text';
    }
  }

  get inputType(): string {
    return this.field.type === ActionParameterType.Url ? 'url' : 'text';
  }

  get stringValue(): string {
    return this.value == null ? '' : String(this.value);
  }

  get booleanValue(): boolean {
    return this.value === true;
  }

  get options(): SelectOption[] {
    return (this.field.options ?? []).map(o => ({ value: o.value, label: this.resolveOptionLabel(o.label, o.value) }));
  }

  get autocompleteOptions(): ComboboxOption[] {
    return this.field.optionsSourceId ? this.sourceOptions() : this.options;
  }

  get multiSelectOptions(): MultiSelectOption[] {
    return (this.field.options ?? []).map(o => ({ value: o.value, label: this.resolveOptionLabel(o.label, o.value) }));
  }

  private resolveOptionLabel(label: LocalizedText | undefined, fallback: string): string {
    return resolveLocalizedText(label, this.localization) || fallback;
  }

  get arrayValue(): string[] {
    return Array.isArray(this.value) ? this.value : [];
  }

  // A stored map can come back as an object or as its JSON text, depending on how the host kept it.
  get keyValueMap(): Record<string, string> {
    return toStringMap(typeof this.value === 'string' ? parseJson(this.value) : this.value);
  }

  setListItem(index: number, value: string): void {
    this.emit(this.arrayValue.map((item, position) => (position === index ? value : item)));
  }

  removeListItem(index: number): void {
    this.emit(this.arrayValue.filter((_, position) => position !== index));
  }

  addListItem(): void {
    this.emit([...this.arrayValue, '']);
  }

  get hotkeyValue(): HotkeyValue | null {
    return isHotkeyValue(this.value) ? this.value : null;
  }

  get keyboardComboValue(): KeyboardComboValue | null {
    return isHotkeyValue(this.value) ? this.value : null;
  }

  get keyboardSequenceValue(): KeyboardSequenceValue | null {
    const v = this.value;
    return v && typeof v === 'object' && !Array.isArray(v) && Array.isArray((v as { steps?: unknown }).steps)
      ? v as KeyboardSequenceValue
      : null;
  }

  emit(value: unknown): void {
    this.valueChange.emit(value);
  }

  emitNumber(value: string): void {
    const parsed = Number(value);
    this.valueChange.emit(value === '' || Number.isNaN(parsed) ? null : parsed);
  }

  ngOnDestroy(): void {
    if (this.filterDebounce) clearTimeout(this.filterDebounce);
  }

  onAutocompleteFilterChange(filter: string): void {
    if (!this.field.optionsSourceId) return;
    if (this.filterDebounce) clearTimeout(this.filterDebounce);
    this.filterDebounce = setTimeout(() => this.loadSourceOptions(filter), 250);
  }

  async loadSourceOptions(filter?: string): Promise<void> {
    const optionsSourceId = this.field.optionsSourceId;
    if (!optionsSourceId) return;

    const request = ++this.latestOptionsRequest;
    this.sourceOptionsLoading.set(true);
    try {
      const response = await this.injector.get(ActionOptionsService).getOptions({
        integrationId: '',
        actionId: '',
        optionsSourceId,
        widgetTypes: this.field.widgetTypes,
        parameterName: this.field.name,
        filter,
      });
      if (request !== this.latestOptionsRequest) return;
      this.sourceOptions.set(
        (response.options ?? []).map(o => ({ value: o.value, label: this.resolveOptionLabel(o.label, o.value) })),
      );
    } catch {
      // The picker shows "no suggestions" rather than the dialog dying on an unhandled rejection.
      if (request === this.latestOptionsRequest) this.sourceOptions.set([]);
    } finally {
      if (request === this.latestOptionsRequest) this.sourceOptionsLoading.set(false);
    }
  }
}

function parseJson(text: string): unknown {
  try {
    return JSON.parse(text);
  } catch {
    return null;
  }
}

function toStringMap(value: unknown): Record<string, string> {
  const map: Record<string, string> = {};
  if (Array.isArray(value)) {
    for (const entry of value) {
      if (entry && typeof entry === 'object' && typeof (entry as { key?: unknown }).key === 'string') {
        const { key, value: item } = entry as { key: string; value?: unknown };
        map[key] = item == null ? '' : String(item);
      }
    }
  } else if (value && typeof value === 'object') {
    for (const [key, item] of Object.entries(value)) {
      map[key] = item == null ? '' : String(item);
    }
  }
  return map;
}
