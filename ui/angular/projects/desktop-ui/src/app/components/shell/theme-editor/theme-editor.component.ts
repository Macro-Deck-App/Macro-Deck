import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppStrings,
  type ThemeColorInput,
  type ThemeInfo,
  type ThemeShadowLayerInput,
  type ThemeVariantMode,
} from '@macro-deck/runtime';
import {
  ApiService,
  ButtonComponent,
  InputComponent,
  type LocalizationKey,
  LocalizationService,
  SegmentedControlComponent,
  type SegmentedOption,
  TranslatePipe,
} from '@shared';
import {
  colorToHex,
  hasUsableVersion,
  hexToColor,
  ownValue,
  type ThemePath,
  themeValue,
} from '../../../domain/theme-document';
import { ThemeEditorService } from '../../../services/theme-editor.service';
import { ColorPickerComponent } from '../../forms/color-picker/color-picker.component';
import { SelectComponent, type SelectOption } from '../../forms/select/select.component';
import { ConfirmationModalComponent } from '../../overlay/confirmation-modal/confirmation-modal.component';
import { ThemeEditorAssetsComponent } from './theme-editor-assets.component';
import { ThemeEditorFontsComponent } from './theme-editor-fonts.component';
import {
  THEME_GROUPS,
  THEME_IMAGE_TYPES,
  THEME_TRAITS,
  type ThemeEditorGroup,
  type ThemeEditorLabel,
  type ThemeEditorRow,
  valuePath,
} from './theme-editor-catalog';

const S = AppStrings.ThemeEditor;
const BOTH_MODES = 'both';
const DERIVED_ACCENTS = ['hover', 'muted'];
const MAX_SHADOW_LAYERS = 8;
const MAX_SHADOW_LENGTH = 200;
const NEW_SHADOW_LAYER: ThemeShadowLayerInput = { x: 0, y: 4, blur: 12, spread: 0, color: { color: '#000000', opacity: 0.3 } };

type ShadowLength = 'x' | 'y' | 'blur' | 'spread';

interface ShadowLayerView extends Record<ShadowLength, number> {
  color: string;
}

interface RowView {
  token: string;
  label: string;
  path: ThemePath;
  own: boolean;
  note: string;
  color: string;
  number: number;
  layers: ShadowLayerView[];
}

interface GroupView {
  id: string;
  heading: string;
  kind: ThemeEditorGroup['kind'];
  open: boolean;
  changed: number;
  rows: RowView[];
}

