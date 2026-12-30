import { AppStrings, type ThemeVariantMode } from '@macro-deck/runtime';
import type { ThemePath } from '../../../domain/theme-document';

const S = AppStrings.ThemeEditor;
const VALUE_TYPES = AppStrings.Variables.Manager;

export const THEME_IMAGE_TYPES = '.png,.jpg,.jpeg,.webp,.svg,image/png,image/jpeg,image/webp,image/svg+xml';

export interface ThemeEditorLabel {
  key: string;
  part?: string;
  step?: number;
}

export type ThemeEditorRow = { token: string; label: ThemeEditorLabel };
export type ThemeEditorValueKind = 'accent' | 'color' | 'metric' | 'elevation';

export interface ThemeEditorGroup {
  id: string;
  heading: string;
  kind: ThemeEditorValueKind;
  rows: ThemeEditorRow[];
}

export interface ThemeEditorTrait {
  name: string;
  label: string;
  values: { value: string; label: string }[];
}

function row(token: string, key: string, part?: string): ThemeEditorRow {
  return { token, label: { key, part } };
}

function step(token: string, value: number): ThemeEditorRow {
  return { token, label: { key: S.Size.Step, step: value } };
}

export const THEME_TRAITS: ThemeEditorTrait[] = [
  {
    name: 'navigation',
    label: S.Trait.Navigation,
    values: [{ value: 'collapsible', label: S.Trait.Collapsible }, { value: 'rail', label: S.Trait.Rail }],
  },
  {
    name: 'navigationSelection',
    label: S.Trait.CurrentPage,
    values: [{ value: 'tinted', label: S.Trait.Tinted }, { value: 'bar', label: S.Trait.Bar },
      { value: 'solid', label: S.Trait.Solid }, { value: 'marked', label: S.Trait.Marked }],
  },
  {
    name: 'listSelection',
    label: S.Trait.ListSelection,
    values: [{ value: 'tinted', label: S.Trait.Tinted }, { value: 'solid', label: S.Trait.Solid },
      { value: 'marked', label: S.Trait.Marked }],
  },
  {
    name: 'folders',
    label: AppStrings.Widgets.Folder.Title,
    values: [{ value: 'end', label: S.Trait.FoldersEnd }, { value: 'start', label: S.Trait.FoldersStart }],
  },
  {
    name: 'emptyTiles',
    label: S.Trait.EmptyTiles,
    values: [{ value: 'subtle', label: S.Trait.Subtle }, { value: 'solid', label: S.Trait.Solid }],
  },
  {
    name: 'switches',
    label: S.Trait.Switches,
    values: [{ value: 'classic', label: S.Trait.Classic }, { value: 'filled', label: S.Trait.Solid },
      { value: 'outlined', label: S.Trait.Outlined }],
  },
  {
    name: 'fields',
    label: S.Role.Controls,
    values: [{ value: 'outlined', label: S.Trait.Outlined }, { value: 'underlined', label: S.Trait.Underlined },
      { value: 'glow', label: S.Trait.Glow }],
  },
  {
    name: 'buttons',
    label: S.Trait.Buttons,
    values: [{ value: 'flat', label: S.Trait.Flat }, { value: 'raised', label: S.Trait.Raised }],
  },
  {
    name: 'segments',
    label: S.Trait.Segments,
    values: [{ value: 'accent', label: AppStrings.Settings.Appearance.AccentHeading }, { value: 'raised', label: S.Trait.Raised }],
  },
];

