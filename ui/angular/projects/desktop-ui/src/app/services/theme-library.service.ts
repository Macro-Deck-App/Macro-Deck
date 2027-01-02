import { Injectable, effect, inject, signal, untracked } from '@angular/core';
import { AppStrings, type ImportThemeResponse, type ThemeInfo, type ThemesChangedEvent } from '@macro-deck/runtime';
import { ApiService, LocalizationService, ThemeService, ToastService } from '@shared';
import { storeUninstallErrorKey } from '../util/store-operation-display';
import { FileSaveService } from './file-save.service';
import { StoreOperationService } from './store-operation.service';

@Injectable({ providedIn: 'root' })
export class ThemeLibraryService {
  private readonly api = inject(ApiService);
  private readonly appearance = inject(ThemeService);
  private readonly toasts = inject(ToastService);
  private readonly localization = inject(LocalizationService);
  private readonly fileSave = inject(FileSaveService);
  private readonly storeOperations = inject(StoreOperationService);
  private wanted = false;
  private latestLoad = 0;

  readonly themes = signal<ThemeInfo[]>([]);
  readonly isImporting = signal(false);

  constructor() {
    this.api.onNotification<ThemesChangedEvent>('ThemesChangedEvent').subscribe(() => {
      if (this.wanted) void this.load();
    });
    effect(() => {
      if (this.api.connectionStateSignal() !== 'connected') return;
      untracked(() => {
        if (this.wanted) void this.load();
      });
    });
  }

  async load(): Promise<void> {
    this.wanted = true;
    const load = ++this.latestLoad;
    try {
      const { themes } = await this.api.getThemes();
      if (load === this.latestLoad) this.themes.set(themes);
    } catch {
    }
  }

  async use(themeId: string): Promise<boolean> {
    if (await this.appearance.selectTheme(themeId)) return true;

    this.showError(undefined, AppStrings.Errors.Themes.NotApplied);
    await this.load();
    return false;
  }

  async import(files: readonly File[]): Promise<void> {
    await this.importAll(files.map(file => () => this.api.importTheme(file)));
  }

  async importFromPath(path: string): Promise<void> {
    await this.importAll([() => this.api.importThemeFromPath(path)]);
  }

  async export(themeId: string): Promise<void> {
    try {
      const { blob, fileName } = await this.api.exportTheme(themeId);
      const result = await this.fileSave.save(blob, fileName);
      if (result.status === 'error') this.showError(undefined, AppStrings.Errors.FileSave.WriteFailed);
    } catch {
      this.showError(undefined, AppStrings.ThemeEditor.LoadFailed);
    }
  }

  async delete(themeId: string): Promise<void> {
    try {
      const response = await this.api.deleteTheme(themeId);
      if (!response.success) this.showError(response.error?.message, AppStrings.Errors.Themes.NotDeleted);
    } catch {
      this.showError(undefined, AppStrings.Errors.Themes.NotDeleted);
    }
    await this.load();
  }

  async uninstall(packageId: string): Promise<void> {
    try {
      const response = await this.storeOperations.uninstall('Theme', packageId);
      if (!response.success) this.showUninstallError(storeUninstallErrorKey(response.error?.code));
    } catch {
      this.showUninstallError(null);
    }
    await this.load();
  }

  private showUninstallError(detailKey: string | null): void {
    this.toasts.show(this.localization.translateKey(AppStrings.Store.UninstallFailed), {
      detail: detailKey ? this.localization.translateKey(detailKey) : undefined,
      variant: 'error',
    });
  }

  private async importAll(imports: ReadonlyArray<() => Promise<ImportThemeResponse>>): Promise<void> {
    if (imports.length === 0 || this.isImporting()) return;

    this.isImporting.set(true);
    try {
      for (const run of imports) await this.importOne(run);
      await this.load();
    } finally {
      this.isImporting.set(false);
    }
  }

  private async importOne(run: () => Promise<ImportThemeResponse>): Promise<void> {
    try {
      const response = await run();
      if (!response.success || !response.theme) {
        this.showError(response.error?.message, AppStrings.Errors.Themes.NotSaved);
        return;
      }
      this.toasts.show(this.importedMessage(response, response.theme.name));
    } catch {
      this.showError(undefined, AppStrings.Errors.Themes.NotSaved);
    }
  }

  private importedMessage(response: ImportThemeResponse, name: string): string {
    if (response.ignoredValues.length > 0) {
      return this.localization.translateKey(
        AppStrings.Settings.Appearance.ThemeImportedWithIgnoredValues,
        { name, values: response.ignoredValues.join(', ') });
    }
    return this.localization.translateKey(
      response.replaced ? AppStrings.Library.Themes.Replaced : AppStrings.Settings.Appearance.ThemeImported,
      { name });
  }

  private showError(message: string | undefined, fallbackKey: string): void {
    this.toasts.show(message ?? this.localization.translateKey(fallbackKey), { variant: 'error' });
  }
}
