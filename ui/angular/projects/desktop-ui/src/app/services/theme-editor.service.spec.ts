import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import type { GetThemeResponse, HostTheme, PreviewThemeResponse, ThemeDocument } from '@macro-deck/runtime';
import { EMPTY } from 'rxjs';
import { ApiService, ConnectionState, ThemeService, ToastService } from '@shared';
import { provideLocalizationTesting } from '../../testing/localization-test-support';
import { NARROW_THEME, themeInfo } from '../../testing/theme-test-support';
import { SettingsModalService } from './settings-modal.service';
import { ThemeEditorService } from './theme-editor.service';

const TILE = ['variants', 'dark', 'colors', 'background.tile'];
const MINE: ThemeDocument = { schemaVersion: 1, id: 'mine', name: 'Mine', extends: 'macro-deck-2' };

function stored(document: ThemeDocument, builtIn = false): GetThemeResponse {
  return { builtIn, document, ignoredValues: [], theme: { ...NARROW_THEME, id: document.id }, fontFamily: '' };
}

const settle = () => new Promise(resolve => setTimeout(resolve));

describe('ThemeEditorService', () => {
  let api: jasmine.SpyObj<ApiService>;
  let connection: ReturnType<typeof signal<ConnectionState>>;
  let themes: {
    theme: ReturnType<typeof signal<HostTheme | null>>;
    preview: ReturnType<typeof signal<unknown>>;
    resolvedTheme: () => string;
    selectTheme: jasmine.Spy;
  };
  let toasts: jasmine.SpyObj<ToastService>;

  function create(): ThemeEditorService {
    TestBed.resetTestingModule();
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ...provideLocalizationTesting(),
        { provide: ApiService, useValue: api },
        { provide: ThemeService, useValue: themes },
        { provide: ToastService, useValue: toasts },
      ],
    });
    return TestBed.inject(ThemeEditorService);
  }

  async function open(action: (editor: ThemeEditorService) => Promise<void> = editor => editor.edit('mine')) {
    const editor = create();
    await action(editor);
    TestBed.tick();
    await settle();
    return editor;
  }

  beforeEach(() => {
    sessionStorage.removeItem('macro-deck.theme-editor');
    connection = signal<ConnectionState>('connected');
    api = jasmine.createSpyObj<ApiService>(
      'ApiService',
      ['getTheme', 'getThemeTokens', 'previewTheme', 'saveTheme', 'onNotification'],
      { connectionStateSignal: connection });
    api.onNotification.and.returnValue(EMPTY);
    api.getTheme.and.callFake(async id => id === 'mine'
      ? stored(MINE)
      : stored({ schemaVersion: 1, id, name: 'Macro Deck 3', metrics: { 'space.1': 4 } }, true));
    api.getThemeTokens.and.resolveTo({
      colors: [], accent: [], elevations: [], metrics: {}, layout: {}, derivedColors: {},
      icons: [], imageSlots: [], imageFits: [],
    });
    api.previewTheme.and.callFake(async document => ({
      success: true, theme: { ...NARROW_THEME, name: document.name }, fontFamily: '', ignoredValues: [],
    }));
    api.saveTheme.and.callFake(async document => ({
      success: true,
      theme: themeInfo({ id: document.id, name: document.name }),
      ignoredValues: [],
      replaced: false,
    }));
    themes = {
      theme: signal<HostTheme | null>({ ...NARROW_THEME, id: 'macro-deck-3' }),
      preview: signal<unknown>(null),
      resolvedTheme: () => 'dark',
      selectTheme: jasmine.createSpy('selectTheme').and.resolveTo(true),
    };
    toasts = jasmine.createSpyObj<ToastService>('ToastService', ['show']);
  });

  afterEach(() => sessionStorage.removeItem('macro-deck.theme-editor'));

  it('starts a new theme as an empty change of the built-in one in use, and closes the settings', async () => {
    const editor = create();
    const settings = TestBed.inject(SettingsModalService);
    settings.open();

    await editor.createFromActive();

    expect(editor.document()).toEqual({ schemaVersion: 1, id: '', name: 'My theme', extends: 'macro-deck-3' });
    expect(settings.isOpen()).toBeFalse();
  });

  it('shows a change on the host-resolved preview and leaves the stored theme alone', async () => {
    const editor = await open();

    editor.setValue(TILE, '#112233');
    TestBed.tick();
    await settle();

    expect(api.previewTheme.calls.mostRecent().args[0].variants).toEqual({ dark: { colors: { 'background.tile': '#112233' } } });
    expect(themes.preview()).not.toBeNull();
    expect(themes.theme()!.id).toBe('macro-deck-3');
    expect(api.saveTheme).not.toHaveBeenCalled();
  });

  it('previews a theme whose name is empty right now', async () => {
    const editor = await open();

    editor.setValue(['name'], '');
    TestBed.tick();
    await settle();

    expect(api.previewTheme.calls.mostRecent().args[0].name).not.toBe('');
    expect(editor.canSave()).toBeFalse();
  });

  it('undoes a drag on one value as one step and other changes one by one', async () => {
    const editor = await open();
    const start = editor.document();

    editor.setValue(TILE, '#000001');
    editor.setValue(TILE, '#000002');
    editor.setValue(TILE, '#000003');
    editor.setValue(['metrics', 'space.1'], 6);

    editor.undo();
    expect(editor.document()!.variants!.dark!.colors!['background.tile']).toBe('#000003');
    expect(editor.document()!.metrics).toBeUndefined();
    editor.undo();
    expect(editor.document()).toEqual(start);
    expect(editor.canUndo()).toBeFalse();

    editor.redo();
    editor.redo();
    expect(editor.document()!.metrics).toEqual({ 'space.1': 6 });
  });

  it('is not changed any more once a value is reset to what was saved', async () => {
    const editor = await open();

    editor.setValue(TILE, '#112233');
    expect(editor.isDirty()).toBeTrue();
    editor.clearValue(TILE);

    expect(editor.isDirty()).toBeFalse();
  });

  it('never shows an answer that belongs to a closed theme', async () => {
    let answer!: (response: PreviewThemeResponse) => void;
    api.previewTheme.and.returnValue(new Promise(resolve => { answer = resolve; }));
    const editor = await open();

    editor.close();
    answer({ success: true, theme: NARROW_THEME, fontFamily: '', ignoredValues: [] });
    await settle();

    expect(themes.preview()).toBeNull();
  });

  it('saves under a new id, uses the theme and only then ends the preview', async () => {
    const editor = await open(service => service.createFromActive());
    themes.selectTheme.and.callFake(async () => {
      expect(themes.preview()).not.toBeNull();
      return true;
    });

    await editor.save();

    const id = api.saveTheme.calls.mostRecent().args[0].id;
    expect(id).toMatch(/^my-theme-/);
    expect(themes.selectTheme).toHaveBeenCalledOnceWith(id);
    expect(themes.preview()).toBeNull();
    expect(editor.isOpen()).toBeFalse();
  });

  it('closes after saving a name with spaces around it', async () => {
    const editor = await open();
    editor.setValue(['name'], ' Sunset ');

    await editor.save();

    expect(api.saveTheme.calls.mostRecent().args[0].name).toBe('Sunset');
    expect(editor.isOpen()).toBeFalse();
  });

  it('keeps the name of a copy within what the host accepts', async () => {
    api.getTheme.and.resolveTo(stored({ ...MINE, name: 'x'.repeat(100) }));

    const editor = await open(service => service.duplicate('mine'));

    expect(editor.document()!.name.length).toBe(100);
  });

  it('only ever opens a copy of a theme from the Store, which an update would overwrite', async () => {
    api.getTheme.and.resolveTo({ ...stored(MINE), storePackageId: 'com.acme.midnight' });

    const document = (await open()).document()!;

    expect(document.id).toBe('');
    expect(document.name).not.toBe(MINE.name);
  });

  it('keeps the library picture of an edited theme but not in a copy, which will look different', async () => {
    api.getTheme.and.resolveTo(stored({ ...MINE, preview: 'shot.png' }));

    expect((await open()).document()!.preview).toBe('shot.png');
    expect((await open(service => service.duplicate('mine'))).document()!.preview).toBeUndefined();
  });

  it('keeps the editor open when the saved theme could not be applied, and lets the user retry', async () => {
    themes.selectTheme.and.resolveTo(false);
    const editor = await open();
    editor.setValue(TILE, '#112233');

    await editor.save();

    expect(editor.isOpen()).toBeTrue();
    expect(editor.isDirty()).toBeFalse();
    expect(editor.canSave()).toBeTrue();
    expect(toasts.show.calls.mostRecent().args[0]).toContain('could not be applied');
  });

  it('does not save a version the host would drop', async () => {
    const editor = await open();
    editor.setValue(['version'], '1.0');
    expect(editor.canSave()).toBeFalse();

    editor.setValue(['version'], '1.0.0');
    expect(editor.canSave()).toBeTrue();
  });

  it('names what was left out of the saved theme', async () => {
    const editor = await open();
    editor.setValue(['icons', 'play'], 'gone.png');
    api.saveTheme.and.resolveTo({
      success: true, theme: themeInfo(), ignoredValues: ['icons.play'], replaced: true,
    });

    await editor.save();

    expect(toasts.show.calls.mostRecent().args[0]).toContain('icons.play');
  });

  it('keeps the draft and says why when the host refuses or cannot be reached', async () => {
    const editor = await open();
    editor.setValue(TILE, '#112233');
    api.saveTheme.and.resolveTo({ success: false, error: { code: 'X', message: 'Refused' }, ignoredValues: [], replaced: false });

    await editor.save();
    expect(toasts.show).toHaveBeenCalledWith('Refused', { variant: 'error' });

    api.saveTheme.and.rejectWith(new Error('offline'));
    await editor.save();

    expect(editor.isDirty()).toBeTrue();
    expect(editor.isSaving()).toBeFalse();
    expect(themes.selectTheme).not.toHaveBeenCalled();
  });

  it('asks before changes are lost, on closing and on opening another theme', async () => {
    const editor = await open();
    editor.setValue(TILE, '#112233');

    editor.close();
    expect(editor.isConfirmingDiscard()).toBeTrue();
    editor.cancelDiscard();
    expect(editor.isDirty()).toBeTrue();

    await editor.createFromActive();
    expect(editor.document()!.name).toBe('Mine');
    expect(editor.isConfirmingDiscard()).toBeTrue();
    await editor.confirmDiscard();
    expect(editor.document()!.name).toBe('My theme');
  });

  it('comes back with the draft after the page reloaded, and previews it once the host is connected', async () => {
    const before = await open();
    before.setValue(TILE, '#112233');
    TestBed.tick();

    connection.set('disconnected');
    api.previewTheme.calls.reset();
    const after = create();
    TestBed.tick();
    expect(after.isDirty()).toBeTrue();
    expect(api.previewTheme).not.toHaveBeenCalled();

    connection.set('connected');
    TestBed.tick();
    await settle();
    expect(api.previewTheme.calls.mostRecent().args[0].variants).toEqual({ dark: { colors: { 'background.tile': '#112233' } } });

    await after.save();
    expect(api.saveTheme.calls.mostRecent().args[0].id).toBe('mine');
  });
});
