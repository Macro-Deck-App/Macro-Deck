import { Injectable, computed, effect, inject, signal } from '@angular/core';
import {
  type AppearanceChangedEvent,
  applyTheme,
  type HostTheme,
  isColorReference,
  isHostTheme,
  NAVIGATION_RAIL,
  resolveThemeMode,
  type SystemFontFace,
  themeAccent,
  ThemeAssets,
  type ThemeMode,
  UiFont,
} from '@macro-deck/runtime';
import { ApiService } from '../transport';

export type ResolvedTheme = 'light' | 'dark';

export interface ThemePreview {
  theme: HostTheme;
  fontFamily: string;
  mode: ResolvedTheme;
}

const STORAGE_KEY_MODE = 'md.appearance.themeMode';
const STORAGE_KEY_ACCENT = 'md.appearance.accentColor';
const STORAGE_KEY_FONT = 'md.appearance.fontFamily';
const STORAGE_KEY_THEME = 'md.appearance.theme';

export const DEFAULT_THEME_MODE: ThemeMode = 'system';
export const DEFAULT_ACCENT_COLOR = '#2196F3';

function readCachedTheme(): HostTheme | null {
  try {
    const theme: unknown = JSON.parse(localStorage.getItem(STORAGE_KEY_THEME) ?? 'null');
    return isHostTheme(theme) ? theme : null;
  } catch {
    return null;
  }
}

@Injectable({ providedIn: 'root' })
export class UiFontService {
  readonly font = new UiFont();
  readonly version = signal<number>(0);

  constructor() {
    this.font.onChange(() => this.version.update(version => version + 1));
  }
}

@Injectable({ providedIn: 'root' })
export class ThemeService {
  private readonly api = inject(ApiService);

  readonly themeMode = signal<ThemeMode>(DEFAULT_THEME_MODE);
  readonly accentColor = signal<string>(DEFAULT_ACCENT_COLOR);
  readonly accentColorSource = signal<string | null>(null);
  readonly accentEditorValue = computed(() => this.accentColorSource() ?? this.accentColor());
  readonly fontFamily = signal<string>('');
  readonly fontFamilyOverride = signal<string>('');
  readonly theme = signal<HostTheme | null>(null);
  readonly defaultAccentColor = computed(() => themeAccent(this.theme(), DEFAULT_ACCENT_COLOR));
  readonly themeModeFixed = computed(() => this.theme()?.modes.length === 1);
  readonly themeNamesFont = computed(() => (this.theme()?.typography.fontFamilies.length ?? 0) > 0);
  readonly preview = signal<ThemePreview | null>(null);
  readonly activeTheme = computed(() => this.preview()?.theme ?? this.theme());
  readonly navigationRail = computed(() => this.activeTheme()?.layout['navigation'] === NAVIGATION_RAIL);

  private readonly systemPrefersDark = signal<boolean>(true);
  private readonly uiFonts = inject(UiFontService);
  private readonly fontFaces = signal<readonly SystemFontFace[] | null>(null);
  private readonly assets = new ThemeAssets(file => this.api.getThemeAssetUrl(file));
  private fontFacesRequested = false;
  private fontOverrideKnown = false;

  readonly resolvedTheme = computed<ResolvedTheme>(() => {
    const preview = this.preview();
    return preview === null ? this.storedMode() : resolveThemeMode(preview.theme, preview.mode);
  });

  private readonly storedMode = computed<ResolvedTheme>(() => {
    const mode = this.themeMode();
    const wanted = mode === 'system' ? (this.systemPrefersDark() ? 'dark' : 'light') : mode;
    return resolveThemeMode(this.theme(), wanted);
  });

  constructor() {
    this.restoreFromCache();
    this.watchSystemPreference();

    effect(() => {
      const preview = this.preview();
      const accent = preview === null
        ? this.accentColor()
        : themeAccent(preview.theme, DEFAULT_ACCENT_COLOR);
      this.applyToDom(this.activeTheme(), this.resolvedTheme(), accent);
    });

    effect(() => {
      const accent = this.accentColor();
      const theme = this.theme();
      localStorage.setItem(STORAGE_KEY_MODE, this.themeMode());
      localStorage.setItem(STORAGE_KEY_ACCENT, accent);
      if (theme === null) localStorage.removeItem(STORAGE_KEY_THEME);
      else localStorage.setItem(STORAGE_KEY_THEME, JSON.stringify(theme));
      const shellMode = this.themeModeFixed() ? this.storedMode() : this.themeMode();
      void window.macroDeckShell?.setAppearance?.(shellMode, accent)?.catch(() => undefined);
    });

    effect(() => {
      const family = this.preview()?.fontFamily ?? this.fontFamily();
      const faces = this.fontFaces();
      localStorage.setItem(STORAGE_KEY_FONT, this.fontFamily());
      if (family && faces === null) this.requestFontFaces();
      this.uiFonts.font.apply(family, faces ?? [], faceId => this.api.getFontFileUrl(faceId));
    });

    this.api
      .onNotification<AppearanceChangedEvent>('AppearanceChangedEvent')
      .subscribe(evt => this.applyServerSettings(evt));

    // The one load during startup can land before there is a session to answer it, and it fails
    // quietly when it does - leaving the deck on its cached colours for the rest of the visit. Every
    // arrival at a live connection re-asks, which also picks up a change pushed while it was down.
    effect(() => {
      if (this.api.connectionStateSignal() !== 'connected') return;
      this.assets.retry();
      void this.loadFromHost();
    });
  }