@Component({
  selector: 'app-theme-editor',
  standalone: true,
  imports: [ButtonComponent, ColorPickerComponent, ConfirmationModalComponent, FormsModule, InputComponent,
    SegmentedControlComponent, SelectComponent, ThemeEditorAssetsComponent, ThemeEditorFontsComponent, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './theme-editor.component.html',
  styleUrls: ['./theme-editor.component.scss'],
  host: { '(keydown)': 'onKeydown($event)' },
})
export class ThemeEditorComponent {
  protected readonly editor = inject(ThemeEditorService);
  private readonly api = inject(ApiService);
  private readonly localization = inject(LocalizationService);

  protected readonly imageTypes = THEME_IMAGE_TYPES;
  protected readonly maxShadowLayers = MAX_SHADOW_LAYERS;
  protected readonly maxShadowLength = MAX_SHADOW_LENGTH;
  protected readonly shadowLengths: { name: ShadowLength; label: LocalizationKey; min: number }[] = [
    { name: 'x', label: S.Shadow.Horizontal, min: -MAX_SHADOW_LENGTH },
    { name: 'y', label: S.Shadow.Vertical, min: -MAX_SHADOW_LENGTH },
    { name: 'blur', label: S.Shadow.Blur, min: 0 },
    { name: 'spread', label: S.Shadow.Spread, min: -MAX_SHADOW_LENGTH },
  ];

  protected readonly filter = signal('');
  private readonly openGroups = signal<ReadonlySet<string>>(new Set(['accent', 'backgrounds']));
  private readonly builtInThemes = signal<ThemeInfo[]>([]);

  protected readonly document = computed(() => this.editor.document());
  protected readonly ready = computed(() => this.editor.resolved() !== null && this.editor.tokens() !== null);
  protected readonly baseId = computed(() => this.document()?.extends ?? this.builtInThemes()[0]?.id ?? '');
  protected readonly baseOptions = computed<SelectOption[]>(() =>
    this.builtInThemes().map(theme => ({ value: theme.id, label: theme.name })));

  protected readonly libraryImageUrl = computed(() => {
    const file = this.document()?.preview;
    return file === undefined ? null : this.api.getThemeAssetUrl(file);
  });

  protected readonly versionInvalid = computed(() => !hasUsableVersion(this.document()));

  protected readonly modes = computed(() => this.editor.resolved()?.modes ?? []);
  protected readonly ownModes = computed(() => this.document()?.modes !== undefined);
  protected readonly modesValue = computed(() => this.modes().length > 1 ? BOTH_MODES : this.modes()[0] ?? BOTH_MODES);
  protected readonly modesOptions = computed<SegmentedOption[]>(() => [
    { value: 'dark', label: this.text(AppStrings.Settings.Appearance.Dark) },
    { value: 'light', label: this.text(AppStrings.Settings.Appearance.Light) },
    { value: BOTH_MODES, label: this.text(S.ModeBoth) },
  ]);
  protected readonly previewModeOptions = computed<SegmentedOption[]>(() => [
    { value: 'light', label: this.text(AppStrings.Settings.Appearance.Light), icon: 'sun' },
    { value: 'dark', label: this.text(AppStrings.Settings.Appearance.Dark), icon: 'moon' },
  ]);

  protected readonly traits = computed(() => {
    const document = this.document();
    const theme = this.editor.resolved();
    if (document === null || !this.ready()) return [];
    return THEME_TRAITS.map(trait => {
      const path = ['layout', trait.name];
      return {
        name: trait.name,
        label: this.text(trait.label),
        path,
        own: ownValue(document, path) !== undefined,
        value: (ownValue(document, path) ?? themeValue(theme, path) ?? null) as string | null,
        options: trait.values.map(value => ({ value: value.value, label: this.text(value.label) })),
      };
    }).filter(trait => this.matches(trait.name, trait.label, this.text(AppStrings.Widgets.Calendar.Config.Layout)));
  });

  protected readonly groups = computed<GroupView[]>(() => {
    if (!this.ready()) return [];
    const filtering = this.filter().trim().length > 0;
    return THEME_GROUPS.map(group => {
      const heading = this.text(group.heading);
      const rows = group.rows
        .map(row => this.rowView(group, row))
        .filter(row => this.matches(row.token, row.label, heading));
      return {
        id: group.id,
        heading,
        kind: group.kind,
        open: filtering || this.openGroups().has(group.id),
        changed: rows.filter(row => row.own).length,
        rows,
      };
    }).filter(group => group.rows.length > 0);
  });

  constructor() {
    void this.loadBuiltInThemes();
  }

  protected toggleGroup(id: string): void {
    this.openGroups.update(open => {
      const next = new Set(open);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  protected setName(name: string): void {
    this.editor.setValue(['name'], name);
  }

  protected setText(name: 'author' | 'version' | 'description', text: string): void {
    if (text.trim().length === 0) this.editor.clearValue([name]);
    else this.editor.setValue([name], text);
  }

  protected async uploadLibraryImage(field: HTMLInputElement): Promise<void> {
    const file = field.files?.[0];
    field.value = '';
    if (file) await this.editor.uploadAsset(file, 'image', name => this.editor.setValue(['preview'], name));
  }

  protected setBase(themeId: string): void {
    this.editor.setValue(['extends'], themeId);
  }

  protected setModes(value: string): void {
    this.editor.setValue(['modes'], value === BOTH_MODES ? ['dark', 'light'] : [value]);
  }

  protected setPreviewMode(mode: string): void {
    this.editor.setMode(mode as ThemeVariantMode);
  }

  protected setColor(path: ThemePath, hex: string): void {
    const color = hexToColor(hex);
    if (color !== null) this.editor.setValue(path, color);
  }

  protected setMetric(row: RowView, value: string | number | null): void {
    const range = this.range(row.token);
    const number = this.numberIn(value, range.minimum, range.maximum);
    if (number !== null && (!range.wholeNumber || Number.isInteger(number))) this.editor.setValue(row.path, number);
  }

  protected range(token: string): { minimum: number; maximum: number; wholeNumber: boolean } {
    return this.editor.tokens()?.metrics[token] ?? { minimum: 0, maximum: 0, wholeNumber: false };
  }

  protected metricStep(token: string): number {
    if (token.startsWith('lineHeight.')) return 0.05;
    return token.startsWith('weight.') ? 100 : 1;
  }

  protected addLayer(row: RowView): void {
    this.setLayers(row, [...row.layers.map(toLayerInput), NEW_SHADOW_LAYER]);
  }

  protected removeLayer(row: RowView, index: number): void {
    this.setLayers(row, row.layers.filter((_, position) => position !== index).map(toLayerInput));
  }

  protected setLayerLength(row: RowView, index: number, name: ShadowLength, value: string | number | null): void {
    const number = this.numberIn(value, name === 'blur' ? 0 : -MAX_SHADOW_LENGTH, MAX_SHADOW_LENGTH);
    if (number !== null) this.patchLayer(row, index, { [name]: number });
  }

  protected setLayerColor(row: RowView, index: number, hex: string): void {
    const color = hexToColor(hex);
    if (color !== null) this.patchLayer(row, index, { color });
  }

  protected onKeydown(event: KeyboardEvent): void {
    const target = event.target;
    if (event.altKey || !(event.ctrlKey || event.metaKey)
      || target instanceof HTMLInputElement || target instanceof HTMLTextAreaElement) return;
    const key = event.key.toLowerCase();
    if (key !== 'z' && key !== 'y') return;
    event.preventDefault();
    if (key === 'y' || event.shiftKey) this.editor.redo();
    else this.editor.undo();
  }

  private patchLayer(row: RowView, index: number, values: Partial<ThemeShadowLayerInput>): void {
    this.setLayers(row, row.layers.map((layer, position) =>
      position === index ? { ...toLayerInput(layer), ...values } : toLayerInput(layer)));
  }

  private setLayers(row: RowView, layers: ThemeShadowLayerInput[]): void {
    this.editor.setValue(row.path, layers);
  }

  private rowView(group: ThemeEditorGroup, row: ThemeEditorRow): RowView {
    const document = this.document()!;
    const path = valuePath(group.kind, row.token, this.editor.mode());
    const own = ownValue(document, path);
    const value = own ?? themeValue(this.editor.resolved(), path);
    return {
      token: row.token,
      label: this.labelText(row.label),
      path,
      own: own !== undefined,
      note: own === undefined ? this.inheritedNote(group, row.token) : '',
      color: group.kind === 'accent' || group.kind === 'color' ? colorToHex(value as ThemeColorInput | undefined) : '',
      number: group.kind === 'metric' ? value as number : 0,
      layers: group.kind === 'elevation' ? ((value ?? []) as ThemeShadowLayerInput[]).map(toLayerView) : [],
    };
  }

  private inheritedNote(group: ThemeEditorGroup, token: string): string {
    const parent = group.kind === 'accent' && DERIVED_ACCENTS.includes(token)
      ? 'default'
      : group.kind === 'color' ? this.editor.tokens()?.derivedColors[token] : undefined;
    const follows = parent !== undefined
      && ownValue(this.document()!, valuePath(group.kind, parent, this.editor.mode())) !== undefined;
    if (!follows) return this.text(S.Inherited);
    const label = THEME_GROUPS.filter(other => other.kind === group.kind)
      .flatMap(other => other.rows).find(other => other.token === parent)?.label;
    return this.localization.translateKey(S.Follows, { name: label ? this.labelText(label) : parent });
  }

  private labelText(label: ThemeEditorLabel): string {
    if (label.step !== undefined) return this.localization.translateKey(label.key, { step: label.step });
    const subject = this.text(label.key);
    return label.part === undefined
      ? subject
      : this.localization.translateKey(S.Pair, { subject, part: this.text(label.part) });
  }

  private matches(...texts: string[]): boolean {
    const terms = this.filter().toLocaleLowerCase().split(/\s+/).filter(term => term.length > 0);
    const haystack = texts.join(' ').toLocaleLowerCase();
    return terms.every(term => haystack.includes(term));
  }

  private numberIn(value: string | number | null, minimum: number, maximum: number): number | null {
    if (value === null || value === '') return null;
    const number = Number(value);
    return Number.isFinite(number) && number >= minimum && number <= maximum ? number : null;
  }

  private async loadBuiltInThemes(): Promise<void> {
    try {
      this.builtInThemes.set((await this.api.getThemes()).themes.filter(theme => theme.builtIn));
    } catch {
    }
  }

  private text(key: string): string {
    return this.localization.translateKey(key);
  }
}

function toLayerView(layer: ThemeShadowLayerInput): ShadowLayerView {
  return {
    x: layer.x ?? 0,
    y: layer.y ?? 0,
    blur: layer.blur ?? 0,
    spread: layer.spread ?? 0,
    color: colorToHex(layer.color),
  };
}

function toLayerInput(layer: ShadowLayerView): ThemeShadowLayerInput {
  return { ...layer, color: hexToColor(layer.color) ?? layer.color };
}
