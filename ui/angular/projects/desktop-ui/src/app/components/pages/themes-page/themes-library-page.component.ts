import { ChangeDetectionStrategy, Component, computed, inject, signal } from '@angular/core';
import { Router } from '@angular/router';
import { Strings, AppStrings, type ThemeInfo } from '@macro-deck/runtime';
import { ButtonComponent, LocalizationService, LocalizedTextPipe, ThemeService, TranslatePipe } from '@shared';
import { DEFAULT_THEME_ID } from '../../../domain/theme-document';
import { ThemeEditorService } from '../../../services/theme-editor.service';
import { ThemeLibraryService } from '../../../services/theme-library.service';
import { FileDropDirective } from '../../file-drop/file-drop.directive';
import { ConfirmationModalComponent } from '../../overlay/confirmation-modal/confirmation-modal.component';
import { type ShellDrop, ShellDropTargetDirective } from '../../shell-drop/shell-drop-target.directive';
import { ThemeSwatchComponent } from './theme-swatch.component';

function isFromStore(theme: ThemeInfo): boolean {
  return !!theme.storePackageId;
}

function isOwn(theme: ThemeInfo): boolean {
  return !theme.builtIn && !isFromStore(theme);
}

@Component({
  selector: 'app-themes-library-page',
  standalone: true,
  imports: [
    ButtonComponent, ConfirmationModalComponent, FileDropDirective, LocalizedTextPipe, ShellDropTargetDirective,
    ThemeSwatchComponent, TranslatePipe,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './themes-library-page.component.html',
  styleUrl: './themes-library-page.component.scss',
})
export class ThemesLibraryPageComponent {
  protected readonly library = inject(ThemeLibraryService);
  protected readonly editor = inject(ThemeEditorService);
  private readonly appearance = inject(ThemeService);
  private readonly localization = inject(LocalizationService);
  private readonly router = inject(Router);

  protected readonly defaultThemeId = DEFAULT_THEME_ID;
  protected readonly activeThemeId = computed(() => this.appearance.theme()?.id ?? null);
  protected readonly applyingThemeId = signal<string | null>(null);
  protected readonly themePendingRemoval = signal<ThemeInfo | null>(null);
  protected readonly actions = computed(() => [
    {
      icon: 'pencil',
      label: this.localization.translateKey(Strings.Common.Edit),
      offeredFor: isOwn,
      run: (theme: ThemeInfo) => void this.editor.edit(theme.id),
    },
    {
      icon: 'copy',
      label: this.localization.translateKey(AppStrings.Widgets.Folder.Duplicate),
      offeredFor: () => true,
      run: (theme: ThemeInfo) => void this.editor.duplicate(theme.id),
    },
    {
      icon: 'download',
      label: this.localization.translateKey(Strings.Common.Export),
      offeredFor: isOwn,
      run: (theme: ThemeInfo) => void this.library.export(theme.id),
    },
    {
      icon: 'store',
      label: this.localization.translateKey(AppStrings.Integrations.Detail.ViewInStoreAction),
      offeredFor: isFromStore,
      run: (theme: ThemeInfo) => void this.router.navigate(['/store', 'Theme', theme.storePackageId]),
    },
    {
      icon: 'trash',
      label: this.localization.translateKey(Strings.Common.Delete),
      offeredFor: isOwn,
      run: (theme: ThemeInfo) => this.themePendingRemoval.set(theme),
    },
    {
      icon: 'trash',
      label: this.localization.translateKey(AppStrings.Store.Uninstall),
      offeredFor: isFromStore,
      run: (theme: ThemeInfo) => this.themePendingRemoval.set(theme),
    },
  ]);

  constructor() {
    void this.library.load();
  }

  protected origin(theme: ThemeInfo): string {
    return theme.builtIn
      ? this.localization.translateKey(AppStrings.Library.Themes.BuiltIn)
      : [theme.author, theme.version].filter(part => part !== '').join(' \u00b7 ');
  }

  protected async use(theme: ThemeInfo): Promise<void> {
    this.applyingThemeId.set(theme.id);
    await this.library.use(theme.id);
    this.applyingThemeId.set(null);
  }

  protected importPicked(input: HTMLInputElement): void {
    const files = Array.from(input.files ?? []);
    input.value = '';
    void this.library.import(files);
  }

  protected importDropped(drop: ShellDrop): void {
    void this.library.importFromPath(drop.path);
  }

  protected confirmRemoval(theme: ThemeInfo): void {
    this.themePendingRemoval.set(null);
    void (theme.storePackageId ? this.library.uninstall(theme.storePackageId) : this.library.delete(theme.id));
  }
}