export const THEME_GROUPS: ThemeEditorGroup[] = [
  {
    id: 'accent',
    heading: AppStrings.Settings.Appearance.AccentHeading,
    kind: 'accent',
    rows: [
      row('default', S.Part.Color),
      row('hover', S.Part.Hover),
      row('muted', S.Part.Background),
      row('on', S.Part.TextOnTop),
    ],
  },
  {
    id: 'backgrounds',
    heading: S.Group.Backgrounds,
    kind: 'color',
    rows: [
      row('background.primary', S.Role.Page),
      row('background.secondary', S.Role.Surface),
      row('background.tertiary', S.Role.Highlight),
      row('background.elevated', S.Role.Dialogs),
      row('background.hover', S.Role.Hover),
      row('background.control', S.Role.Controls),
      row('background.navigation', S.Trait.Navigation),
      row('background.header', S.Role.Header),
      row('background.footer', S.Role.Footer),
      row('background.panel', S.Role.Panels),
      row('background.tile', S.Role.Tiles),
      row('scrim', S.Role.Scrim),
    ],
  },
  {
    id: 'borders',
    heading: S.Group.Borders,
    kind: 'color',
    rows: [
      row('border.default', S.Role.BorderNormal),
      row('border.light', S.Role.BorderStrong),
      row('border.overlay', S.Role.Dialogs),
      row('border.panel', S.Role.Panels),
    ],
  },
  {
    id: 'text',
    heading: S.Group.Text,
    kind: 'color',
    rows: [
      row('text.primary', S.Role.TextMain),
      row('text.secondary', S.Role.TextSecondary),
      row('text.muted', S.Role.TextMuted),
      row('text.navigation', S.Trait.Navigation),
      row('text.footer', S.Role.Footer),
    ],
  },
  {
    id: 'status',
    heading: S.Group.Status,
    kind: 'color',
    rows: [
      row('danger.default', S.Role.Error, S.Part.Color),
      row('danger.hover', S.Role.Error, S.Part.Hover),
      row('danger.muted', S.Role.Error, S.Part.Background),
      row('success.default', S.Role.Success, S.Part.Color),
      row('success.muted', S.Role.Success, S.Part.Background),
      row('warning.default', S.Role.Warning, S.Part.Color),
      row('warning.muted', S.Role.Warning, S.Part.Background),
      row('warning.on', S.Role.Warning, S.Part.TextOnTop),
    ],
  },
  {
    id: 'valueTypes',
    heading: S.Group.ValueTypes,
    kind: 'color',
    rows: [
      row('type.string.background', VALUE_TYPES.TypeText, S.Part.Background),
      row('type.string.foreground', VALUE_TYPES.TypeText, S.Part.Text),
      row('type.numeric.background', VALUE_TYPES.TypeNumeric, S.Part.Background),
      row('type.numeric.foreground', VALUE_TYPES.TypeNumeric, S.Part.Text),
      row('type.boolean.background', VALUE_TYPES.TypeBoolean, S.Part.Background),
      row('type.boolean.foreground', VALUE_TYPES.TypeBoolean, S.Part.Text),
      row('type.resource.background', S.Role.Resource, S.Part.Background),
      row('type.resource.foreground', S.Role.Resource, S.Part.Text),
      row('type.system.background', S.Role.System, S.Part.Background),
      row('type.system.foreground', S.Role.System, S.Part.Text),
      row('type.integration.background', VALUE_TYPES.ClassificationIntegration, S.Part.Background),
      row('type.integration.foreground', VALUE_TYPES.ClassificationIntegration, S.Part.Text),
      row('type.widget.background', VALUE_TYPES.ClassificationWidget, S.Part.Background),
      row('type.widget.foreground', VALUE_TYPES.ClassificationWidget, S.Part.Text),
    ],
  },
  {
    id: 'chips',
    heading: S.Group.Chips,
    kind: 'color',
    rows: [
      row('chip.variable.background', S.Role.Variables, S.Part.Background),
      row('chip.variable.border', S.Role.Variables, S.Part.Border),
      row('chip.variable.foreground', S.Role.Variables, S.Part.Text),
      row('chip.event.background', S.Role.Events, S.Part.Background),
      row('chip.event.border', S.Role.Events, S.Part.Border),
      row('chip.event.foreground', S.Role.Events, S.Part.Text),
    ],
  },
  {
    id: 'corners',
    heading: S.Group.Corners,
    kind: 'metric',
    rows: [
      row('radius.small', S.Size.Small),
      row('radius.medium', S.Size.Medium),
      row('radius.large', S.Size.Large),
      row('radius.extraLarge', S.Size.ExtraLarge),
    ],
  },
  {
    id: 'sizes',
    heading: S.Group.Sizes,
    kind: 'metric',
    rows: [
      row('control.height', S.Size.ControlHeight),
      row('control.compactHeight', S.Size.CompactControlHeight),
      row('navigation.itemHeight', S.Size.NavigationItemHeight),
      row('navigation.collapsedWidth', S.Size.NavigationWidth),
      row('navigation.iconSize', S.Size.NavigationIcon),
      row('footer.height', S.Role.Footer),
    ],
  },
  {
    id: 'spacing',
    heading: S.Group.Spacing,
    kind: 'metric',
    rows: [
      step('space.1', 1),
      step('space.2', 2),
      step('space.3', 3),
      step('space.4', 4),
      step('space.5', 5),
      step('space.6', 6),
      step('space.8', 8),
    ],
  },
  {
    id: 'textSize',
    heading: S.Group.TextSize,
    kind: 'metric',
    rows: [
      row('text.extraSmall', S.Size.ExtraSmall),
      row('text.small', S.Size.Small),
      row('text.base', S.Size.Normal),
      row('text.medium', S.Size.Medium),
      row('text.large', S.Size.Large),
      row('text.extraLarge', S.Size.ExtraLarge),
    ],
  },
  {
    id: 'textWeight',
    heading: S.Group.TextWeight,
    kind: 'metric',
    rows: [
      row('weight.medium', S.Size.Medium),
      row('weight.semibold', S.Size.Semibold),
      row('weight.bold', S.Size.Bold),
    ],
  },
  {
    id: 'lineHeight',
    heading: S.Group.LineHeight,
    kind: 'metric',
    rows: [row('lineHeight.tight', S.Size.Tight), row('lineHeight.normal', S.Size.Normal)],
  },
  {
    id: 'shadows',
    heading: S.Group.Shadows,
    kind: 'elevation',
    rows: [
      row('small', S.Size.Small),
      row('medium', S.Size.Medium),
      row('large', S.Size.Large),
      row('popover', S.Shadow.Menus),
      row('overlay', S.Shadow.Overlays),
      row('dialog', S.Role.Dialogs),
    ],
  },
];

export function valuePath(kind: ThemeEditorValueKind, token: string, mode: ThemeVariantMode): ThemePath {
  switch (kind) {
    case 'accent': return ['accent', token];
    case 'metric': return ['metrics', token];
    case 'color': return ['variants', mode, 'colors', token];
    case 'elevation': return ['variants', mode, 'elevation', token];
  }
}
