import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Observable, Subject } from 'rxjs';
import { ApiService, ConnectionState } from '../transport';
import { NARROW_THEME, resetThemedRoot } from '../../../testing/theme-test-support';
import { DEFAULT_ACCENT_COLOR, DEFAULT_THEME_MODE, ThemeService, UiFontService } from './theme.service';

describe('ThemeService', () => {
  let apiSpy: jasmine.SpyObj<ApiService>;
  let notifications: Map<string, Subject<unknown>>;
  let connectionState: ReturnType<typeof signal<ConnectionState>>;

  function resetAppearanceRoot(): void {
    localStorage.clear();
    resetThemedRoot();
  }

  afterEach(resetAppearanceRoot);

  beforeEach(() => {
    resetAppearanceRoot();

    notifications = new Map();
    connectionState = signal<ConnectionState>('disconnected');
    apiSpy = jasmine.createSpyObj<ApiService>('ApiService', [
      'getAppearanceSettings',
      'updateAppearanceSettings',
      'onNotification',
      'getSystemFonts',
      'getFontFileUrl',
      'getThemeAssetUrl',
    ], { connectionStateSignal: connectionState });
    apiSpy.getSystemFonts.and.resolveTo({
      faces: [{
        faceId: 'inter-400', family: 'Inter', weight: 400, width: 5, slant: 'upright', styleName: 'Regular',
        remoteRenderable: true,
      }],
    });
    apiSpy.getFontFileUrl.and.callFake(faceId => `http://host/api/system/fonts/${faceId}/file`);
    apiSpy.getAppearanceSettings.and.resolveTo({ themeMode: 'dark', accentColor: '#123456' });
    apiSpy.updateAppearanceSettings.and.resolveTo({ themeMode: 'light', accentColor: '#abcdef' });
    apiSpy.onNotification.and.callFake(<T>(method: string): Observable<T> => {
      let subject = notifications.get(method);
      if (!subject) {
        subject = new Subject<unknown>();
        notifications.set(method, subject);
      }
      return subject.asObservable() as Observable<T>;
    });

    TestBed.configureTestingModule({
      providers: [provideZonelessChangeDetection(), { provide: ApiService, useValue: apiSpy }],
    });
  });

  function create(): ThemeService {
    return TestBed.inject(ThemeService);
  }

  it('starts with the documented defaults', () => {
    const service = create();

    expect(service.themeMode()).toBe(DEFAULT_THEME_MODE);
    expect(service.accentColor()).toBe(DEFAULT_ACCENT_COLOR);
  });

  it('resolves explicit modes regardless of system preference', () => {
    const service = create();

    service.setThemeMode('light');
    expect(service.resolvedTheme()).toBe('light');

    service.setThemeMode('dark');
    expect(service.resolvedTheme()).toBe('dark');
  });

  it('applies the resolved theme class and accent variables to the document root', () => {
    const service = create();

    service.setThemeMode('dark');
    service.setAccentColor('#ff0000');
    TestBed.tick();

    const root = document.documentElement;
    expect(root.classList.contains('dark')).toBeTrue();
    expect(root.style.getPropertyValue('--color-accent')).toBe('#ff0000');
    expect(root.style.getPropertyValue('--color-accent-muted')).toContain('rgba(255, 0, 0');
  });

  it('hands the chosen theme and accent to the desktop shell for its own windows', () => {
    const setAppearance = jasmine.createSpy('setAppearance').and.resolveTo();
    window.macroDeckShell = { setAppearance } as unknown as NonNullable<Window['macroDeckShell']>;
    try {
      const service = create();

      service.setThemeMode('light');
      service.setAccentColor('#ff0000');
      TestBed.tick();

      expect(setAppearance).toHaveBeenCalledWith('light', '#ff0000');
    } finally {
      delete window.macroDeckShell;
    }
  });

  describe('with a theme from the host', () => {
    const themed = {
      themeMode: 'light', accentColor: '#007BFF', fontFamily: 'Tahoma', fontFamilyOverride: '',
      themeId: 'narrow', theme: NARROW_THEME,
    } as const;
    const read = (property: string) => document.documentElement.style.getPropertyValue(property);

    async function load(): Promise<ThemeService> {
      apiSpy.getAppearanceSettings.and.resolveTo(themed);
      const service = create();
      await service.loadFromHost();
      TestBed.tick();
      return service;
    }

    it('shows its values, and its one mode while keeping the wanted one', async () => {
      const service = await load();

      expect(read('--color-bg-navigation')).toBe('#202020');
      expect(read('--color-accent-hover')).toBe('#0a0b0c');
      expect(document.documentElement.classList).toContain('dark');
      expect(service.themeMode()).toBe('light');
      expect(service.themeModeFixed()).toBeTrue();
    });

    it('paints it from the cache before the host answers', async () => {
      await load();
      resetThemedRoot();
      TestBed.resetTestingModule();
      TestBed.configureTestingModule({
        providers: [provideZonelessChangeDetection(), { provide: ApiService, useValue: apiSpy }],
      });

      create();
      TestBed.tick();

      expect(read('--color-bg-navigation')).toBe('#202020');
    });

    it('drops every value of it once the host sends a theme that cannot be read', async () => {
      await load();

      notifications.get('AppearanceChangedEvent')!
        .next({ themeMode: 'dark', accentColor: '#2196F3', theme: { id: 'broken' } });
      TestBed.tick();

      expect(read('--color-bg-navigation')).toBe('');
      expect(read('--radius-sm')).toBe('');
      expect(read('--color-accent')).toBe('#2196F3');
    });

    it('does not save the font of the theme as the font of the user', async () => {
      const service = await load();

      service.setThemeMode('dark');

      expect(service.fontFamily()).toBe('Tahoma');
      expect(apiSpy.updateAppearanceSettings).toHaveBeenCalledWith(jasmine.objectContaining({ fontFamily: '' }));
    });

    it('applies a picked theme as soon as the host has accepted it', async () => {
      const service = create();
      apiSpy.updateAppearanceSettings.and.resolveTo(themed);

      await service.selectTheme('narrow');
      TestBed.tick();

      expect(apiSpy.updateAppearanceSettings).toHaveBeenCalledWith(jasmine.objectContaining({ themeId: 'narrow' }));
      expect(read('--color-bg-navigation')).toBe('#202020');
    });

    it('never sends the accent a theme had before it was edited as the user\'s own', async () => {
      const service = await load();
      apiSpy.getAppearanceSettings.and.resolveTo({ ...themed, accentColor: '#00ff00' });
      apiSpy.updateAppearanceSettings.and.resolveTo({ ...themed, accentColor: '#00ff00' });

      await service.selectTheme('narrow');

      expect(apiSpy.updateAppearanceSettings.calls.mostRecent().args[0].accentColor).toBe('#00ff00');
    });

    it('gives the desktop shell the mode that is shown when the theme has only one', async () => {
      const setAppearance = jasmine.createSpy('setAppearance').and.resolveTo();
      window.macroDeckShell = { setAppearance } as unknown as NonNullable<Window['macroDeckShell']>;
      try {
        await load();

        expect(setAppearance.calls.mostRecent().args).toEqual(['dark', '#007BFF']);
      } finally {
        delete window.macroDeckShell;
      }
    });
  });

  it('writes nothing that rescales the root font size', () => {
    const service = create();

    service.setThemeMode('dark');
    service.setAccentColor('#ff0000');
    TestBed.tick();

    expect(document.documentElement.style.getPropertyValue('--ui-scale')).toBe('');
    expect(document.documentElement.style.fontSize).toBe('');
  });

  it('persists changes to the host', () => {
    const service = create();

    service.setAccentColor('#00ff00');

    expect(apiSpy.updateAppearanceSettings).toHaveBeenCalledWith(
      jasmine.objectContaining({ accentColor: '#00ff00' })
    );
  });

  it('reconciles with the host on load', async () => {
    const service = create();

    await service.loadFromHost();

    expect(apiSpy.getAppearanceSettings).toHaveBeenCalled();
    expect(service.themeMode()).toBe('dark');
    expect(service.accentColor()).toBe('#123456');
  });

  it('applies a pushed appearance change live without persisting it back', () => {
    const service = create();

    notifications.get('AppearanceChangedEvent')!.next({ themeMode: 'light', accentColor: '#abcdef' });

    expect(service.themeMode()).toBe('light');
    expect(service.accentColor()).toBe('#abcdef');
    // Applying a host push must not trigger another save (which would loop back to the host).
    expect(apiSpy.updateAppearanceSettings).not.toHaveBeenCalled();
  });

  it('switches the whole UI to a pushed global font and back', () => {
    const service = create();

    notifications.get('AppearanceChangedEvent')!.next({ themeMode: 'dark', accentColor: '#abcdef', fontFamily: 'Inter' });
    TestBed.tick();
    expect(document.documentElement.style.getPropertyValue('--font-sans')).toContain('"Inter"');
    expect(service.fontFamily()).toBe('Inter');

    notifications.get('AppearanceChangedEvent')!.next({ themeMode: 'dark', accentColor: '#abcdef', fontFamily: '' });
    TestBed.tick();
    expect(document.documentElement.style.getPropertyValue('--font-sans')).toBe('');
  });

  it('never renders the app interface in an imported font', async () => {
    apiSpy.getSystemFonts.and.resolveTo({
      faces: [
        {
          faceId: 'inter-400', family: 'Inter', weight: 400, width: 5, slant: 'upright', styleName: 'Regular',
          remoteRenderable: true,
        },
        {
          faceId: 'inter-imported-700', family: 'Inter', weight: 700, width: 5, slant: 'upright', styleName: 'Bold',
          remoteRenderable: true, userImported: true,
        },
      ],
    });
    const service = create();

    service.setFontFamily('Inter');
    TestBed.tick();
    await Promise.resolve();
    await Promise.resolve();
    TestBed.tick();

    const requested = apiSpy.getFontFileUrl.calls.allArgs().map(args => args[0]);
    expect(requested).toContain('inter-400');
    expect(requested).not.toContain('inter-imported-700');
  });

  it('tells the renderers the UI font changed, so fitted text measures again', () => {
    const service = create();
    const uiFonts = TestBed.inject(UiFontService);
    TestBed.tick();
    const before = uiFonts.version();

    service.setFontFamily('Inter');
    TestBed.tick();

    expect(uiFonts.version()).toBeGreaterThan(before);
  });

  it('persists the chosen global font to the host', () => {
    const service = create();

    service.setFontFamily('Inter');

    expect(apiSpy.updateAppearanceSettings).toHaveBeenCalledWith(jasmine.objectContaining({ fontFamily: 'Inter' }));
  });

  it('keeps the font when a host that does not know the setting answers', async () => {
    const service = create();
    service.setFontFamily('Inter');

    await service.loadFromHost();

    expect(service.fontFamily()).toBe('Inter');
  });

  it('does not touch the stored font before the host has said what it is', () => {
    localStorage.setItem('md.appearance.fontFamily', 'Inter');
    const service = create();

    service.setThemeMode('light');

    expect(apiSpy.updateAppearanceSettings.calls.mostRecent().args[0].fontFamily).toBeUndefined();
  });

  it('restores cached values for an instant pre-connection paint', () => {
    localStorage.setItem('md.appearance.themeMode', 'light');
    localStorage.setItem('md.appearance.accentColor', '#abcabc');

    const service = create();

    expect(service.themeMode()).toBe('light');
    expect(service.accentColor()).toBe('#abcabc');
  });

  it('asks the host for a picture of the theme again once the connection is back', () => {
    const file = `${'a'.repeat(64)}.png`;
    const requested: { src: string; onerror: (() => void) | null }[] = [];
    spyOn(window, 'Image').and.callFake(function (this: object) {
      requested.push(this as never);
    } as never);
    apiSpy.getThemeAssetUrl.and.callFake(name => `http://host/${name}`);
    apiSpy.getAppearanceSettings.and.rejectWith(new Error('offline'));
    const service = create();
    service.theme.set({ ...NARROW_THEME, icons: { play: file } });
    TestBed.tick();
    expect(requested.map(image => image.src)).toEqual([`http://host/${file}`]);
    requested[0].onerror!();

    connectionState.set('connected');
    TestBed.tick();

    expect(requested.length).toBe(2);
  });

  it('reads the host colours again whenever the connection comes up', async () => {
    const service = create();
    await Promise.resolve();
    apiSpy.getAppearanceSettings.calls.reset();
    apiSpy.getAppearanceSettings.and.resolveTo({ themeMode: 'light', accentColor: '#abcdef' });

    connectionState.set('connected');
    TestBed.tick();
    await Promise.resolve();

    expect(apiSpy.getAppearanceSettings).toHaveBeenCalled();
    expect(service.accentColor()).toBe('#abcdef');
  });

  it('falls back to addListener when MediaQueryList is not an EventTarget (legacy WebKit)', () => {
    const addListener = jasmine.createSpy('addListener');
    const legacyQuery = { matches: true, addListener } as unknown as MediaQueryList;
    spyOn(window, 'matchMedia').and.returnValue(legacyQuery);

    const service = create();

    expect(addListener).toHaveBeenCalledTimes(1);
    expect(service.resolvedTheme()).toBe('dark');

    const onChange = addListener.calls.mostRecent().args[0] as (event: MediaQueryListEvent) => void;
    onChange({ matches: false } as MediaQueryListEvent);
    expect(service.resolvedTheme()).toBe('light');
  });

  describe('preview', () => {
    const stored = { ...NARROW_THEME, id: 'stored' };
    const draft = {
      ...NARROW_THEME,
      id: 'preview',
      layout: {},
      accent: { default: { color: '#ff8800', opacity: 1 } },
      variants: { dark: { colors: { 'background.navigation': { color: '#010203', opacity: 1 } }, elevation: {} } },
    };
    const read = (name: string) => document.documentElement.style.getPropertyValue(name);

    it('draws the draft with its own accent and font, without storing any of it', () => {
      const service = create();
      service.theme.set(stored);
      service.setAccentColor('#00ff00');
      TestBed.tick();
      const cached = JSON.stringify({ ...localStorage });

      service.preview.set({ theme: draft, fontFamily: 'Inter', mode: 'dark' });
      TestBed.tick();

      expect(read('--color-bg-navigation')).toBe('#010203');
      expect(read('--color-accent')).toBe('#ff8800');
      expect(read('--font-sans')).toContain('Inter');
      expect(service.navigationRail()).toBeFalse();
      expect(JSON.stringify({ ...localStorage })).toBe(cached);
      expect(service.theme()).toEqual(stored);
    });

    it('returns to the stored theme and the own accent when the preview ends', () => {
      const service = create();
      service.theme.set(stored);
      service.setAccentColor('#00ff00');
      service.preview.set({ theme: draft, fontFamily: 'Inter', mode: 'dark' });
      TestBed.tick();

      service.preview.set(null);
      TestBed.tick();

      expect(read('--color-bg-navigation')).toBe('#202020');
      expect(read('--color-accent')).toBe('#00ff00');
      expect(service.navigationRail()).toBeTrue();
    });
  });
});
