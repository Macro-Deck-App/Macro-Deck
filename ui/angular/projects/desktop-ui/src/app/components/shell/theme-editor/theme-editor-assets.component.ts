import { ChangeDetectionStrategy, Component, computed, ElementRef, inject, input, signal, viewChild } from '@angular/core';
import { FormsModule } from '@angular/forms';
import { AppStrings, type ThemeAssetKind, type ThemeImageFit, type ThemeImageInput } from '@macro-deck/runtime';
import { ApiService, ButtonComponent, InputComponent, LocalizationService, TranslatePipe } from '@shared';
import { ownValue, type ThemePath } from '../../../domain/theme-document';
import { ThemeEditorService } from '../../../services/theme-editor.service';
import { SelectComponent, type SelectOption } from '../../forms/select/select.component';
import { THEME_IMAGE_TYPES } from './theme-editor-catalog';

const S = AppStrings.ThemeEditor;
const DEFAULT_FIT: ThemeImageFit = 'cover';
const SLOT_LABELS: Record<string, string> = { navigation: S.Trait.Navigation, deck: AppStrings.Nav.Deck };
const FIT_LABELS: Record<ThemeImageFit, string> = { cover: S.ImageFill, contain: S.ImageWhole, tile: S.ImageRepeat };

interface UploadTarget {
  path: ThemePath;
  kind: ThemeAssetKind;
}

@Component({
  selector: 'app-theme-editor-assets',
  standalone: true,
  imports: [ButtonComponent, FormsModule, InputComponent, SelectComponent, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './theme-editor-assets.component.html',
  styleUrls: ['./theme-editor.component.scss', './theme-editor-assets.component.scss'],
})
export class ThemeEditorAssetsComponent {
  protected readonly imageTypes = THEME_IMAGE_TYPES;
  protected readonly editor = inject(ThemeEditorService);
  private readonly api = inject(ApiService);
  private readonly localization = inject(LocalizationService);
  private readonly fileInput = viewChild.required<ElementRef<HTMLInputElement>>('fileInput');
  private target: UploadTarget | null = null;

  readonly filter = input('');

  private readonly openSections = signal<ReadonlySet<string>>(new Set());
  private readonly filtering = computed(() => this.filter().trim().length > 0);

  protected readonly images = computed(() => {
    const document = this.editor.document();
    if (document === null) return [];
    const mode = this.editor.mode();
    return (this.editor.tokens()?.imageSlots ?? []).map(slot => {
      const path = ['variants', mode, 'images', slot];
      const image = ownValue(document, path) as ThemeImageInput | undefined;
      return {
        slot,
        path,
        label: SLOT_LABELS[slot] === undefined ? slot : this.text(SLOT_LABELS[slot]),
        image,
        url: image === undefined ? null : this.api.getThemeAssetUrl(image.file),
        fit: image?.fit ?? DEFAULT_FIT,
        opacity: Math.round((image?.opacity ?? 1) * 100),
      };
    }).filter(row => this.matches(row.slot, row.label, this.text(S.Group.Images)));
  });
  protected readonly icons = computed(() => {
    const document = this.editor.document();
    if (document === null) return [];
    const heading = this.text(S.Group.Icons);
    return (this.editor.tokens()?.icons ?? [])
      .map(name => ({
        name,
        path: ['icons', name],
        own: ownValue(document, ['icons', name]) !== undefined,
        replaceLabel: this.localization.translateKey(S.ReplaceIcon, { name }),
      }))
      .filter(row => this.matches(row.name, heading));
  });
  protected readonly sections = computed(() => [
    { id: 'images', heading: this.text(S.Group.Images), rows: this.images().length,
      changed: this.images().filter(row => row.image !== undefined).length },
    { id: 'icons', heading: this.text(S.Group.Icons), rows: this.icons().length,
      changed: this.icons().filter(row => row.own).length },
  ].filter(section => section.rows > 0)
    .map(section => ({ ...section, open: this.filtering() || this.openSections().has(section.id) })));
  readonly hasMatches = computed(() => this.sections().length > 0);
  protected readonly fitOptions = computed<SelectOption[]>(() =>
    (this.editor.tokens()?.imageFits ?? []).map(fit => ({ value: fit, label: this.text(FIT_LABELS[fit] ?? fit) })));

  protected toggle(id: string): void {
    this.openSections.update(open => {
      const next = new Set(open);
      if (!next.delete(id)) next.add(id);
      return next;
    });
  }

  protected choose(path: ThemePath, kind: ThemeAssetKind): void {
    this.target = { path, kind };
    this.fileInput().nativeElement.click();
  }

  protected async upload(): Promise<void> {
    const field = this.fileInput().nativeElement;
    const file = field.files?.[0];
    const target = this.target;
    field.value = '';
    if (!file || target === null) return;

    await this.editor.uploadAsset(file, target.kind, name => target.kind === 'icon'
      ? this.editor.setValue(target.path, name)
      : this.patchImage(target.path, { file: name }));
  }

  protected setFit(path: ThemePath, fit: ThemeImageFit): void {
    this.patchImage(path, { fit });
  }

  protected setOpacity(path: ThemePath, percent: string | number | null): void {
    const value = percent === null || percent === '' ? NaN : Number(percent);
    if (value >= 0 && value <= 100) this.patchImage(path, { opacity: value / 100 });
  }

  private patchImage(path: ThemePath, values: Partial<ThemeImageInput>): void {
    const document = this.editor.document();
    const image = document === null ? undefined : ownValue(document, path) as ThemeImageInput | undefined;
    const next = { ...image, ...values };
    if (next.file !== undefined) this.editor.setValue(path, next);
  }

  private matches(...texts: string[]): boolean {
    const haystack = texts.join(' ').toLocaleLowerCase();
    return this.filter().toLocaleLowerCase().split(/\s+/).every(term => haystack.includes(term));
  }

  private text(key: string): string {
    return this.localization.translateKey(key);
  }
}
