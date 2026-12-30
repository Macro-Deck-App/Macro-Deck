import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { ButtonComponent, TranslatePipe } from '@shared';
import { ownValue, themeValue } from '../../../domain/theme-document';
import { FontService } from '../../../services/font.service';
import { ThemeEditorService } from '../../../services/theme-editor.service';
import { ComboboxComponent, type ComboboxOption } from '../../forms/combobox/combobox.component';
import { FontPreviewDirective } from '../../forms/combobox/font-preview.directive';

const PATH = ['typography', 'fontFamilies'];
const MAX_FAMILIES = 8;
const MAX_NAME_LENGTH = 100;

@Component({
  selector: 'app-theme-editor-fonts',
  standalone: true,
  imports: [ButtonComponent, ComboboxComponent, FontPreviewDirective, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './theme-editor-fonts.component.html',
  styleUrls: ['./theme-editor.component.scss', './theme-editor-fonts.component.scss'],
})
export class ThemeEditorFontsComponent {
  protected readonly editor = inject(ThemeEditorService);
  private readonly fonts = inject(FontService);

  protected readonly draft = signal('');
  protected readonly own = computed(() => this.editor.document()?.typography !== undefined);
  private readonly families = computed(() => {
    const document = this.editor.document();
    const own = document === null ? undefined : ownValue(document, PATH);
    return (own ?? themeValue(this.editor.resolved(), PATH) ?? []) as string[];
  });
  protected readonly rows = computed(() => {
    const installed = this.fonts.systemFamilies();
    return this.families().map(name => {
      const match = installed.find(font => sameName(font.family, name));
      return { name, faceId: match?.faces[0]?.faceId, missing: installed.length > 0 && match === undefined };
    });
  });
  protected readonly options = computed<ComboboxOption[]>(() => this.fonts.systemFamilies()
    .filter(font => !this.families().some(name => sameName(name, font.family)))
    .map(font => ({ value: font.family, fontFaceId: font.faces[0]?.faceId })));
  protected readonly full = computed(() => this.families().length >= MAX_FAMILIES);
  protected readonly canAdd = computed(() => {
    const name = this.draft().trim();
    return name.length > 0 && name.length <= MAX_NAME_LENGTH && !this.full()
      && !this.families().some(other => sameName(other, name));
  });

  constructor() {
    if (this.fonts.systemFamilies().length === 0) void this.fonts.loadSystemFonts();
  }

  protected add(): void {
    if (!this.canAdd()) return;
    this.store([...this.families(), this.draft().trim()]);
    this.draft.set('');
  }

  protected remove(index: number): void {
    this.store(this.families().filter((_, position) => position !== index));
  }

  protected move(index: number, step: number): void {
    const families = [...this.families()];
    [families[index], families[index + step]] = [families[index + step], families[index]];
    this.store(families);
  }

  protected useSystemFont(): void {
    this.store([]);
  }

  protected reset(): void {
    this.editor.clearValue(['typography']);
  }

  private store(families: string[]): void {
    this.editor.setValue(PATH, families);
  }
}

function sameName(left: string, right: string): boolean {
  return left.toLowerCase() === right.toLowerCase();
}
