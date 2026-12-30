import type { HostTheme, ThemeImageValue } from '../protocol/messages/themes';
import { ThemeAssets } from './theme-assets';

const ICON = `${'a'.repeat(64)}.png`;
const PHOTO = `${'b'.repeat(64)}.jpg`;
const OTHER = `${'c'.repeat(64)}.png`;

class FakeImage {
  static all: FakeImage[] = [];
  onload: (() => void) | null = null;
  onerror: (() => void) | null = null;
  src = '';

  constructor() {
    FakeImage.all.push(this);
  }

  static of(file: string): FakeImage[] {
    return FakeImage.all.filter(image => image.src === `/files/${file}`);
  }
}

function theme(icons: Record<string, string>, images: Record<string, ThemeImageValue> = {}): HostTheme {
  const colors = {
    'background.primary': { color: '#102030', opacity: 1 },
    'background.navigation': { color: '#405060', opacity: 1 },
  };
  return {
    schemaVersion: 1,
    id: 'mine',
    name: 'Mine',
    author: '',
    modes: ['dark', 'light'],
    layout: {},
    typography: { fontFamilies: [] },
    accent: {},
    metrics: {},
    icons,
    variants: { dark: { colors, elevation: {}, images }, light: { colors, elevation: {} } },
  };
}

describe('the pictures of a theme', () => {
  const realImage = globalThis.Image;
  let root: HTMLElement;
  let assets: ThemeAssets;
  const rules = () => document.getElementById('theme-icons')?.textContent ?? '';
  const deck = () => root.style.getPropertyValue('--theme-image-deck');
  const settle = (event: 'onload' | 'onerror', file: string) => {
    const image = FakeImage.of(file)[FakeImage.of(file).length - 1];
    image[event]?.();
    jasmine.clock().tick(1000);
  };

  beforeEach(() => {
    jasmine.clock().install();
    FakeImage.all = [];
    globalThis.Image = FakeImage as unknown as typeof Image;
    root = document.createElement('div');
    assets = new ThemeAssets(file => `/files/${file}`);
  });

  afterEach(() => {
    jasmine.clock().uninstall();
    globalThis.Image = realImage;
    document.getElementById('theme-icons')?.remove();
  });

  it('replaces an icon of the app once the picture is there, and never one inside a widget', () => {
    assets.use(root, theme({ play: ICON }), 'dark');
    expect(rules()).toBe('');

    settle('onload', ICON);

    expect(rules()).toBe(
      '.icon-play:not(.widget-icon-glyph):not(.widget-list-jump-icon)'
      + `{-webkit-mask-image:url("/files/${ICON}");mask-image:url("/files/${ICON}")}`);

    assets.use(root, null, 'dark');
    expect(rules()).toBe('');
  });

  it('keeps the built-in icon when a picture cannot be loaded and tries again when asked', () => {
    assets.use(root, theme({ play: ICON }), 'dark');
    settle('onerror', ICON);
    expect(rules()).toBe('');

    assets.retry();
    settle('onload', ICON);

    expect(rules()).toContain('.icon-play');
  });

  it('shows a picture behind the deck, dimmed with the color of the deck', () => {
    assets.use(root, theme({}, { deck: { file: PHOTO, fit: 'cover', opacity: 0.25 } }), 'dark');
    expect(deck()).toBe('');

    settle('onload', PHOTO);

    expect(deck()).toBe(
      `linear-gradient(rgba(16, 32, 48, 0.75), rgba(16, 32, 48, 0.75)), url("/files/${PHOTO}")`);
    expect(root.style.getPropertyValue('--theme-image-deck-size')).toBe('auto, cover');
    expect(root.style.getPropertyValue('--theme-image-deck-repeat')).toBe('repeat, no-repeat');
  });

  it('ignores a picture that arrives after the theme or its mode has changed', () => {
    const image: ThemeImageValue = { file: PHOTO, fit: 'tile', opacity: 1 };
    assets.use(root, theme({ play: ICON }, { deck: image }), 'dark');
    assets.use(root, theme({ play: OTHER }, { deck: image }), 'light');
    settle('onload', ICON);
    settle('onload', PHOTO);

    expect(rules()).toBe('');
    expect(deck()).toBe('');

    assets.use(root, theme({}, { deck: image }), 'dark');
    expect(deck()).toContain(PHOTO);
    expect(FakeImage.of(PHOTO).length).toBe(1);
  });

  it('lets nothing but known names reach the stylesheet', () => {
    const hostile = theme(
      { 'x{}*': ICON, play: '../../evil.png', pause: `${ICON}")}*{color:red` },
      {
        deck: { file: 'https://example.com/a.png', fit: 'cover', opacity: 1 },
        navigation: { file: PHOTO, fit: 'constructor' as 'cover', opacity: 1 },
      });

    assets.use(root, hostile, 'dark');

    expect(FakeImage.all).toEqual([]);
  });
});
