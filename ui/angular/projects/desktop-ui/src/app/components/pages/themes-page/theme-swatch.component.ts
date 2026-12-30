import { ChangeDetectionStrategy, Component, computed, inject, input, signal } from '@angular/core';
import { themeColorCss, type ThemeInfo } from '@macro-deck/runtime';
import { ApiService } from '@shared';

const TILE_ROWS = 3;
const TILE_COLUMNS = 6;

@Component({
  selector: 'app-theme-swatch',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (image(); as url) {
      <img class="image" [src]="url" alt="" loading="lazy" (error)="failedImage.set(url)" />
    } @else {
      @for (variant of variants(); track variant.mode) {
        <span
          class="swatch"
          [style.--swatch-page]="variant.page"
          [style.--swatch-navigation]="variant.navigation"
          [style.--swatch-header]="variant.header"
          [style.--swatch-tile]="variant.tile"
          [style.--swatch-border]="variant.border"
          [style.--swatch-text]="variant.text"
          [style.--swatch-accent]="variant.accent">
          <span class="swatch-navigation"><i class="active"></i><i></i><i></i></span>
          <span class="swatch-header"><i></i></span>
          <span class="swatch-deck" [style.--swatch-columns]="columns()">
            @for (tile of tiles(); track tile) {
              <i [class.active]="tile === 2"></i>
            }
          </span>
        </span>
      }
    }
  `,
  styleUrl: './theme-swatch.component.scss',
  host: { 'aria-hidden': 'true' },
})
export class ThemeSwatchComponent {
  private readonly api = inject(ApiService);

  readonly theme = input.required<ThemeInfo>();

  protected readonly failedImage = signal<string | null>(null);
  protected readonly image = computed(() => {
    const file = this.theme().preview;
    const url = file ? this.api.getThemeAssetUrl(file) : null;
    return url === this.failedImage() ? null : url;
  });

  protected readonly variants = computed(() => {
    const colors = this.theme().previewColors;
    return (['light', 'dark'] as const).flatMap(mode => {
      const palette = colors[mode];
      return palette === undefined ? [] : [{
        mode,
        page: themeColorCss(palette['background.primary']),
        navigation: themeColorCss(palette['background.navigation']),
        header: themeColorCss(palette['background.header']),
        tile: themeColorCss(palette['background.tile']),
        border: themeColorCss(palette['border.default']),
        text: themeColorCss(palette['text.primary']),
        accent: themeColorCss(palette['accent']),
      }];
    });
  });
  protected readonly columns = computed(() => TILE_COLUMNS / Math.max(1, this.variants().length));
  protected readonly tiles = computed(() =>
    Array.from({ length: this.columns() * TILE_ROWS }, (_, index) => index));
}
