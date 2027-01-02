import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import type { ImportThemeResponse, ThemeInfo } from '@macro-deck/runtime';
import { Router } from '@angular/router';
import { ApiService, ThemeService, ToastService } from '@shared';
import { Subject } from 'rxjs';
import { provideLocalizationTesting } from '../../../../testing/localization-test-support';
import { NARROW_THEME, resetThemedRoot, themeInfo } from '../../../../testing/theme-test-support';
import { FileSaveService } from '../../../services/file-save.service';
import { ThemeEditorService } from '../../../services/theme-editor.service';
import { ThemesLibraryPageComponent } from './themes-library-page.component';

const PIXEL = 'data:image/gif;base64,R0lGODlhAQABAAAAACwAAAAAAQABAAA=';
const BUILT_IN = themeInfo({
  id: 'macro-deck-3', name: 'Macro Deck 3', author: 'Macro Deck', builtIn: true, previewColors: { dark: {}, light: {} },
});
const OWN = themeInfo({
  name: 'Sunset', author: 'Me', version: '1.0.0', description: 'Warm', previewColors: { dark: {} },
});

const FROM_STORE = themeInfo({
  id: 'store.com.acme.midnight', name: 'Midnight', author: 'Acme', version: '2.0.0', storePackageId: 'com.acme.midnight',
});

