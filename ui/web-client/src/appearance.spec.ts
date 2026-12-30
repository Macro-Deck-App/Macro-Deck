import {
  type HostTheme,
  setCustomPropertySupportForTesting,
  type SystemFontFace,
  UiFont,
  type UiFontBackend,
} from '@macro-deck/runtime';
import { Appearance, DEFAULT_ACCENT_COLOR } from './appearance';
import { RenderingModeStore, SIMPLE_RENDERING_CLASS } from './rendering-mode';

describe('appearance', () => {
  let matchMediaStub: (query: string) => MediaQueryList;
  let prefersDark: boolean;

  beforeEach(() => {
    window.localStorage.clear();
    document.documentElement.className = '';
    prefersDark = true;
    matchMediaStub = () => ({
      matches: prefersDark,
      addEventListener: () => undefined,
      addListener: () => undefined,
    }) as unknown as MediaQueryList;
    (window as unknown as { matchMedia: unknown }).matchMedia = matchMediaStub;
  });

  const theme = () => (document.documentElement.classList.contains('dark') ? 'dark' : 'light');

  it('resolves system against the device preference and a named mode against itself', () => {
    prefersDark = false;
    const appearance = new Appearance();
    expect(appearance.resolvedTheme()).toBe('light');

    appearance.setThemeMode('dark');
    expect(appearance.resolvedTheme()).toBe('dark');
    expect(theme()).toBe('dark');

    appearance.setThemeMode('light');
    expect(theme()).toBe('light');
  });

  it('paints the first frame in the theme this device was last in', () => {
    prefersDark = true;
    new Appearance().setThemeMode('light');

    document.documentElement.className = '';
    // A fresh load, before the host has answered: flashing dark and correcting to light is exactly
    // what the cache exists to prevent.
    new Appearance();

    expect(theme()).toBe('light');
  });

  it('keeps the theme chosen on this device across a reload and whatever the host reports', () => {
    new Appearance().setThemeMode('light');

    const reloaded = new Appearance();
    reloaded.applyFromHost('dark', '#ff0000');

    expect(reloaded.themeMode()).toBe('light');
    expect(theme()).toBe('light');
    expect(new Appearance().themeMode()).toBe('light');
  });

  it('follows the host appearance on a device that has not chosen its own', () => {
    const appearance = new Appearance();

    appearance.applyFromHost('light', '#ff0000');

    expect(appearance.themeMode()).toBe('light');
    expect(appearance.accentColor()).toBe('#ff0000');
    expect(theme()).toBe('light');

    document.documentElement.className = '';
    const reloaded = new Appearance();
    expect(theme()).toBe('light');
    reloaded.applyFromHost('dark', '#00ff00');
    expect(theme()).toBe('dark');
  });

  it('keeps the accent chosen on this device over the host accent', () => {
    new Appearance().setAccentColor('#804020');

    const reloaded = new Appearance();
    reloaded.applyFromHost('system', '#ff0000');

    expect(reloaded.accentColor()).toBe('#804020');
    expect(document.documentElement.style.getPropertyValue('--color-accent')).toBe('#804020');
  });

  it('follows the device preference again once this device picks system', () => {
    prefersDark = false;
    const appearance = new Appearance();
    appearance.setThemeMode('dark');
    appearance.setThemeMode('system');

    appearance.applyFromHost('dark', undefined);

    expect(new Appearance().themeMode()).toBe('system');
    expect(theme()).toBe('light');
  });

  it('derives the accent hover and muted variants from the accent itself', () => {
    const appearance = new Appearance();
    appearance.setAccentColor('#804020');

    const root = document.documentElement;
    expect(root.style.getPropertyValue('--color-accent')).toBe('#804020');
    // Hover is the accent darkened, muted is the accent at low alpha - both have to move with it, or
    // a custom accent leaves the default blue showing through on every hover.
    expect(root.style.getPropertyValue('--color-accent-hover')).toBe('#66331a');
    expect(root.style.getPropertyValue('--color-accent-muted')).toBe('rgba(128, 64, 32, 0.15)');
  });

  it('keeps an unparseable accent rather than painting the deck a wrong colour', () => {
    const appearance = new Appearance();
    appearance.setAccentColor('not-a-colour');

    expect(document.documentElement.style.getPropertyValue('--color-accent-hover')).toBe('not-a-colour');
  });

  it('starts from the default accent when nothing is cached', () => {
    expect(new Appearance().accentColor()).toBe(DEFAULT_ACCENT_COLOR);
  });

  describe('a theme from the host', () => {
    const narrow: HostTheme = {
      schemaVersion: 1,
      id: 'narrow',
      name: 'Narrow',
      author: '',
      modes: ['dark'],
      layout: { navigation: 'rail' },
      typography: { fontFamilies: ['Tahoma'] },
      accent: { default: { color: '#007bff', opacity: 1 }, hover: { color: '#0a0b0c', opacity: 1 } },
      metrics: { 'navigation.collapsedWidth': 59, 'radius.small': 8 },
      variants: { dark: { colors: { 'background.navigation': { color: '#202020', opacity: 1 } }, elevation: {} } },
    };
    const read = (property: string) => document.documentElement.style.getPropertyValue(property);

    beforeEach(() => document.documentElement.removeAttribute('style'));

    it('shows its only mode, whatever this device picked, and picks up the choice again afterwards', () => {
      const appearance = new Appearance();
      appearance.setThemeMode('light');

      appearance.applyFromHost('light', '#007BFF', '', narrow);
      expect(theme()).toBe('dark');
      expect(appearance.themeModeFixed()).toBe(true);
      expect(read('--color-bg-navigation')).toBe('#202020');
      expect(read('--color-accent-hover')).toBe('#0a0b0c');

      appearance.applyFromHost('dark', '#2196F3', '');
      expect(theme()).toBe('light');
      expect(appearance.themeModeFixed()).toBe(false);
      expect(read('--color-bg-navigation')).toBe('');
    });

    it('hands the theme and the shown mode to the pictures, also when it was painted before them', () => {
      const appearance = new Appearance();
      appearance.applyFromHost('light', '#007BFF', '', narrow);
      const used: unknown[] = [];

      appearance.useAssets({ use: (_root: HTMLElement, shown: unknown, mode: string) => used.push([shown, mode]) } as never);
      appearance.applyFromHost('light', '#007BFF', '');

      expect(used).toEqual([[narrow, 'dark'], [null, 'light']]);
    });

    it('keeps the accent chosen on this device', () => {
      const appearance = new Appearance();
      appearance.setAccentColor('#804020');

      appearance.applyFromHost('dark', '#007BFF', '', narrow);

      expect(read('--color-accent')).toBe('#804020');
      expect(read('--color-accent-hover')).toBe('#66331a');
    });

    it('is painted from the cache, unless the cache is damaged', () => {
      new Appearance().applyFromHost('dark', '#007BFF', '', narrow);
      document.documentElement.removeAttribute('style');
      new Appearance();
      expect(read('--radius-sm')).toBe('0.5rem');

      window.localStorage.setItem('md.appearance.theme', '{"id":');
      document.documentElement.removeAttribute('style');
      new Appearance();
      expect(read('--radius-sm')).toBe('');
      expect(theme()).toBe('dark');
    });
  });

  describe('global font', () => {
    const inter: SystemFontFace = {
      faceId: 'inter-400', family: 'Inter', weight: 400, width: 5, slant: 'upright', styleName: 'Regular',
      remoteRenderable: true,
    };
    const added: unknown[] = [];
    const backend: UiFontBackend = {
      create: (family, source) => ({ family, source }),
      add: face => added.push(face),
      remove: face => added.splice(added.indexOf(face), 1),
      onLoadingDone: () => undefined,
    };

    beforeEach(() => {
      added.length = 0;
      setCustomPropertySupportForTesting(true);
    });

    afterEach(() => {
      setCustomPropertySupportForTesting(null);
      document.documentElement.style.removeProperty('--font-sans');
    });

    const withFont = () => {
      const appearance = new Appearance();
      appearance.useUiFont(new UiFont(document.documentElement, backend), () => Promise.resolve([inter]),
        faceId => `http://host/api/system/fonts/${faceId}/file`);
      return appearance;
    };
    const fontSans = () => document.documentElement.style.getPropertyValue('--font-sans');

    it('uses the host font and downloads its faces from the host', async () => {
      const appearance = withFont();

      appearance.applyFromHost('dark', '#ff0000', 'Inter');
      await Promise.resolve();

      expect(fontSans()).toContain('"Inter"');
      expect(added).toEqual([{ family: 'MacroDeckUiFont', source: 'url(http://host/api/system/fonts/inter-400/file)' }]);
    });

    it('returns to the system font when the host clears it', () => {
      const appearance = withFont();
      appearance.applyFromHost('dark', '#ff0000', 'Inter');

      appearance.applyFromHost('dark', '#ff0000', '');

      expect(fontSans()).toBe('');
    });

    it('keeps the font when a host that does not know the setting answers', () => {
      const appearance = withFont();
      appearance.applyFromHost('dark', '#ff0000', 'Inter');

      appearance.applyFromHost('light', '#ff0000', undefined);

      expect(appearance.fontFamily()).toBe('Inter');
      expect(fontSans()).toContain('"Inter"');
    });

    it('paints the first frame in the font this device last showed', () => {
      withFont().applyFromHost('dark', '#ff0000', 'Inter');
      document.documentElement.style.removeProperty('--font-sans');

      withFont();

      expect(fontSans()).toContain('"Inter"');
    });
  });
});

describe('rendering mode', () => {
  beforeEach(() => {
    window.localStorage.clear();
    document.documentElement.className = '';
  });

  it('marks the document so one rule can simplify every widget at once', () => {
    const store = new RenderingModeStore();
    expect(document.documentElement.classList.contains(SIMPLE_RENDERING_CLASS)).toBeFalse();

    store.set('simple');
    expect(store.simple()).toBeTrue();
    expect(document.documentElement.classList.contains(SIMPLE_RENDERING_CLASS)).toBeTrue();

    store.set('standard');
    expect(document.documentElement.classList.contains(SIMPLE_RENDERING_CLASS)).toBeFalse();
  });

  it('remembers the choice on this device, because it is the device that is slow', () => {
    new RenderingModeStore().set('simple');

    document.documentElement.className = '';
    expect(new RenderingModeStore().simple()).toBeTrue();
  });

  it('tells its listeners, so a deck already on screen is repainted', () => {
    const store = new RenderingModeStore();
    let changes = 0;
    store.onChange(() => { changes++; });

    store.set('simple');
    expect(changes).toBe(1);

    // Setting the mode it is already in is not a change and must not repaint the deck.
    store.set('simple');
    expect(changes).toBe(1);
  });
});
