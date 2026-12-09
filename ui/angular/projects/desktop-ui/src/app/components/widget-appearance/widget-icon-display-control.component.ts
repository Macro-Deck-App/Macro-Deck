import { DOCUMENT } from '@angular/common';
import { ChangeDetectionStrategy, Component, ElementRef, EventEmitter, Input, OnChanges, OnDestroy, Output, SimpleChanges, ViewChild, inject } from '@angular/core';
import { FormsModule } from '@angular/forms';
import {
  AppStrings,
  DEFAULT_ICON_DISPLAY,
  ICON_DISPLAY_LIMITS,
  WidgetIconDisplay,
  WidgetIconFit,
  createTintFilterHold,
  holdTintFilter,
  iconDisplayStyle,
  releaseTintFilter,
  resolveIconDisplay,
  supportsFilterTint,
} from '@macro-deck/runtime';
import { ButtonComponent, InputComponent, LocalizationService, SegmentedControlComponent, SegmentedOption, TranslatePipe } from '@shared';

export type WidgetIconDisplayField = 'fit' | 'zoom' | 'offsetX' | 'offsetY' | 'opacity';

type NumericField = Exclude<WidgetIconDisplayField, 'fit'>;

const WHEEL_ZOOM_STEP = 10;

@Component({
  selector: 'shared-widget-icon-display-control',
  standalone: true,
  imports: [FormsModule, ButtonComponent, InputComponent, SegmentedControlComponent, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './widget-icon-display-control.component.html',
  styleUrls: ['./widget-icon-display-control.component.scss'],
})
export class WidgetIconDisplayControlComponent implements OnChanges, OnDestroy {
  @Input() display: WidgetIconDisplay | undefined;
  @Input() actionMode = false;
  @Input() aspectRatio = 1;
  @Input() previewBackground: string | undefined;
  @Input() previewTint: string | undefined;
  @Input() iconUrl: string | null = null;
  @Input() resetActive = false;

  @Output() readonly displayChange = new EventEmitter<WidgetIconDisplay>();
  @Output() readonly resetRequested = new EventEmitter<void>();

  @ViewChild('frame') private frame?: ElementRef<HTMLElement>;

  private readonly localization = inject(LocalizationService);
  private readonly document = inject(DOCUMENT);
  private readonly tintFilter = createTintFilterHold();
  private tintFilterReference: string | null = null;

  protected readonly limits = ICON_DISPLAY_LIMITS;

  protected get dragHint(): string {
    return this.localization.translateKey(AppStrings.Widgets.Appearance.IconDisplay.DragHint);
  }
  protected get displayModeAriaLabel(): string {
    return this.localization.translateKey(AppStrings.Widgets.Appearance.IconDisplay.DisplayModeAriaLabel);
  }
  protected get unchangedPlaceholder(): string {
    return this.localization.translateKey(AppStrings.Widgets.Appearance.IconDisplay.Unchanged);
  }
  protected get resetTooltip(): string {
    return this.resetActive
      ? this.localization.translateKey(AppStrings.Widgets.Appearance.IconDisplay.ResetTooltip)
      : '';
  }
  protected get resetButtonLabel(): string {
    return this.localization.translateKey(
      this.actionMode
        ? AppStrings.Widgets.Appearance.IconDisplay.ResetFraming
        : AppStrings.Widgets.Appearance.IconDisplay.Reset,
    );
  }

  private dragPointerId: number | null = null;
  private dragOrigin = { x: 0, y: 0, offsetX: 0, offsetY: 0 };
  private pending: WidgetIconDisplay | null = null;
  private readonly held = new Map<NumericField, string | number | null>();

  ngOnChanges(changes: SimpleChanges): void {
    if (changes['display']) {
      this.pending = null;
    }
    if (changes['previewTint']) {
      const tint = this.previewTint && /^#[0-9a-f]{6}([0-9a-f]{2})?$/i.test(this.previewTint) && supportsFilterTint()
        ? this.previewTint
        : null;
      this.tintFilterReference = holdTintFilter(this.tintFilter, this.document, tint);
    }
  }

  ngOnDestroy(): void {
    releaseTintFilter(this.tintFilter);
  }

  protected get masksTint(): boolean {
    return !!this.previewTint && this.tintFilterReference === null;
  }

  private get current(): WidgetIconDisplay | undefined {
    return this.pending ?? this.display;
  }

  protected get fitOptions(): SegmentedOption[] {
    const S = AppStrings.Widgets.Appearance.IconDisplay;
    const options: SegmentedOption[] = [
      { value: 'contain', label: this.localization.translateKey(S.Contain) },
      { value: 'cover', label: this.localization.translateKey(S.Cover) },
    ];
    return this.actionMode
      ? [{ value: '', label: this.localization.translateKey(S.Unchanged) }, ...options]
      : options;
  }

  protected get fitValue(): string {
    if (this.actionMode) {
      return this.current?.fit ?? '';
    }
    return resolveIconDisplay(this.current).fit;
  }

  protected get frameAspect(): string {
    const ratio = Number.isFinite(this.aspectRatio) && this.aspectRatio > 0 ? this.aspectRatio : 1;
    return `${ratio}`;
  }

  protected get previewStyle(): Record<string, string> {
    const style = iconDisplayStyle(this.current);
    return this.tintFilterReference === null ? style : { ...style, filter: this.tintFilterReference };
  }

  protected get tintStyle(): Record<string, string> {
    const style = iconDisplayStyle(this.current);
    const mask = `url("${(this.iconUrl ?? '').replace(/["\\]/g, '\\$&')}")`;
    return {
      transform: style['transform'],
      opacity: style['opacity'],
      'background-color': this.previewTint ?? '',
      'mask-image': mask,
      '-webkit-mask-image': mask,
      'mask-size': style['object-fit'],
      '-webkit-mask-size': style['object-fit'],
      'mask-position': 'center',
      '-webkit-mask-position': 'center',
      'mask-repeat': 'no-repeat',
      '-webkit-mask-repeat': 'no-repeat',
    };
  }

  protected numberValue(field: NumericField): number | '' {
    const stored = this.current?.[field];
    if (typeof stored === 'number' && Number.isFinite(stored)) {
      return stored;
    }
    return this.actionMode ? '' : DEFAULT_ICON_DISPLAY[field];
  }

  protected onFitChange(value: string): void {
    this.emit({ fit: (value || undefined) as WidgetIconFit | undefined });
  }

  protected onNumberChange(field: NumericField, value: string | number): void {
    if (value === '' || value === null || value === undefined) {
      this.emit({ [field]: this.actionMode ? undefined : DEFAULT_ICON_DISPLAY[field] });
      return;
    }
    this.emit({ [field]: this.clamp(field, +value) });
  }

  protected onNumberTyped(field: NumericField, value: string | number | null): void {
    const storedAsTyped = value === '' || value === null
      ? this.actionMode
      : Number.isFinite(+value) && this.clamp(field, +value) === +value;
    if (storedAsTyped) {
      this.onNumberChange(field, value ?? '');
      return;
    }
    this.held.set(field, value);
  }

  protected onNumberLeft(field: NumericField): void {
    if (!this.held.has(field)) return;
    this.onNumberChange(field, this.held.get(field) ?? '');
  }

  protected onReset(): void {
    this.resetRequested.emit();
  }

  protected onPointerDown(event: PointerEvent): void {
    if (event.button !== 0 || !this.iconUrl) {
      return;
    }
    event.preventDefault();
    const current = resolveIconDisplay(this.current);
    this.dragPointerId = event.pointerId;
    this.dragOrigin = { x: event.clientX, y: event.clientY, offsetX: current.offsetX, offsetY: current.offsetY };
    (event.target as HTMLElement).setPointerCapture?.(event.pointerId);
  }

  protected onPointerMove(event: PointerEvent): void {
    if (this.dragPointerId !== event.pointerId) {
      return;
    }
    const box = this.frame?.nativeElement.getBoundingClientRect();
    if (!box || box.width === 0 || box.height === 0) {
      return;
    }

    const current = resolveIconDisplay(this.current);
    const offsetX = this.clamp('offsetX',
      this.dragOrigin.offsetX + ((event.clientX - this.dragOrigin.x) / box.width) * 100);
    const offsetY = this.clamp('offsetY',
      this.dragOrigin.offsetY + ((event.clientY - this.dragOrigin.y) / box.height) * 100);

    if (offsetX !== current.offsetX || offsetY !== current.offsetY) {
      this.emit({ offsetX, offsetY });
    }
  }

  protected onPointerUp(event: PointerEvent): void {
    if (this.dragPointerId === event.pointerId) {
      this.dragPointerId = null;
      (event.target as HTMLElement).releasePointerCapture?.(event.pointerId);
    }
  }

  protected onWheel(event: WheelEvent): void {
    if (!this.iconUrl) {
      return;
    }
    event.preventDefault();
    const current = resolveIconDisplay(this.current).zoom;
    const zoom = this.clamp('zoom', current + (event.deltaY < 0 ? WHEEL_ZOOM_STEP : -WHEEL_ZOOM_STEP));
    if (zoom !== current) {
      this.emit({ zoom });
    }
  }

  private emit(patch: Partial<WidgetIconDisplay>): void {
    for (const field of Object.keys(patch)) this.held.delete(field as NumericField);
    this.pending = { ...this.current, ...patch };
    this.displayChange.emit(this.pending);
  }

  private clamp(field: NumericField, value: number): number {
    if (!Number.isFinite(value)) {
      return DEFAULT_ICON_DISPLAY[field];
    }
    const bounds = field === 'zoom'
      ? this.limits.zoom
      : field === 'opacity' ? this.limits.opacity : this.limits.offset;
    const scale = field === 'opacity' ? 1 : 10;
    const clamped = Math.min(bounds.max, Math.max(bounds.min, value));
    return (Math.sign(clamped) * Math.round(Math.abs(clamped) * scale)) / scale || 0;
  }
}
