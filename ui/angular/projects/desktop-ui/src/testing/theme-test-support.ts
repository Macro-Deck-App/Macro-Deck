import { applyTheme, type HostTheme, type ThemeInfo } from '@macro-deck/runtime';

export const NARROW_THEME: HostTheme = {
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

export function resetThemedRoot(): void {
  const root = document.documentElement;
  applyTheme(root, null, 'dark', '#000000');
  for (const property of ['--color-accent', '--color-accent-hover', '--color-accent-muted', '--font-sans']) {
    root.style.removeProperty(property);
  }
  root.classList.remove('light', 'dark');
}

export function themeInfo(overrides: Partial<ThemeInfo> = {}): ThemeInfo {
  return {
    id: 'mine', name: 'Mine', author: '', version: '', description: '', previewColors: {}, builtIn: false, ...overrides,
  };
}