describe('ThemesLibraryPageComponent', () => {
  let fixture: ComponentFixture<ThemesLibraryPageComponent>;
  let api: jasmine.SpyObj<ApiService>;
  let changed: Subject<unknown>;
  let show: jasmine.Spy;

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function card(name: string): HTMLElement {
    return Array.from(fixture.nativeElement.querySelectorAll('.theme-card') as NodeListOf<HTMLElement>)
      .find(element => element.querySelector('.theme-name')!.textContent === name)!;
  }

  function press(name: string, action: string): void {
    card(name).querySelector<HTMLButtonElement>(`button[aria-label="${action}"]`)!.click();
    fixture.detectChanges();
  }

  async function importFile(response: Partial<ImportThemeResponse>): Promise<unknown[]> {
    api.importTheme.and.resolveTo({ success: true, ignoredValues: [], replaced: false, theme: OWN, ...response });
    const input = fixture.nativeElement.querySelector('input[type=file]') as HTMLInputElement;
    const transfer = new DataTransfer();
    transfer.items.add(new File(['x'], 'sunset.macroDeckTheme'));
    input.files = transfer.files;
    input.dispatchEvent(new Event('change'));
    await settle();
    return show.calls.mostRecent().args;
  }

  async function render(themes: ThemeInfo[] = [BUILT_IN, OWN]): Promise<void> {
    changed = new Subject();
    api = jasmine.createSpyObj<ApiService>('ApiService', [
      'getThemes', 'importTheme', 'exportTheme', 'deleteTheme', 'getAppearanceSettings', 'updateAppearanceSettings',
      'getSystemFonts', 'getThemeAssetUrl', 'onNotification', 'uninstallStoreExtension',
    ], { connectionStateSignal: signal('disconnected') });
    api.onNotification.and.callFake((type: string) =>
      (type === 'ThemesChangedEvent' ? changed : new Subject()) as never);
    api.getThemes.and.resolveTo({ themes });
    api.getThemeAssetUrl.and.returnValue(PIXEL);
    api.getAppearanceSettings.and.rejectWith(new Error('offline'));
    TestBed.configureTestingModule({
      imports: [ThemesLibraryPageComponent],
      providers: [
        provideZonelessChangeDetection(),
        ...provideLocalizationTesting(),
        { provide: ApiService, useValue: api },
      ],
    });
    TestBed.inject(ThemeService).theme.set({ ...NARROW_THEME, id: BUILT_IN.id });
    show = spyOn(TestBed.inject(ToastService), 'show');
    fixture = TestBed.createComponent(ThemesLibraryPageComponent);
    await settle();
  }

  afterEach(() => {
    TestBed.resetTestingModule();
    resetThemedRoot();
    localStorage.clear();
  });

  it('shows every theme with where it comes from and which one is in use', async () => {
    await render();

    expect(card('Macro Deck 3').textContent).toContain('In use');
    expect(card('Macro Deck 3').textContent).toContain('Included with Macro Deck');
    expect(card('Sunset').textContent).toContain('1.0.0');
    expect(card('Sunset').textContent).toContain('Warm');
    expect(card('Sunset').textContent).not.toContain('In use');
  });

  it('shows the picture of a theme, and the drawn preview without one or when it cannot be loaded', async () => {
    await render([BUILT_IN, { ...OWN, preview: 'shot.png' }]);
    const image = () => card('Sunset').querySelector<HTMLImageElement>('app-theme-swatch img');

    expect(image()!.getAttribute('src')).toBe(PIXEL);
    expect(card('Sunset').querySelector('.swatch')).toBeNull();
    expect(card('Macro Deck 3').querySelector('app-theme-swatch img')).toBeNull();
    expect(card('Macro Deck 3').querySelector('.swatch')).not.toBeNull();

    image()!.dispatchEvent(new Event('error'));
    await settle();

    expect(image()).toBeNull();
    expect(card('Sunset').querySelector('.swatch')).not.toBeNull();
  });

  it('draws the tiles of a preview square and inside it, for one mode and for both', async () => {
    const dark = themeInfo({ id: 'dark', name: 'Dark', previewColors: { dark: {} } });
    await render([BUILT_IN, dark]);

    for (const name of ['Macro Deck 3', 'Dark']) {
      card(name).style.width = '16rem';
      const swatch = card(name).querySelector('app-theme-swatch')!.getBoundingClientRect();
      const tiles = Array.from(card(name).querySelectorAll('.swatch-deck i')).map(tile => tile.getBoundingClientRect());

      expect(tiles.length).toBe(18);
      for (const tile of tiles) {
        expect(tile.width).withContext(name).toBeGreaterThan(8);
        expect(tile.width).withContext(name).toBeCloseTo(tile.height, 1);
        expect(tile.right).withContext(name).toBeLessThanOrEqual(swatch.right);
        expect(tile.bottom).withContext(name).toBeLessThanOrEqual(swatch.bottom);
      }
    }
  });

  it('marks only the default theme as the default', async () => {
    await render();

    expect(card('Macro Deck 3').querySelector('.theme-tag')!.textContent).toBe('Default');
    expect(card('Sunset').querySelector('.theme-tag')).toBeNull();
  });

  it('applies the theme that is picked', async () => {
    await render();
    const select = spyOn(TestBed.inject(ThemeService), 'selectTheme').and.resolveTo(true);

    Array.from(card('Sunset').querySelectorAll('button')).find(button => button.textContent!.trim() === 'Use')!.click();

    expect(select).toHaveBeenCalledOnceWith('mine');
  });

  it('offers only a copy of a theme that ships with Macro Deck', async () => {
    await render();
    const actions = (name: string) => Array.from(card(name).querySelectorAll('button[aria-label]'))
      .map(button => button.getAttribute('aria-label'));

    expect(actions('Macro Deck 3')).toEqual(['Duplicate']);
    expect(actions('Sunset')).toEqual(['Edit', 'Duplicate', 'Export', 'Delete']);
  });

  it('opens the editor for a new theme, an own one and a copy', async () => {
    await render();
    const editor = TestBed.inject(ThemeEditorService);
    const create = spyOn(editor, 'createFromActive');
    const edit = spyOn(editor, 'edit');
    const duplicate = spyOn(editor, 'duplicate');

    fixture.nativeElement.querySelector('.themes-header-actions shared-button[variant="primary"] button').click();
    press('Sunset', 'Edit');
    press('Macro Deck 3', 'Duplicate');

    expect(create).toHaveBeenCalledTimes(1);
    expect(edit).toHaveBeenCalledOnceWith('mine');
    expect(duplicate).toHaveBeenCalledOnceWith('macro-deck-3');
  });

  it('says whether an import added a theme, replaced one or dropped values', async () => {
    await render();

    expect(await importFile({})).toEqual(['The theme Sunset was imported.']);
    expect(await importFile({ replaced: true })).toEqual(['The theme Sunset was replaced.']);
    expect((await importFile({ ignoredValues: ['accent.default'] }))[0]).toContain('accent.default');
    expect(await importFile({ success: false, theme: null, error: { code: 'NotATheme', message: 'Not a theme' } }))
      .toEqual(['Not a theme', { variant: 'error' }]);
  });

  it('exports the package the host builds, under the name the host gives it', async () => {
    await render();
    const blob = new Blob(['zip']);
    api.exportTheme.and.resolveTo({ blob, fileName: 'Sunset.macroDeckTheme' });
    const save = spyOn(TestBed.inject(FileSaveService), 'save').and.resolveTo({ status: 'saved', viaDialog: false });

    press('Sunset', 'Export');
    await settle();

    expect(save).toHaveBeenCalledOnceWith(blob, 'Sunset.macroDeckTheme');
  });

  it('deletes a theme only after a confirmation', async () => {
    await render();
    api.deleteTheme.and.resolveTo({ success: true });

    press('Sunset', 'Delete');
    expect(api.deleteTheme).not.toHaveBeenCalled();
    api.getThemes.and.resolveTo({ themes: [BUILT_IN] });
    fixture.debugElement.query(By.css('shared-confirmation-modal')).triggerEventHandler('confirm');
    await settle();

    expect(api.deleteTheme).toHaveBeenCalledOnceWith('mine');
    expect(card('Sunset')).toBeUndefined();
  });

  it('offers a copy, the Store page and uninstalling for a theme from the Store', async () => {
    await render([BUILT_IN, FROM_STORE]);
    const navigate = spyOn(TestBed.inject(Router), 'navigate').and.resolveTo(true);

    expect(Array.from(card('Midnight').querySelectorAll('button[aria-label]')).map(button => button.getAttribute('aria-label')))
      .toEqual(['Duplicate', 'View in Store', 'Uninstall']);
    press('Midnight', 'View in Store');

    expect(navigate).toHaveBeenCalledOnceWith(['/store', 'Theme', 'com.acme.midnight']);
  });

  it('uninstalls a theme from the Store only after a confirmation and says when that fails', async () => {
    await render([BUILT_IN, FROM_STORE]);
    api.uninstallStoreExtension.and.resolveTo({ success: false, error: { code: 'OperationInProgress', message: '' } });

    press('Midnight', 'Uninstall');
    expect(api.uninstallStoreExtension).not.toHaveBeenCalled();
    fixture.debugElement.query(By.css('shared-confirmation-modal')).triggerEventHandler('confirm');
    await settle();

    expect(api.uninstallStoreExtension).toHaveBeenCalledOnceWith('Theme', 'com.acme.midnight');
    expect(api.deleteTheme).not.toHaveBeenCalled();
    expect(show.calls.mostRecent().args[1].variant).toBe('error');
  });

  it('follows a change made in another window', async () => {
    await render([BUILT_IN]);

    api.getThemes.and.resolveTo({ themes: [BUILT_IN, OWN] });
    changed.next({});
    await settle();

    expect(card('Sunset')).toBeDefined();
  });
});
