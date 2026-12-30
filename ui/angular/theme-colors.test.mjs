import assert from 'node:assert/strict';
import { readdirSync, readFileSync, statSync } from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';
import test from 'node:test';

const UI = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const DESKTOP = 'angular/projects/desktop-ui/src';

const SOURCE_ROOTS = [DESKTOP, 'runtime/src', 'runtime/styles', 'web-client/src'];

// The files that define the default theme's values.
const TOKEN_FILES = new Set(['runtime/styles/tokens.css', `${DESKTOP}/styles/_themes.scss`]);

const COMPONENTS = `${DESKTOP}/app/components`;
const SHARED = `${DESKTOP}/app/shared/components`;

const ALLOWED_FILES = new Set([
  // Shown while no host, and so no theme, is there yet.
  `${COMPONENTS}/splash/splash.component.scss`,
  // Pickers and previews of a color show that color, on a checkerboard or a full spectrum.
  `${COMPONENTS}/forms/color-picker/color-picker-chip.component.scss`,
  `${COMPONENTS}/forms/color-picker/color-picker-result.component.scss`,
  `${COMPONENTS}/forms/color-picker/color-picker.component.scss`,
  // A border effect the user picks for a widget: the rainbow is the effect.
  `${SHARED}/widget-border-overlay/widget-border-overlay.component.scss`,
  'runtime/styles/widget-border.css',
  // One color per action category, the same in every theme.
  `${COMPONENTS}/action-builder/action-card/action-colors.scss`,
]);

const ALLOWED = new Set([
  ...['trigger', 'condition', 'loop', 'delay', 'action', 'flow-control'].map(
    name => `${COMPONENTS}/action-builder/action-builder.component.scss :: :host :: --ab-${name}`),
  // Checkerboards behind a color that can be transparent.
  `${COMPONENTS}/forms/select/select.component.scss :: .sel-swatch :: background`,
  `${COMPONENTS}/shell/settings-modal/sections/appearance-settings.component.scss :: .palette-swatch :: background`,
  `${COMPONENTS}/variables/variable-row.component.scss :: .vr-swatch :: background`,
  // Laid over a widget or an icon, which can have any color.
  `${COMPONENTS}/deck-editor/deck-editor-grid.component.scss :: .edit-overlay :: background-color`,
  `${COMPONENTS}/deck-editor/deck-editor-grid.component.scss :: .edit-overlay .icon :: color`,
  `${COMPONENTS}/deck-editor/deck-editor-grid.component.scss :: .edit-overlay span :: color`,
  `${COMPONENTS}/deck-editor/deck-editor-grid.component.scss :: .resize-dot :: background-color`,
  `${COMPONENTS}/icon-grid/icon-tile.component.scss :: .badge .icon :: background-color`,
  `${COMPONENTS}/widget-types/action-button/action-button-preview.component.ts :: .preview-importing :: background-color`,
  `${SHARED}/widget-types/ui-tree-widget/ui-tree-widget.component.scss :: .widget-tile.pressed .press-overlay :: background-color`,
  'runtime/styles/grid.css :: .deck-grid-tile-pressed .deck-grid-tile-press-overlay :: background-color',
  'runtime/styles/renderer.css :: .widget-press-tint-active :: background-color',
  'web-client/src/settings/settings.css :: .wc-client-settings-trigger :: background',
  // A QR code needs a white quiet zone to be read.
  `${COMPONENTS}/shell/connect-qr/connect-qr.component.scss :: .cq-qr img :: background`,
  // Content written for a dark chat surface, dark in every theme.
  ...['--color-text-primary', '--color-text-secondary', '--color-text-muted', '--color-border', '--color-border-light',
    '--color-bg-tertiary', 'background-color'].map(
    property => `${COMPONENTS}/ui-render/ui-chrome-styled.component.scss :: .config-chrome-stack-accent :: ${property}`),
  // The good rating keeps its blue: an amber accent would look like a fair one.
  `${COMPONENTS}/store/_store-quality.scss :: @mixin quality-badge &[data-tone='info'] .quality-dot :: background-color`,
  // The thumb of a switch that is off, and the neutral edge of a raised button.
  `${SHARED}/forms/toggle-switch/toggle-switch.component.scss :: .ts-thumb :: background`,
  'web-client/src/styles.css :: .wc-toggle-thumb :: background',
  `${SHARED}/button/button.component.scss :: :host-context(.theme-buttons-raised) .sb:is(.sb-primary, .sb-secondary, .sb-danger) :: --button-shadow`,
  'web-client/src/styles.css :: .theme-buttons-raised .wc-btn-primary, .theme-buttons-raised .wc-btn-secondary, .theme-buttons-raised .wc-btn-danger :: box-shadow',
  // The screensaver is black in every theme.
  ...['background', '--color-text-primary', '--color-text-secondary', '--color-text-muted'].map(
    property => `web-client/src/styles.css :: .wc-screensaver :: ${property}`),
]);

