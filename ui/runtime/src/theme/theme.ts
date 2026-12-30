import type {
  HostTheme,
  ThemeColorValue,
  ThemeShadowLayerValue,
  ThemeVariantMode,
} from '../protocol/messages/themes';
import type { ThemeAssets } from './theme-assets';
import { darken, withAlpha } from './theme-color';

export interface AccentColors {
  accent: string;
  hover: string;
  muted: string;
}

export const NAVIGATION_RAIL = 'rail';

const ROOT_FONT_SIZE = 16;
const ACCENT_HOVER_DARKENING = 0.2;
const ACCENT_MUTED_OPACITY = 0.15;

const COLOR_PROPERTIES: Record<string, string> = {
  'background.primary': '--color-bg-primary',
  'background.secondary': '--color-bg-secondary',
  'background.tertiary': '--color-bg-tertiary',
  'background.elevated': '--color-bg-elevated',
  'background.hover': '--color-bg-hover',
  'background.navigation': '--color-bg-navigation',
  'background.control': '--color-bg-control',
  'background.header': '--color-bg-header',
  'background.footer': '--color-bg-footer',
  'background.panel': '--color-bg-panel',
  'background.tile': '--color-bg-tile',
  'border.default': '--color-border',
  'border.light': '--color-border-light',
  'border.overlay': '--color-border-overlay',
  'border.panel': '--color-border-panel',
  'text.primary': '--color-text-primary',
  'text.secondary': '--color-text-secondary',
  'text.muted': '--color-text-muted',
  'text.navigation': '--color-text-navigation',
  'text.footer': '--color-text-footer',
  'danger.default': '--color-danger',
  'danger.hover': '--color-danger-hover',
  'danger.muted': '--color-danger-muted',
  'success.default': '--color-success',
  'success.muted': '--color-success-muted',
  'warning.default': '--color-warning',
  'warning.muted': '--color-warning-muted',
  'warning.on': '--color-on-warning',
  'type.string.background': '--type-string-bg',
  'type.string.foreground': '--type-string-fg',
  'type.numeric.background': '--type-numeric-bg',
  'type.numeric.foreground': '--type-numeric-fg',
  'type.boolean.background': '--type-boolean-bg',
  'type.boolean.foreground': '--type-boolean-fg',
  'type.resource.background': '--type-resource-bg',
  'type.resource.foreground': '--type-resource-fg',
  'type.system.background': '--type-system-bg',
  'type.system.foreground': '--type-system-fg',
  'type.integration.background': '--type-integration-bg',
  'type.integration.foreground': '--type-integration-fg',
  'type.widget.background': '--type-widget-bg',
  'type.widget.foreground': '--type-widget-fg',
  'chip.variable.background': '--chip-var-bg',
  'chip.variable.border': '--chip-var-border',
  'chip.variable.foreground': '--chip-var-fg',
  'chip.event.background': '--chip-event-bg',
  'chip.event.border': '--chip-event-border',
  'chip.event.foreground': '--chip-event-fg',
  scrim: '--color-scrim',
};

const ELEVATION_PROPERTIES: Record<string, string> = {
  small: '--shadow-sm',
  medium: '--shadow-md',
  large: '--shadow-lg',
  overlay: '--shadow-overlay',
  popover: '--shadow-popover',
  dialog: '--shadow-dialog',
};

const LENGTH_PROPERTIES: Record<string, string> = {
  'radius.small': '--radius-sm',
  'radius.medium': '--radius-md',
  'radius.large': '--radius-lg',
  'radius.extraLarge': '--radius-xl',
  'space.1': '--space-1',
  'space.2': '--space-2',
  'space.3': '--space-3',
  'space.4': '--space-4',
  'space.5': '--space-5',
  'space.6': '--space-6',
  'space.8': '--space-8',
  'text.extraSmall': '--text-xs',
  'text.small': '--text-sm',
  'text.base': '--text-base',
  'text.medium': '--text-md',
  'text.large': '--text-lg',
  'text.extraLarge': '--text-xl',
  'control.height': '--control-height',
  'control.compactHeight': '--control-height-compact',
  'navigation.itemHeight': '--nav-item-height',
  'navigation.iconSize': '--nav-icon-size',
  'footer.height': '--footer-bar-height',
};

const NUMBER_PROPERTIES: Record<string, string> = {
  'weight.medium': '--font-medium',
  'weight.semibold': '--font-semibold',
  'weight.bold': '--font-bold',
  'lineHeight.tight': '--leading-tight',
  'lineHeight.normal': '--leading-normal',
};

// A frame and the surface inside it share a border and a small gap. One pixel of slack keeps the
// corners of Macro Deck 3 exactly as they are.
const FRAME_BORDER = 1;
const INSET_SLACK = 1;
const SWITCH_THUMB_GAP = 2;

const TRAIT_CLASSES: Record<string, Record<string, string>> = {
  navigationSelection: {
    bar: 'theme-nav-selection-bar',
    solid: 'theme-nav-selection-solid',
    marked: 'theme-nav-selection-marked',
  },
  listSelection: { solid: 'theme-list-selection-solid', marked: 'theme-list-selection-marked' },
  folders: { start: 'theme-folders-start' },
  emptyTiles: { solid: 'theme-empty-tiles-solid' },
  switches: { filled: 'theme-switches-filled', outlined: 'theme-switches-outlined' },
  fields: { underlined: 'theme-fields-underlined', glow: 'theme-fields-glow' },
  buttons: { raised: 'theme-buttons-raised' },
  segments: { raised: 'theme-segments-raised' },
};

