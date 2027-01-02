import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { AppStrings, type GetThemeTokensResponse, type ThemeAssetKind, type ThemeDocument, type ThemeVariantMode } from '@macro-deck/runtime';
import { ApiService, LocalizationService, ThemeService, ToastService } from '@shared';
import {
  createThemeId,
  DEFAULT_THEME_ID,
  hasUsableVersion,
  sameDocument,
  type ThemePath,
  withoutValue,
  withValue,
} from '../domain/theme-document';
import { SettingsModalService } from './settings-modal.service';

const STORAGE_KEY = 'macro-deck.theme-editor';
const PREVIEW_ID = 'preview';
const COALESCE_MS = 800;
const MAX_HISTORY = 200;
const MAX_NAME_LENGTH = 100;

interface EditorSession {
  id: string | null;
  document: ThemeDocument;
  baseline: ThemeDocument;
  inUse: boolean;
  ignoredValues: string[];
  mode: ThemeVariantMode;
}

function readSession(): EditorSession | null {
  try {
    const session = JSON.parse(sessionStorage.getItem(STORAGE_KEY) ?? 'null') as EditorSession | null;
    return typeof session?.document === 'object' && typeof session.baseline === 'object' ? session : null;
  } catch {
    return null;
  }
}

function writeSession(session: EditorSession | null): void {
  try {
    if (session === null) sessionStorage.removeItem(STORAGE_KEY);
    else sessionStorage.setItem(STORAGE_KEY, JSON.stringify(session));
  } catch {
  }
}

@Injectable({ providedIn: 'root' })
export class ThemeEditorService {
  private readonly api = inject(ApiService);
  private readonly themes = inject(ThemeService);
  private readonly toasts = inject(ToastService);
  private readonly localization = inject(LocalizationService);
  private readonly settingsModal = inject(SettingsModalService);

  private readonly session = signal<EditorSession | null>(readSession());
  private readonly past = signal<readonly ThemeDocument[]>([]);
  private readonly future = signal<readonly ThemeDocument[]>([]);
  private lastChange: { key: string; at: number } | null = null;
  private pendingOpen: (() => Promise<void>) | null = null;
  private opened = 0;
  private refreshing = false;
  private refreshAgain = false;

  readonly document = computed(() => this.session()?.document ?? null);
  readonly isOpen = computed(() => this.session() !== null);
  readonly ignoredValues = computed(() => this.session()?.ignoredValues ?? []);
  readonly tokens = signal<GetThemeTokensResponse | null>(null);
  readonly resolved = computed(() => this.themes.preview()?.theme ?? null);
  readonly previewFailed = signal(false);
  readonly isSaving = signal(false);
  readonly isUploading = signal(false);
  readonly isConfirmingDiscard = signal(false);
  readonly canUndo = computed(() => this.past().length > 0);
  readonly canRedo = computed(() => this.future().length > 0);
  readonly isDirty = computed(() => {
    const session = this.session();
    return session !== null && !sameDocument(session.document, session.baseline);
  });
  readonly canSave = computed(() => {
    const session = this.session();
    return session !== null && !this.isSaving() && session.document.name.trim().length > 0
      && hasUsableVersion(session.document)
      && (this.isDirty() || !session.inUse);
  });
  readonly mode = computed<ThemeVariantMode>(() => {
    const mode = this.session()?.mode ?? 'dark';
    const modes = this.resolved()?.modes ?? [mode];
    return modes.includes(mode) ? mode : modes[0];
  });

  constructor() {
    effect(() => writeSession(this.session()));
    effect(() => {
      if (this.document() === null || this.api.connectionStateSignal() !== 'connected') return;
      untracked(() => {
        if (this.tokens() === null) void this.loadTokens();
        void this.refreshPreview();
      });
    });
  }

  createFromActive(): Promise<void> {
    return this.start(this.themes.theme()?.id ?? DEFAULT_THEME_ID, true);
  }

  duplicate(themeId: string): Promise<void> {
    return this.start(themeId, true);
  }

  edit(themeId: string): Promise<void> {
    return this.start(themeId, false);
  }

  setValue(path: ThemePath, value: unknown): void {
    const document = this.document();
    if (document !== null) this.change(withValue(document, path, value), path.join('/'));
  }

  clearValue(path: ThemePath): void {
    const document = this.document();
    if (document !== null) this.change(withoutValue(document, path), null);
  }

  async uploadAsset(file: File, kind: ThemeAssetKind, store: (name: string) => void): Promise<void> {
    if (this.isUploading()) return;
    const opened = this.opened;
    this.isUploading.set(true);
    try {
      const response = await this.api.uploadThemeAsset(file, kind);
      if (!response.success || !response.file) {
        this.showError(response.error?.message ?? this.text(AppStrings.Errors.Themes.InvalidImage));
      } else if (this.isOpen() && opened === this.opened) {
        store(response.file);
      }
    } catch {
      this.showError(this.text(AppStrings.Errors.Themes.NotSaved));
    } finally {
      this.isUploading.set(false);
    }
  }

  setMode(mode: ThemeVariantMode): void {
    this.session.update(session => session && { ...session, mode });
    this.themes.preview.update(preview => preview && { ...preview, mode });
  }

  undo(): void {
    this.travel(this.past, this.future);
  }

  redo(): void {
    this.travel(this.future, this.past);
  }

