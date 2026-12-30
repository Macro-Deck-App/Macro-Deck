import type { HostTheme } from '../protocol/messages/themes';
import { applyTheme, isHostTheme, resolveThemeMode, themeAccent } from './theme';

function theme(overrides: Partial<HostTheme> = {}): HostTheme {
  return {
    schemaVersion: 1,
    id: 'mine',
    name: 'Mine',
    author: '',
    modes: ['dark'],
    layout: { navigation: 'rail' },
    typography: { fontFamilies: [] },
    accent: {
      default: { color: '#007bff', opacity: 1 },
      hover: { color: '#0a0b0c', opacity: 1 },
      muted: { color: '#007bff', opacity: 0.3 },
      on: { color: '#eeeeee', opacity: 1 },
    },
    metrics: { 'radius.small': 8, 'weight.bold': 800, 'lineHeight.tight': 1.2 },
    variants: {
      dark: {
        colors: {
          'background.navigation': { color: '#202020', opacity: 1 },
          'background.hover': { color: '#ffffff', opacity: 0.05 },
        },
        elevation: {
          small: [
            { x: 0, y: 1, blur: 2, spread: 0, color: { color: '#000000', opacity: 0.5 } },
            { x: 0, y: 4, blur: 8, spread: -2, color: { color: '#000000', opacity: 1 } },
          ],
          medium: [],
        },
      },
    },
    ...overrides,
  };
}

describe('the theme mapping', () => {
  let root: HTMLElement;
  const read = (property: string) => root.style.getPropertyValue(property);

  beforeEach(() => {
    root = document.createElement('div');
  });

  it('writes colours, lengths, numbers and shadows as custom properties', () => {
    applyTheme(root, theme(), 'dark', '#007BFF');

    expect(read('--color-bg-navigation')).toBe('#202020');
    expect(read('--color-bg-hover')).toBe('rgba(255, 255, 255, 0.05)');
    expect(read('--radius-sm')).toBe('0.5rem');
    expect(read('--font-bold')).toBe('800');
    expect(read('--leading-tight')).toBe('1.2');
    expect(read('--shadow-sm')).toBe('0px 1px 2px 0px rgba(0, 0, 0, 0.5), 0px 4px 8px -2px #000000');
    expect(read('--shadow-md')).toBe('none');
    expect(read('--color-on-accent')).toBe('#eeeeee');
  });

  it('uses the hover and muted accent of the theme only for the accent of the theme', () => {
    expect(applyTheme(root, theme(), 'dark', '#007BFF'))
      .toEqual({ accent: '#007BFF', hover: '#0a0b0c', muted: 'rgba(0, 123, 255, 0.3)' });

    expect(applyTheme(root, theme(), 'dark', '#804020'))
      .toEqual({ accent: '#804020', hover: '#66331a', muted: 'rgba(128, 64, 32, 0.15)' });
    expect(read('--color-accent-hover')).toBe('#66331a');
  });

  it('marks a layout choice that differs from the default, and only while the theme makes it', () => {
    root.classList.add('dark');
    applyTheme(root, theme({
      layout: { navigationSelection: 'bar', listSelection: 'solid', folders: 'start', emptyTiles: 'solid' },
    }), 'dark', '#007bff');
    expect(Array.from(root.classList).sort()).toEqual([
      'dark', 'theme-empty-tiles-solid', 'theme-folders-start', 'theme-list-selection-solid', 'theme-nav-selection-bar',
    ]);

    applyTheme(root, theme({
      layout: { navigationSelection: 'tinted', listSelection: 'tinted', folders: 'end', emptyTiles: 'subtle' },
    }), 'dark', '#007bff');
    expect(Array.from(root.classList)).toEqual(['dark']);
  });

  it('swaps one look of a control for another', () => {
    applyTheme(root, theme({ layout: { switches: 'filled', fields: 'glow', navigationSelection: 'solid' } }), 'dark', '#007bff');
    applyTheme(root, theme({
      layout: {
        switches: 'outlined', fields: 'underlined', navigationSelection: 'marked', buttons: 'raised', segments: 'raised',
      },
    }), 'dark', '#007bff');

    expect(Array.from(root.classList).sort()).toEqual([
      'theme-buttons-raised', 'theme-fields-underlined', 'theme-nav-selection-marked', 'theme-segments-raised',
      'theme-switches-outlined',
    ]);
  });

  it('gives the content of a rounded frame corners that follow the frame', () => {
    const inset = (small: number, frame: number) => {
      applyTheme(root, theme({
        metrics: {
          'radius.small': small, 'radius.medium': frame, 'radius.large': frame, 'radius.extraLarge': frame, 'space.1': 3,
        },
      }), 'dark', '#007bff');
      return ['--radius-md-inset', '--radius-lg-inset', '--radius-xl-inset'].map(name => parseFloat(read(name)) * 16);
    };

    expect(inset(5, 0)).toEqual([0, 0, 0]);
    expect(inset(5, 24)).toEqual([19, 19, 20]);
    expect(inset(2, 6)).toEqual([2, 2, 2]);
  });

  it('nests the corners of Macro Deck 3 the way its stylesheet has them', () => {
    applyTheme(root, theme({
      metrics: {
        'radius.small': 5, 'radius.medium': 6, 'radius.large': 10, 'radius.extraLarge': 13, 'space.1': 3,
      },
    }), 'dark', '#2196f3');

    expect(read('--radius-md-inset')).toBe('0.3125rem');
    expect(read('--radius-lg-inset')).toBe('0.3125rem');
    expect(read('--radius-xl-inset')).toBe('0.5625rem');
  });

  it('leaves no value of the previous theme behind', () => {
    applyTheme(root, theme(), 'dark', '#007bff');

    applyTheme(root, null, 'dark', '#2196f3');

    expect(read('--color-bg-navigation')).toBe('');
    expect(read('--radius-sm')).toBe('');
    expect(read('--shadow-sm')).toBe('');
    expect(read('--color-on-accent')).toBe('');
    expect(read('--color-accent')).toBe('#2196f3');
  });

  it('shows the one variant a theme has whichever mode is wanted', () => {
    expect(resolveThemeMode(theme(), 'light')).toBe('dark');
    expect(resolveThemeMode(theme(), 'dark')).toBe('dark');
    expect(resolveThemeMode(null, 'light')).toBe('light');
  });

  it('falls back to the given accent without a theme', () => {
    expect(themeAccent(theme(), '#2196f3')).toBe('#007bff');
    expect(themeAccent(null, '#2196f3')).toBe('#2196f3');
  });

  it('rejects anything that is not a complete theme', () => {
    expect(isHostTheme(theme())).toBe(true);
    for (const broken of [
      undefined, null, 'dark', {}, { id: 'x' },
      theme({ modes: [] }),
      theme({ modes: ['light'] }),
      { ...theme(), metrics: undefined },
      { ...theme(), variants: { dark: {} } },
    ]) {
      expect(isHostTheme(broken)).toBe(false);
    }
  });
});