  async loadFromHost(): Promise<void> {
    try {
      this.applyServerSettings(await this.api.getAppearanceSettings());
    } catch {
    }
  }

  private applyServerSettings(settings: Partial<AppearanceChangedEvent>): void {
    const theme = isHostTheme(settings.theme) ? settings.theme : null;
    this.theme.set(theme);
    this.themeMode.set(settings.themeMode ?? DEFAULT_THEME_MODE);
    this.accentColor.set(settings.accentColor ?? themeAccent(theme, DEFAULT_ACCENT_COLOR));
    this.accentColorSource.set(settings.accentColorSource || null);
    if (settings.fontFamily !== undefined) {
      this.fontFamily.set(settings.fontFamily);
      this.fontFamilyOverride.set(settings.fontFamilyOverride ?? settings.fontFamily);
      this.fontOverrideKnown = true;
    }
  }

  setFontFamily(family: string): void {
    this.fontFamilyOverride.set(family);
    this.fontOverrideKnown = true;
    if (family || !this.themeNamesFont()) this.fontFamily.set(family);
    void this.persist();
  }

  // The update carries the accent, and a stale theme accent would be stored as the user's own choice.
  async selectTheme(themeId: string): Promise<boolean> {
    try {
      this.applyServerSettings(await this.api.getAppearanceSettings());
    } catch {
      return false;
    }
    return (await this.persist(undefined, themeId)) && this.theme()?.id === themeId;
  }

  private requestFontFaces(): void {
    if (this.fontFacesRequested) return;
    this.fontFacesRequested = true;
    this.api.getSystemFonts().then(
      response => this.fontFaces.set((response.faces ?? []).filter(face => !face.userImported)),
      () => {
        this.fontFacesRequested = false;
      });
  }

  setThemeMode(mode: ThemeMode): void {
    this.themeMode.set(mode);
    void this.persist();
  }

  setAccentColor(color: string): void {
    if (isColorReference(color)) {
      this.accentColorSource.set(color);
    } else {
      this.accentColor.set(color);
      this.accentColorSource.set(null);
    }
    void this.persist(color);
  }

  // A source-less update keeps a stored reference only while the colour is unchanged, so an explicit
  // pick always carries its source; a literal one detaches the reference.
  private async persist(
    accentColorSource: string | undefined = this.accentColorSource() ?? undefined,
    themeId?: string,
  ): Promise<boolean> {
    try {
      const response = await this.api.updateAppearanceSettings({
        themeMode: this.themeMode(),
        accentColor: this.accentColor(),
        accentColorSource,
        ...(this.fontOverrideKnown ? { fontFamily: this.fontFamilyOverride() } : {}),
        ...(themeId === undefined ? {} : { themeId }),
      });
      if (response && themeId !== undefined) {
        this.applyServerSettings(response);
        return true;
      }
      if (response?.accentColor && isColorReference(accentColorSource) && this.accentColorSource() === accentColorSource) {
        this.accentColor.set(response.accentColor);
      }
    } catch {
    }
    return false;
  }

  private restoreFromCache(): void {
    const cachedMode = localStorage.getItem(STORAGE_KEY_MODE) as ThemeMode | null;
    const cachedAccent = localStorage.getItem(STORAGE_KEY_ACCENT);
    if (cachedMode === 'light' || cachedMode === 'dark' || cachedMode === 'system') {
      this.themeMode.set(cachedMode);
    }
    if (cachedAccent) {
      this.accentColor.set(cachedAccent);
    }
    this.fontFamily.set(localStorage.getItem(STORAGE_KEY_FONT) ?? '');
    this.theme.set(readCachedTheme());
  }

  private watchSystemPreference(): void {
    const query = window.matchMedia('(prefers-color-scheme: dark)');
    this.systemPrefersDark.set(query.matches);
    const onChange = (event: MediaQueryListEvent) => this.systemPrefersDark.set(event.matches);
    if (typeof query.addEventListener === 'function') {
      query.addEventListener('change', onChange);
    } else {
      query.addListener(onChange);
    }
  }

  private applyToDom(theme: HostTheme | null, mode: ResolvedTheme, accent: string): void {
    const root = document.documentElement;
    root.classList.remove('light', 'dark');
    root.classList.add(mode);
    applyTheme(root, theme, mode, accent, this.assets);
  }
}