  async save(): Promise<void> {
    const session = this.session();
    if (session === null || !this.canSave()) return;

    const document = { ...session.document, name: session.document.name.trim() };
    const id = session.id ?? createThemeId(document.name);
    this.patch({ id, document });
    this.isSaving.set(true);
    try {
      const response = await this.api.saveTheme({ ...document, id });
      if (!response.success) {
        this.showError(response.error?.message ?? this.text(AppStrings.Errors.Themes.NotSaved));
        return;
      }
      this.patchSameTheme(id, { baseline: document, ignoredValues: [], inUse: false });
      if (await this.themes.selectTheme(id)) {
        this.patchSameTheme(id, { inUse: true });
        if (this.session()?.id === id && !this.isDirty()) this.end();
        this.toasts.show(response.ignoredValues.length > 0
          ? this.localization.translateKey(AppStrings.ThemeEditor.SavedWithoutValues,
            { name: document.name, values: response.ignoredValues.join(', ') })
          : this.localization.translateKey(AppStrings.ThemeEditor.Saved, { name: document.name }));
      } else {
        this.showError(this.text(AppStrings.ThemeEditor.SavedNotApplied));
      }
    } catch {
      this.showError(this.text(AppStrings.Errors.Themes.NotSaved));
    } finally {
      this.isSaving.set(false);
    }
  }

  close(): void {
    if (this.isDirty()) this.isConfirmingDiscard.set(true);
    else this.end();
  }

  async confirmDiscard(): Promise<void> {
    const open = this.pendingOpen;
    this.end();
    if (open !== null) await open();
  }

  cancelDiscard(): void {
    this.pendingOpen = null;
    this.isConfirmingDiscard.set(false);
  }

  private async start(themeId: string, copy: boolean): Promise<void> {
    if (this.isDirty()) {
      this.pendingOpen = () => this.load(themeId, copy);
      this.settingsModal.close();
      this.isConfirmingDiscard.set(true);
      return;
    }
    await this.load(themeId, copy);
  }

  private async load(themeId: string, asCopy: boolean): Promise<void> {
    try {
      const source = await this.api.getTheme(themeId);
      const copy = asCopy || !!source.storePackageId;
      const document: ThemeDocument = source.builtIn
        ? {
          schemaVersion: source.document.schemaVersion,
          id: '',
          name: this.text(AppStrings.ThemeEditor.NewName),
          extends: source.document.id,
        }
        : {
          ...source.document,
          id: '',
          preview: copy ? undefined : source.document.preview,
          name: copy
            ? this.localization.translateKey(AppStrings.ThemeEditor.CopyName, { name: source.document.name })
              .slice(0, MAX_NAME_LENGTH)
            : source.document.name,
        };
      const mode = this.themes.resolvedTheme();
      this.end();
      this.opened++;
      this.session.set({
        id: copy || source.builtIn ? null : source.document.id,
        document,
        baseline: document,
        inUse: !copy && this.themes.theme()?.id === themeId,
        ignoredValues: source.ignoredValues,
        mode,
      });
      this.settingsModal.close();
    } catch {
      this.showError(this.text(AppStrings.ThemeEditor.LoadFailed));
    }
  }

  private change(document: ThemeDocument, key: string | null): void {
    const session = this.session();
    if (session === null || sameDocument(session.document, document)) return;

    const now = Date.now();
    const continues = key !== null && this.lastChange?.key === key && now - this.lastChange.at < COALESCE_MS;
    if (!continues) this.past.update(past => [...past.slice(1 - MAX_HISTORY), session.document]);
    this.future.set([]);
    this.lastChange = key === null ? null : { key, at: now };
    this.patch({ document });
  }

  private travel(from: typeof this.past, to: typeof this.past): void {
    const session = this.session();
    const document = from().at(-1);
    if (session === null || document === undefined) return;

    from.update(steps => steps.slice(0, -1));
    to.update(steps => [...steps, session.document]);
    this.lastChange = null;
    this.patch({ document });
  }

  private patch(values: Partial<EditorSession>): void {
    this.session.update(session => session && { ...session, ...values });
  }

  private patchSameTheme(id: string, values: Partial<EditorSession>): void {
    if (this.session()?.id === id) this.patch(values);
  }

  private end(): void {
    this.session.set(null);
    this.past.set([]);
    this.future.set([]);
    this.lastChange = null;
    this.pendingOpen = null;
    this.previewFailed.set(false);
    this.isConfirmingDiscard.set(false);
    this.themes.preview.set(null);
  }

  private async loadTokens(): Promise<void> {
    try {
      this.tokens.set(await this.api.getThemeTokens());
    } catch {
    }
  }

  private async refreshPreview(): Promise<void> {
    if (this.refreshing) {
      this.refreshAgain = true;
      return;
    }
    this.refreshing = true;
    try {
      do {
        this.refreshAgain = false;
        await this.requestPreview();
      } while (this.refreshAgain);
    } finally {
      this.refreshing = false;
    }
  }

  private async requestPreview(): Promise<void> {
    const requested = this.document();
    if (requested === null) return;
    const opened = this.opened;
    try {
      const response = await this.api.previewTheme({
        ...requested,
        id: PREVIEW_ID,
        name: requested.name.trim() || PREVIEW_ID,
      });
      const session = this.session();
      if (session === null || opened !== this.opened) return;
      this.previewFailed.set(!response.success);
      if (response.success && response.theme) {
        this.themes.preview.set({ theme: response.theme, fontFamily: response.fontFamily, mode: session.mode });
      }
    } catch {
      this.previewFailed.set(this.isOpen());
    }
  }

  private text(key: string): string {
    return this.localization.translateKey(key);
  }

  private showError(message: string): void {
    this.toasts.show(message, { variant: 'error' });
  }
}
