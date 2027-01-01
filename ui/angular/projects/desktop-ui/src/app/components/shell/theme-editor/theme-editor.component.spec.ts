import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import type { HostTheme, ThemeDocument } from '@macro-deck/runtime';
import { ApiService, InputComponent, ToastService } from '@shared';
import { ThemeEditorService } from '../../../services/theme-editor.service';
import { FakeColorPalette, provideColorPaletteTesting } from '../../../../testing/color-palette-test-support';
import { provideLocalizationTesting } from '../../../../testing/localization-test-support';
import { NARROW_THEME, resetThemedRoot, themeInfo } from '../../../../testing/theme-test-support';
import { ColorPickerComponent } from '../../forms/color-picker/color-picker.component';
import { ThemeEditorComponent } from './theme-editor.component';

const RESOLVED: HostTheme = {
  ...NARROW_THEME,
  modes: ['dark', 'light'],
  metrics: { 'radius.small': 8, 'weight.bold': 700 },
  variants: {
    dark: {
      colors: { 'background.secondary': { color: '#262626', opacity: 1 }, 'background.tile': { color: '#262626', opacity: 0.5 } },
      elevation: { small: [{ x: 0, y: 1, blur: 2, spread: 0, color: { color: '#000000', opacity: 0.5 } }] },
    },
    light: { colors: {}, elevation: {} },
  },
};

