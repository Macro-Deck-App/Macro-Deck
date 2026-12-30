import type { HostTheme, ThemeColorInput, ThemeDocument } from '@macro-deck/runtime';

export type ThemePath = readonly string[];

export const DEFAULT_THEME_ID = 'macro-deck-3';

type Section = Record<string, unknown>;

const MAX_ID_SLUG_LENGTH = 50;
const FALLBACK_ID_SLUG = 'theme';
const VERSION = /^\d+\.\d+\.\d+(-[0-9A-Za-z.-]+)?(\+[0-9A-Za-z.-]+)?$/;
const HEX_COLOR = /^#([0-9a-f]{6})([0-9a-f]{2})?$/i;

export function ownValue(document: ThemeDocument, path: ThemePath): unknown {
  return read(document, path);
}

export function themeValue(theme: HostTheme | null, path: ThemePath): unknown {
  return read(theme, path);
}

export function withValue(document: ThemeDocument, path: ThemePath, value: unknown): ThemeDocument {
  return write(document as unknown as Section, path, value) as unknown as ThemeDocument;
}

export function withoutValue(document: ThemeDocument, path: ThemePath): ThemeDocument {
  return remove(document as unknown as Section, path) as unknown as ThemeDocument;
}

export function sameDocument(left: ThemeDocument, right: ThemeDocument): boolean {
  return JSON.stringify(sorted(left)) === JSON.stringify(sorted(right));
}

export function hasUsableVersion(document: ThemeDocument | null): boolean {
  return document?.version === undefined || VERSION.test(document.version);
}

export function colorToHex(value: ThemeColorInput | undefined): string {
  if (value === undefined) return '';
  if (typeof value === 'string') return value.toLowerCase();
  const opacity = value.opacity ?? 1;
  return value.color.toLowerCase() + (opacity >= 1 ? '' : hexByte(Math.round(opacity * 255)));
}

export function hexToColor(hex: string): ThemeColorInput | null {
  const match = HEX_COLOR.exec(hex.trim());
  if (!match) return null;
  const color = `#${match[1].toLowerCase()}`;
  const alpha = match[2] === undefined ? 255 : parseInt(match[2], 16);
  return alpha === 255 ? color : { color, opacity: Math.round((alpha / 255) * 1000) / 1000 };
}

export function createThemeId(name: string): string {
  const slug = name.normalize('NFKD').toLowerCase()
    .replace(/[\u0300-\u036f]/g, '')
    .replace(/[^a-z0-9]+/g, '-')
    .slice(0, MAX_ID_SLUG_LENGTH)
    .replace(/^-+|-+$/g, '');
  const random = crypto.getRandomValues(new Uint8Array(4));
  return `${slug || FALLBACK_ID_SLUG}-${Array.from(random, hexByte).join('')}`;
}

function hexByte(value: number): string {
  return value.toString(16).padStart(2, '0');
}

function isSection(value: unknown): value is Section {
  return typeof value === 'object' && value !== null && !Array.isArray(value);
}

function read(source: unknown, path: ThemePath): unknown {
  let current = source;
  for (const key of path) {
    if (!isSection(current)) return undefined;
    current = current[key];
  }
  return current;
}

function write(section: Section, [key, ...rest]: ThemePath, value: unknown): Section {
  if (rest.length === 0) return { ...section, [key]: value };
  const child = section[key];
  return { ...section, [key]: write(isSection(child) ? child : {}, rest, value) };
}

function remove(section: Section, [key, ...rest]: ThemePath): Section {
  const { [key]: child, ...others } = section;
  if (rest.length === 0 || !isSection(child)) return others;
  const pruned = remove(child, rest);
  return Object.keys(pruned).length === 0 ? others : { ...section, [key]: pruned };
}

function sorted(value: unknown): unknown {
  if (Array.isArray(value)) return value.map(sorted);
  if (!isSection(value)) return value;
  return Object.fromEntries(Object.keys(value).sort().map(key => [key, sorted(value[key])]));
}