export function isHostTheme(value: unknown): value is HostTheme {
  if (typeof value !== 'object' || value === null) return false;
  const theme = value as Partial<HostTheme>;
  const sections: unknown[] = [theme.layout, theme.typography, theme.accent, theme.metrics, theme.variants];
  return typeof theme.id === 'string'
    && Array.isArray(theme.modes)
    && sections.every(section => typeof section === 'object' && section !== null)
    && theme.modes.length > 0
    && theme.modes.every(mode => isVariant((theme.variants as HostTheme['variants'])[mode]));
}

export function resolveThemeMode(theme: HostTheme | null, wanted: ThemeVariantMode): ThemeVariantMode {
  return theme === null || theme.variants[wanted] ? wanted : theme.modes[0];
}

export function themeAccent(theme: HostTheme | null, fallback: string): string {
  return theme?.accent['default']?.color ?? fallback;
}

export function applyTheme(
  root: HTMLElement,
  theme: HostTheme | null,
  mode: ThemeVariantMode,
  accent: string,
  assets?: ThemeAssets,
): AccentColors {
  const variant = theme?.variants[mode];
  writeAll(root, COLOR_PROPERTIES, token => themeColorCss(variant?.colors[token]));
  writeAll(root, ELEVATION_PROPERTIES, token => cssShadow(variant?.elevation[token]));
  writeAll(root, LENGTH_PROPERTIES, token => cssLength(theme?.metrics[token]));
  writeAll(root, NUMBER_PROPERTIES, token => cssNumber(theme?.metrics[token]));
  writeInsetRadii(root, theme);
  writeTraits(root, theme);
  assets?.use(root, theme, mode);
  write(root, '--color-on-accent', themeColorCss(theme?.accent['on']));

  const colors = accentColors(theme, accent);
  write(root, '--color-accent', colors.accent);
  write(root, '--color-accent-hover', colors.hover);
  write(root, '--color-accent-muted', colors.muted);
  return colors;
}

function accentColors(theme: HostTheme | null, accent: string): AccentColors {
  const themed = theme !== null && themeAccent(theme, '').toLowerCase() === accent.toLowerCase();
  return {
    accent,
    hover: (themed ? themeColorCss(theme.accent['hover']) : null) ?? darken(accent, ACCENT_HOVER_DARKENING),
    muted: (themed ? themeColorCss(theme.accent['muted']) : null) ?? withAlpha(accent, ACCENT_MUTED_OPACITY),
  };
}

function isVariant(value: unknown): boolean {
  if (typeof value !== 'object' || value === null) return false;
  const variant = value as { colors?: unknown; elevation?: unknown };
  return typeof variant.colors === 'object' && variant.colors !== null
    && typeof variant.elevation === 'object' && variant.elevation !== null;
}

function writeTraits(root: HTMLElement, theme: HostTheme | null): void {
  Object.keys(TRAIT_CLASSES).forEach(trait => {
    const classes = TRAIT_CLASSES[trait];
    Object.keys(classes).forEach(value => {
      if (theme?.layout[trait] === value) root.classList.add(classes[value]);
      else root.classList.remove(classes[value]);
    });
  });
}

function writeInsetRadii(root: HTMLElement, theme: HostTheme | null): void {
  const small = theme?.metrics['radius.small'];
  const gap = theme?.metrics['space.1'];
  const inset = (frame: number | undefined, padding: number | undefined) =>
    frame === undefined || small === undefined || padding === undefined
      ? null
      : cssLength(Math.max(frame - FRAME_BORDER - padding - INSET_SLACK, Math.min(small, frame)));
  write(root, '--radius-md-inset', inset(theme?.metrics['radius.medium'], gap));
  write(root, '--radius-lg-inset', inset(theme?.metrics['radius.large'], gap));
  write(root, '--radius-xl-inset', inset(theme?.metrics['radius.extraLarge'], SWITCH_THUMB_GAP));
}

function writeAll(
  root: HTMLElement,
  properties: Record<string, string>,
  valueOf: (token: string) => string | null,
): void {
  const tokens = Object.keys(properties);
  for (let index = 0; index < tokens.length; index++) {
    write(root, properties[tokens[index]], valueOf(tokens[index]));
  }
}

function write(root: HTMLElement, property: string, value: string | null): void {
  if (value === null) root.style.removeProperty(property);
  else root.style.setProperty(property, value);
}

export function themeColorCss(value: ThemeColorValue | undefined): string | null {
  if (value === undefined) return null;
  return value.opacity === 1 ? value.color : withAlpha(value.color, value.opacity);
}

function cssShadow(layers: ThemeShadowLayerValue[] | undefined): string | null {
  if (layers === undefined) return null;
  if (layers.length === 0) return 'none';
  return layers
    .map(layer => `${layer.x}px ${layer.y}px ${layer.blur}px ${layer.spread}px ${themeColorCss(layer.color)}`)
    .join(', ');
}

function cssLength(value: number | undefined): string | null {
  return value === undefined ? null : `${value / ROOT_FONT_SIZE}rem`;
}

function cssNumber(value: number | undefined): string | null {
  return value === undefined ? null : `${value}`;
}