describe('ThemeEditorComponent', () => {
  let fixture: ComponentFixture<ThemeEditorComponent>;
  let editor: ThemeEditorService;
  let api: jasmine.SpyObj<ApiService>;

  function row(token: string): HTMLElement {
    return fixture.nativeElement.querySelector(`[data-token="${token}"]`);
  }

  function control<T>(token: string, type: new (...args: never[]) => T): T {
    return fixture.debugElement.query(By.css(`[data-token="${token}"]`)).query(By.directive(type)).componentInstance as T;
  }

  function filter(text: string): void {
    fixture.debugElement.query(By.css('.te-filter')).componentInstance.onInput(text);
    fixture.detectChanges();
  }

  async function pick(field: string): Promise<File> {
    const file = new File(['x'], 'mine.png');
    const input = fixture.nativeElement.querySelector(field) as HTMLInputElement;
    const transfer = new DataTransfer();
    transfer.items.add(file);
    input.files = transfer.files;
    input.dispatchEvent(new Event('change'));
    await new Promise(resolve => setTimeout(resolve));
    fixture.detectChanges();
    return file;
  }

  beforeEach(async () => {
    sessionStorage.removeItem('macro-deck.theme-editor');
    const document: ThemeDocument = { schemaVersion: 1, id: 'mine', name: 'Mine', extends: 'macro-deck-3' };
    api = jasmine.createSpyObj<ApiService>(
      'ApiService',
      ['getTheme', 'getThemes', 'getThemeTokens', 'previewTheme', 'getAppearanceSettings', 'onNotification', 'getSystemFonts', 'uploadThemeAsset',
        'getThemeAssetUrl', 'getFontFileUrl'],
      { connectionStateSignal: signal('connected') });
    api.onNotification.and.returnValue({ subscribe: () => ({ unsubscribe: () => undefined }) } as never);
    api.getAppearanceSettings.and.rejectWith(new Error('offline'));
    api.getSystemFonts.and.resolveTo({
      faces: ['Inter', 'Verdana'].map(family => ({
        faceId: `${family}-400`, family, weight: 400, width: 5, slant: 'upright' as const, styleName: 'Regular',
        remoteRenderable: true,
      })),
    });
    api.getFontFileUrl.and.returnValue('http://host/font');
    api.getThemeAssetUrl.and.callFake(file => `http://host/${file}`);
    api.getThemes.and.resolveTo({
      themes: [
        themeInfo({ id: 'macro-deck-3', name: 'Macro Deck 3', builtIn: true }),
        themeInfo(),
      ],
    });
    api.getTheme.and.resolveTo({ builtIn: false, document, ignoredValues: ['metrics.x'], theme: RESOLVED, fontFamily: '' });
    api.getThemeTokens.and.resolveTo({
      colors: [], accent: [], elevations: [], layout: {},
      metrics: {
        'radius.small': { minimum: 0, maximum: 64, wholeNumber: false },
        'weight.bold': { minimum: 100, maximum: 900, wholeNumber: true },
      },
      derivedColors: { 'background.tile': 'background.secondary' },
      icons: ['play', 'trash'], imageSlots: ['navigation', 'deck'], imageFits: ['cover', 'contain', 'tile'],
    });
    api.previewTheme.and.resolveTo({ success: true, theme: RESOLVED, fontFamily: '', ignoredValues: [] });

    await TestBed.configureTestingModule({
      imports: [ThemeEditorComponent],
      providers: [
        provideZonelessChangeDetection(),
        ...provideLocalizationTesting(),
        ...provideColorPaletteTesting(new FakeColorPalette()),
        { provide: ApiService, useValue: api },
      ],
    }).compileComponents();

    editor = TestBed.inject(ThemeEditorService);
    await editor.edit('mine');
    editor.setMode('dark');
    fixture = TestBed.createComponent(ThemeEditorComponent);
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    await fixture.whenStable();
    fixture.detectChanges();
  });

  afterEach(() => {
    editor.isConfirmingDiscard.set(false);
    sessionStorage.removeItem('macro-deck.theme-editor');
    TestBed.resetTestingModule();
    resetThemedRoot();
    localStorage.clear();
  });

  it('shows the inherited value and offers a reset only for a value of the theme itself', () => {
    expect(control('background.tile', ColorPickerComponent).value()).toBe('#26262680');
    expect(row('background.tile').textContent).toContain('Inherited');
    expect(row('background.tile').querySelector('.te-reset')).toBeNull();

    editor.setValue(['variants', 'dark', 'colors', 'background.tile'], '#112233');
    fixture.detectChanges();
    expect(row('background.tile').textContent).not.toContain('Inherited');

    row('background.tile').querySelector<HTMLButtonElement>('.te-reset button')!.click();
    fixture.detectChanges();
    expect(editor.isDirty()).toBeFalse();
  });

  it('says which changed color an inherited one follows', () => {
    editor.setValue(['variants', 'dark', 'colors', 'background.secondary'], '#112233');
    fixture.detectChanges();

    expect(row('background.tile').textContent).toContain('Follows Cards and lists');
  });

  it('promises to follow the accent only for the values derived from it', () => {
    editor.setValue(['accent', 'default'], '#ffffaa');
    fixture.detectChanges();

    expect(row('hover').textContent).toContain('Follows');
    expect(row('on').textContent).toContain('Inherited');
  });

  describe('fonts', () => {
    const names = () => Array.from(fixture.nativeElement.querySelectorAll('.te-font-name') as NodeListOf<HTMLElement>)
      .map(name => name.textContent!.trim());
    const press = (selector: string, index = 0): void => {
      fixture.nativeElement.querySelectorAll(`${selector} button`)[index].click();
      fixture.detectChanges();
    };
    const type = (name: string): void => {
      fixture.debugElement.query(By.css('.te-font-draft')).triggerEventHandler('valueChange', name);
      fixture.detectChanges();
    };

    it('starts from the inherited fonts, adds one at the end and moves it up', () => {
      expect(names()).toEqual(RESOLVED.typography.fontFamilies);

      type('Verdana');
      press('.te-font-add');
      press('.te-font-up', 1);

      expect(editor.document()!.typography).toEqual({ fontFamilies: ['Verdana', 'Tahoma'] });
      press('.te-font-remove');
      expect(names()).toEqual(['Tahoma']);
    });

    it('takes a font that is not installed and says so', () => {
      type('Segoe UI');
      press('.te-font-add');
      editor.setValue(['typography', 'fontFamilies'], ['inter', 'Segoe UI']);
      fixture.detectChanges();

      const rows = fixture.nativeElement.querySelectorAll('.te-font') as NodeListOf<HTMLElement>;
      expect(rows[0].textContent).not.toContain('Not installed');
      expect(rows[1].textContent).toContain('Not installed');
    });

    it('offers no font twice and stops at the number the host accepts', () => {
      type('tahoma');
      expect(fixture.nativeElement.querySelector('.te-font-add button').disabled).toBeTrue();

      editor.setValue(['typography', 'fontFamilies'], ['A', 'B', 'C', 'D', 'E', 'F', 'G', 'H']);
      fixture.detectChanges();
      expect(fixture.nativeElement.querySelector('.te-font-add')).toBeNull();
    });

    it('can use the system font instead of the fonts of the base theme, and go back', () => {
      press('.te-font-use-system');
      expect(editor.document()!.typography).toEqual({ fontFamilies: [] });
      expect(names()).toEqual([]);

      press('app-theme-editor-fonts .te-reset');
      expect(editor.document()!.typography).toBeUndefined();
      expect(names()).toEqual(RESOLVED.typography.fontFamilies);
    });
  });

  describe('icons and background images', () => {
    async function upload(token: string, button: string): Promise<File> {
      row(token).querySelector<HTMLButtonElement>(button)!.click();
      return pick('app-theme-editor-assets input[type=file]');
    }

    it('replaces an icon and gives the original back', async () => {
      api.uploadThemeAsset.and.resolveTo({ success: true, file: 'a.png' });
      filter('icons play');
      expect(row('icon.trash')).toBeNull();

      const file = await upload('icon.play', '.te-icon-choose');
      expect(api.uploadThemeAsset).toHaveBeenCalledOnceWith(file, 'icon');
      expect(editor.document()!.icons).toEqual({ play: 'a.png' });

      row('icon.play').querySelector<HTMLButtonElement>('.te-icon-reset button')!.click();
      expect(editor.isDirty()).toBeFalse();
    });

    it('sets an image for the shown mode and keeps its settings when it is replaced', async () => {
      api.uploadThemeAsset.and.resolveTo({ success: true, file: 'a.jpg' });
      filter('background images deck');
      await upload('image.deck', '.te-choose button');
      fixture.debugElement.query(By.css('.te-image-opacity')).triggerEventHandler('ngModelChange', 40);
      fixture.debugElement.query(By.css('.te-image-opacity')).triggerEventHandler('ngModelChange', 101);
      fixture.debugElement.query(By.css('.te-image-fit')).triggerEventHandler('ngModelChange', 'tile');

      api.uploadThemeAsset.and.resolveTo({ success: true, file: 'b.jpg' });
      await upload('image.deck', '.te-choose button');

      expect(editor.document()!.variants)
        .toEqual({ dark: { images: { deck: { file: 'b.jpg', opacity: 0.4, fit: 'tile' } } } });
    });

    it('changes nothing and says why when a picture is refused', async () => {
      const show = spyOn(TestBed.inject(ToastService), 'show');
      api.uploadThemeAsset.and.resolveTo({ success: false, error: { code: 'InvalidImage', message: 'Not an image' } });
      filter('icons play');

      await upload('icon.play', '.te-icon-choose');

      expect(editor.isDirty()).toBeFalse();
      expect(show).toHaveBeenCalledWith('Not an image', { variant: 'error' });
    });
  });

  it('leaves room for its buttons below a status message', () => {
    const host = document.createElement('div');
    host.style.cssText = 'position: fixed; right: 0; bottom: 0; display: flex; height: 400px;';
    fixture.nativeElement.replaceWith(host);
    host.append(fixture.nativeElement);
    const message = document.createElement('div');
    message.style.cssText = 'position: fixed; right: 0; bottom: var(--corner-overlay-bottom); height: 40px;';
    host.append(message);

    const save = fixture.nativeElement.querySelector('.te-save button') as HTMLElement;
    expect(message.getBoundingClientRect().bottom).toBeLessThanOrEqual(save.getBoundingClientRect().top);
    host.remove();
  });

  it('sets the picture for the library, shows it and removes it again', async () => {
    api.uploadThemeAsset.and.resolveTo({ success: true, file: 'shot.png' });

    const file = await pick('.te-library-image-input');

    expect(api.uploadThemeAsset).toHaveBeenCalledOnceWith(file, 'image');
    expect(editor.document()!.preview).toBe('shot.png');
    expect(fixture.nativeElement.querySelector('.te-library-image img').getAttribute('src')).toBe('http://host/shot.png');

    fixture.nativeElement.querySelector('.te-library-image-remove button').click();
    fixture.detectChanges();
    expect(editor.isDirty()).toBeFalse();
    expect(fixture.nativeElement.querySelector('.te-library-image img')).toBeNull();
  });

  it('stores a description and a version and marks a version the host refuses', () => {
    fixture.debugElement.query(By.css('.te-description')).triggerEventHandler('ngModelChange', 'Calm colors');
    const version = fixture.debugElement.query(By.css('.te-version'));
    version.triggerEventHandler('ngModelChange', '1.2');
    fixture.detectChanges();
    expect(version.componentInstance.invalid).toBeTruthy();

    version.triggerEventHandler('ngModelChange', '1.2.0');
    fixture.detectChanges();
    expect(version.componentInstance.invalid).toBeFalsy();
    expect(editor.document()).toEqual(jasmine.objectContaining({ description: 'Calm colors', version: '1.2.0' }));
  });

  it('writes a picked color to the shown mode, with its opacity', () => {
    editor.setMode('light');
    fixture.detectChanges();

    fixture.debugElement.query(By.css('[data-token="background.tile"] shared-color-picker'))
      .triggerEventHandler('ngModelChange', '#aabbcc80');

    expect(editor.document()!.variants).toEqual({
      light: { colors: { 'background.tile': { color: '#aabbcc', opacity: 0.502 } } },
    });
  });

  it('offers no opacity for the accent, which the host refuses', () => {
    expect(control('default', ColorPickerComponent).allowAlpha()).toBeFalse();
    expect(control('muted', ColorPickerComponent).allowAlpha()).toBeTrue();
  });

  it('takes only numbers the host accepts', () => {
    filter('radius.small');
    control('radius.small', InputComponent).onChange(65);
    control('radius.small', InputComponent).onChange('');
    expect(editor.isDirty()).toBeFalse();
    control('radius.small', InputComponent).onChange(12.5);
    expect(editor.document()!.metrics).toEqual({ 'radius.small': 12.5 });

    filter('weight.bold');
    control('weight.bold', InputComponent).onChange(650.5);
    expect(editor.document()!.metrics).toEqual({ 'radius.small': 12.5 });
  });

  it('turns an inherited shadow into its own when a layer changes, and can remove every layer', () => {
    filter('shadows small');
    row('small').querySelector<HTMLButtonElement>('shared-button[variant="add"] button')!.click();
    fixture.detectChanges();
    expect(editor.document()!.variants!.dark!.elevation!['small'].length).toBe(2);
    expect(editor.document()!.variants!.dark!.elevation!['small'][0])
      .toEqual({ x: 0, y: 1, blur: 2, spread: 0, color: { color: '#000000', opacity: 0.502 } });

    for (let layer = 0; layer < 2; layer++) {
      row('small').querySelector<HTMLButtonElement>('.te-layer-remove button')!.click();
      fixture.detectChanges();
    }
    expect(editor.document()!.variants!.dark!.elevation).toEqual({ small: [] });
  });

  it('finds a value by its label, its group or its token name', () => {
    filter('deck tiles');
    expect(row('background.tile')).toBeTruthy();
    expect(row('background.primary')).toBeNull();

    filter('corners small');
    expect(row('radius.small')).toBeTruthy();

    filter('nothing like this');
    expect(fixture.nativeElement.textContent).toContain('No matching settings.');
  });

  it('names the values of the file that saving removes', () => {
    expect(fixture.nativeElement.querySelector('.te-warning').textContent).toContain('metrics.x');
  });

  it('asks before unsaved changes are closed', async () => {
    editor.setValue(['name'], 'Other');
    fixture.nativeElement.querySelector('.te-close button').click();
    fixture.detectChanges();

    expect(fixture.debugElement.query(By.css('shared-confirmation-modal'))).toBeTruthy();
    expect(editor.isOpen()).toBeTrue();
  });
});
