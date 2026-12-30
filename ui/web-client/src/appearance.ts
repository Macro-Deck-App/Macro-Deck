import {
  applyTheme,
  type HostTheme,
  isHostTheme,
  resolveThemeMode,
  supportsCustomProperties,
  type SystemFontFace,
  themeAccent,
  type ThemeAssets,
  ThemeMode,
  type UiFont,
} from '@macro-deck/runtime';
import { applyAccentStyles } from './accent-styles';

export type ResolvedTheme = 'light' | 'dark';

const STORAGE_KEY_MODE = 'md.appearance.themeMode';
const STORAGE_KEY_ACCENT = 'md.appearance.accentColor';
const STORAGE_KEY_FONT = 'md.appearance.fontFamily';
const STORAGE_KEY_THEME = 'md.appearance.theme';
const STORAGE_KEY_DEVICE_MODE = 'macro-deck.theme-mode';
const STORAGE_KEY_DEVICE_ACCENT = 'macro-deck.accent-color';

export const DEFAULT_THEME_MODE: ThemeMode = 'system';
export const DEFAULT_ACCENT_COLOR = '#2196F3';

function parseThemeMode(value: string | null): ThemeMode | null {
  return value === 'light' || value === 'dark' || value === 'system' ? value : null;
}

function store(key: string, value: string): void {
  try {
    window.localStorage.setItem(key, value);
  } catch {
    // Storage refused; the choice still applies until this page is reloaded.
  }
}

export class Appearance {
  private hostMode: ThemeMode = DEFAULT_THEME_MODE;
  private hostAccent = DEFAULT_ACCENT_COLOR;
  private theme: HostTheme | null = null;
  private deviceMode: ThemeMode | null = null;
  private deviceAccent: string | null = null;
  private font = '';
  private systemPrefersDark = true;
  private readonly listeners: Array<() => void> = [];
  private assets: ThemeAssets | undefined;
  private uiFont: UiFont | null = null;
  private fontFaces: readonly SystemFontFace[] | null = null;
  private loadFontFaces: (() => Promise<readonly SystemFontFace[]>) | null = null;
  private fontFileUrl: (faceId: string) => string = faceId => faceId;

  constructor() {
    this.restoreFromCache();
    this.watchSystemPreference();
    this.applyToDom();
  }

  useAssets(assets: ThemeAssets): void {
    this.assets = assets;
    this.applyToDom();
  }

  useUiFont(
    uiFont: UiFont,
    loadFaces: () => Promise<readonly SystemFontFace[]>,
    fileUrl: (faceId: string) => string,
  ): void {
    this.uiFont = uiFont;
    this.loadFontFaces = loadFaces;
    this.fontFileUrl = fileUrl;
    this.applyFont();
  }

  fontFamily(): string {
    return this.font;
  }

  themeMode(): ThemeMode {
    return this.deviceMode ?? this.hostMode;
  }

  accentColor(): string {
    return this.deviceAccent ?? this.hostAccent;
  }

  resolvedTheme(): ResolvedTheme {
    const mode = this.themeMode();
    const wanted = mode === 'system' ? (this.systemPrefersDark ? 'dark' : 'light') : mode;
    return resolveThemeMode(this.theme, wanted);
  }

  themeModeFixed(): boolean {
    return this.theme !== null && this.theme.modes.length === 1;
  }

  onChange(listener: () => void): () => void {
    this.listeners.push(listener);
    return () => {
      const at = this.listeners.indexOf(listener);
      if (at >= 0) this.listeners.splice(at, 1);
    };
  }

  setThemeMode(mode: ThemeMode): void {
    this.deviceMode = mode;
    store(STORAGE_KEY_DEVICE_MODE, mode);
    this.applyToDom();
  }

  setAccentColor(color: string): void {
    this.deviceAccent = color;
    store(STORAGE_KEY_DEVICE_ACCENT, color);
    this.applyToDom();
  }

  applyFromHost(mode: ThemeMode | undefined, accent: string | undefined, fontFamily?: string, theme?: unknown): void {
    this.hostMode = mode ?? DEFAULT_THEME_MODE;
    this.theme = isHostTheme(theme) ? theme : null;
    this.hostAccent = accent ?? themeAccent(this.theme, DEFAULT_ACCENT_COLOR);
    if (fontFamily !== undefined) this.font = fontFamily;
    this.cache();
    this.applyToDom();
  }

  private applyFont(): void {
    const uiFont = this.uiFont;
    if (uiFont === null) return;

    const load = this.loadFontFaces;
    if (this.font && this.fontFaces === null && load !== null) {
      this.loadFontFaces = null;
      load().then(
        faces => {
          this.fontFaces = faces;
          this.applyFont();
        },
        () => {
          this.loadFontFaces = load;
        });
    }
    uiFont.apply(this.font, this.fontFaces ?? [], this.fontFileUrl);
  }

  private cache(): void {
    try {
      window.localStorage.setItem(STORAGE_KEY_MODE, this.hostMode);
      window.localStorage.setItem(STORAGE_KEY_ACCENT, this.hostAccent);
      window.localStorage.setItem(STORAGE_KEY_FONT, this.font);
      if (this.theme === null) window.localStorage.removeItem(STORAGE_KEY_THEME);
      else window.localStorage.setItem(STORAGE_KEY_THEME, JSON.stringify(this.theme));
    } catch {
      // Storage refused; the theme still applies, it is just re-fetched on the next load.
    }
  }

  private restoreFromCache(): void {
    try {
      this.hostMode = parseThemeMode(window.localStorage.getItem(STORAGE_KEY_MODE)) ?? this.hostMode;
      this.hostAccent = window.localStorage.getItem(STORAGE_KEY_ACCENT) || this.hostAccent;
      this.font = window.localStorage.getItem(STORAGE_KEY_FONT) ?? '';
      this.deviceMode = parseThemeMode(window.localStorage.getItem(STORAGE_KEY_DEVICE_MODE));
      this.deviceAccent = window.localStorage.getItem(STORAGE_KEY_DEVICE_ACCENT) || null;
      const theme: unknown = JSON.parse(window.localStorage.getItem(STORAGE_KEY_THEME) ?? 'null');
      this.theme = isHostTheme(theme) ? theme : null;
    } catch {
      // No cache; the first paint uses the defaults and the host corrects it.
    }
  }

  private watchSystemPreference(): void {
    if (typeof window.matchMedia !== 'function') return;
    const query = window.matchMedia('(prefers-color-scheme: dark)');
    this.systemPrefersDark = query.matches;

    const onChange = () => {
      this.systemPrefersDark = query.matches;
      if (this.themeMode() === 'system') this.applyToDom();
    };

    // `addEventListener` on a MediaQueryList is Safari 14; the deprecated `addListener` is the one
    // the compatibility floor has.
    if (typeof query.addEventListener === 'function') query.addEventListener('change', onChange);
    else if (typeof query.addListener === 'function') query.addListener(onChange);
  }

  private applyToDom(): void {
    const root = document.documentElement;
    const theme = this.resolvedTheme();
    root.classList.remove('light');
    root.classList.remove('dark');
    root.classList.add(theme);
    const colors = applyTheme(root, this.theme, theme, this.accentColor(), this.assets);
    // The properties set above are inert on the compatibility floor, where the accent
    // colours have to arrive as rules instead.
    if (!supportsCustomProperties()) applyAccentStyles(document, colors);
    this.applyFont();

    for (let index = 0; index < this.listeners.length; index++) this.listeners[index]();
  }
}