const COLOR = /#[0-9a-f]{3,8}\b|\brgba?\([^)]*\)|\b(?:hsla?|hwb|lab|lch|oklab|oklch)\([^)]*\)|(?<![-\w])(?:white|black|red|green|blue|orange|yellow|purple|gray|grey)(?![-\w])/gi;
const SKIPPED_DIRECTORIES = new Set(['node_modules', 'dist', '.angular', 'generated']);
const isSource = file => /\.(scss|css|ts|html)$/.test(file) && !file.endsWith('.spec.ts');

function walk(dir) {
  const out = [];
  for (const entry of readdirSync(dir)) {
    if (SKIPPED_DIRECTORIES.has(entry)) continue;
    const full = path.join(dir, entry);
    if (statSync(full).isDirectory()) out.push(...walk(full));
    else if (isSource(full)) out.push(full);
  }
  return out;
}

function withoutComments(source) {
  return source.replace(/\/\*[\s\S]*?\*\//g, '').replace(/(^|\s)\/\/.*$/gm, '$1');
}

function styleSheets(file, source) {
  if (/\.(scss|css)$/.test(file)) return [source];
  return [...source.matchAll(/styles:\s*\[?\s*`([\s\S]*?)`/g)].map(match => match[1]);
}

function* declarations(css) {
  const headers = [];
  let start = 0;
  let parens = 0;
  for (let at = 0; at < css.length; at += 1) {
    const char = css[at];
    if (char === '(') parens += 1;
    else if (char === ')') parens -= 1;
    if (parens > 0) continue;
    // A Sass interpolation is part of the text around it.
    if (char === '#' && css[at + 1] === '{') {
      at = css.indexOf('}', at);
      continue;
    }
    if (char !== '{' && char !== '}' && char !== ';') continue;
    const text = css.slice(start, at).replace(/\s+/g, ' ').trim();
    start = at + 1;
    if (char === '{') headers.push(text);
    else {
      const colon = text.indexOf(':');
      if (colon > 0) {
        yield { rule: headers.join(' '), property: text.slice(0, colon).trim(), value: text.slice(colon + 1).trim() };
      }
      if (char === '}') headers.pop();
    }
  }
}

const isBlack = color => /^(?:#000(?:000)?|black|rgba?\(\s*0[\s,]+0[\s,]+0\b.*\))$/i.test(color);
const isTransparent = color => /^rgba\(.*,\s*0\s*\)$/.test(color);
const drawsShadow = ({ property, value }) => /shadow/.test(property) || /drop-shadow\(/.test(value);

const files = SOURCE_ROOTS.flatMap(root => walk(path.join(UI, root))).map(full => ({
  name: path.relative(UI, full).split(path.sep).join('/'),
  source: withoutComments(readFileSync(full, 'utf8')),
}));

function literalColors() {
  const found = [];
  for (const { name, source } of files) {
    if (TOKEN_FILES.has(name) || ALLOWED_FILES.has(name)) continue;
    for (const css of styleSheets(name, source)) {
      for (const declaration of declarations(css)) {
        const colors = (declaration.value.match(COLOR) ?? [])
          .filter(color => !isTransparent(color) && !(drawsShadow(declaration) && isBlack(color)));
        if (colors.length > 0) found.push(`${name} :: ${declaration.rule} :: ${declaration.property}`);
      }
    }
  }
  return found;
}

test('colors come from the theme', () => {
  const offenders = [...new Set(literalColors())].filter(key => !ALLOWED.has(key));
  assert.deepEqual(offenders, [], 'use a theme variable from runtime/styles/tokens.css, so every theme reaches it');
});

test('every allowed fixed color still exists', () => {
  const present = new Set(literalColors());
  assert.deepEqual([...ALLOWED].filter(key => !present.has(key)), [], 'remove the entry, its color is gone');
  const names = new Set(files.map(file => file.name));
  assert.deepEqual([...ALLOWED_FILES].filter(name => !names.has(name)), [], 'remove the entry, its file is gone');
});

test('every custom property that is read is also set somewhere', () => {
  const set = new Set();
  // A name completed in code, such as '--theme-image-' + slot.
  const prefixes = [];
  for (const { source } of files) {
    for (const match of source.matchAll(/(?<!var\(\s*)(--[\w-]+)(?=(?:\.\w+)?['"`\]$]*\s*[:,=)$+])/g)) {
      set.add(match[1]);
      if (match[1].endsWith('-')) prefixes.push(match[1]);
    }
  }
  const unset = [];
  for (const { name, source } of files) {
    for (const match of source.matchAll(/var\(\s*(--[\w-]+)/g)) {
      if (!set.has(match[1]) && !prefixes.some(prefix => match[1].startsWith(prefix))) unset.push(`${name} :: ${match[1]}`);
    }
  }
  assert.deepEqual([...new Set(unset)], [], 'the browser drops a declaration that reads a property nobody sets');
});
