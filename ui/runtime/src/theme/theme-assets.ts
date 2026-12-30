import type { HostTheme, ThemeImageValue, ThemeVariantMode } from '../protocol/messages/themes';
import { withAlpha } from './theme-color';

const ICON_NAME = /^[a-z0-9]+(-[a-z0-9]+)*$/;
const ASSET_NAME = /^[0-9a-f]{64}\.(png|jpg)$/;
const STYLE_ID = 'theme-icons';
const WRITE_DELAY_MS = 30;

const IMAGE_SURFACES: Record<string, string> = {
  navigation: 'background.navigation',
  deck: 'background.primary',
};

const IMAGE_FITS: Record<string, [size: string, repeat: string]> = {
  cover: ['cover', 'no-repeat'],
  contain: ['contain', 'no-repeat'],
  tile: ['auto', 'repeat'],
};

type LoadState = 'loading' | 'loaded' | 'failed';

interface WantedImage {
  slot: string;
  image: ThemeImageValue;
  surface: string;
}

export class ThemeAssets {
  private readonly states: Record<string, LoadState | undefined> = {};
  private root: HTMLElement | null = null;
  private icons: Array<[name: string, file: string]> = [];
  private images: WantedImage[] = [];
  private writeScheduled = false;

  constructor(private readonly fileUrl: (file: string) => string) {}

  use(root: HTMLElement, theme: HostTheme | null, mode: ThemeVariantMode): void {
    this.root = root;
    this.icons = wantedIcons(theme);
    this.images = wantedImages(theme, mode);
    this.wantedFiles().forEach(file => this.load(file));
    this.write();
  }

  retry(): void {
    const failed = this.wantedFiles().filter(file => this.states[file] === 'failed');
    failed.forEach(file => {
      this.states[file] = undefined;
      this.load(file);
    });
  }

  private wantedFiles(): string[] {
    return this.icons.map(icon => icon[1]).concat(this.images.map(wanted => wanted.image.file));
  }

  private load(file: string): void {
    if (this.states[file] !== undefined) return;
    this.states[file] = 'loading';
    const image = new Image();
    image.onload = () => {
      this.states[file] = 'loaded';
      this.scheduleWrite();
    };
    image.onerror = () => {
      this.states[file] = 'failed';
    };
    image.src = this.fileUrl(file);
  }

  private scheduleWrite(): void {
    if (this.writeScheduled) return;
    this.writeScheduled = true;
    setTimeout(() => {
      this.writeScheduled = false;
      this.write();
    }, WRITE_DELAY_MS);
  }

  private write(): void {
    if (this.root === null) return;
    this.writeIcons(this.root.ownerDocument);
    const slots = Object.keys(IMAGE_SURFACES);
    for (let index = 0; index < slots.length; index++) this.writeImage(this.root, slots[index]);
  }

  private writeIcons(document: Document): void {
    const rules = this.icons
      .filter(icon => this.states[icon[1]] === 'loaded')
      .map(icon => {
        const url = this.cssUrl(icon[1]);
        return `.icon-${icon[0]}:not(.widget-icon-glyph):not(.widget-list-jump-icon)`
          + `{-webkit-mask-image:${url};mask-image:${url}}`;
      })
      .join('\n');
    let style = document.getElementById(STYLE_ID);
    if (style === null) {
      if (rules === '') return;
      style = document.createElement('style');
      style.id = STYLE_ID;
      document.head.appendChild(style);
    }
    if (style.textContent !== rules) style.textContent = rules;
  }

  private writeImage(root: HTMLElement, slot: string): void {
    const property = `--theme-image-${slot}`;
    const wanted = this.images.filter(image => image.slot === slot && this.states[image.image.file] === 'loaded')[0];
    if (wanted === undefined) {
      root.style.removeProperty(property);
      root.style.removeProperty(`${property}-size`);
      root.style.removeProperty(`${property}-repeat`);
      return;
    }
    const [size, repeat] = IMAGE_FITS[wanted.image.fit];
    const veil = withAlpha(wanted.surface, 1 - wanted.image.opacity);
    root.style.setProperty(property, `linear-gradient(${veil}, ${veil}), ${this.cssUrl(wanted.image.file)}`);
    root.style.setProperty(`${property}-size`, `auto, ${size}`);
    root.style.setProperty(`${property}-repeat`, `repeat, ${repeat}`);
  }

  private cssUrl(file: string): string {
    return `url("${this.fileUrl(file).replace(/["\\\n]/g, encodeURIComponent)}")`;
  }
}

function wantedIcons(theme: HostTheme | null): Array<[string, string]> {
  const icons = theme?.icons ?? {};
  const wanted: Array<[string, string]> = [];
  Object.keys(icons).forEach(name => {
    const file = icons[name];
    if (ICON_NAME.test(name) && isAssetName(file)) wanted.push([name, file]);
  });
  return wanted;
}

function wantedImages(theme: HostTheme | null, mode: ThemeVariantMode): WantedImage[] {
  const variant = theme?.variants[mode];
  const images = variant?.images ?? {};
  const wanted: WantedImage[] = [];
  Object.keys(IMAGE_SURFACES).forEach(slot => {
    const image = images[slot];
    const surface = variant?.colors[IMAGE_SURFACES[slot]];
    if (image && surface && isAssetName(image.file) && IMAGE_FITS.hasOwnProperty(image.fit)
      && image.opacity >= 0 && image.opacity <= 1) {
      wanted.push({ slot, image, surface: surface.color });
    }
  });
  return wanted;
}

function isAssetName(file: unknown): file is string {
  return typeof file === 'string' && ASSET_NAME.test(file);
}
