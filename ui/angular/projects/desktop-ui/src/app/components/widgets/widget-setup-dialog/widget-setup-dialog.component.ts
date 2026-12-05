import { ChangeDetectionStrategy, Component, EventEmitter, Input, OnInit, Output, ViewChild, computed, inject, signal } from '@angular/core';

import { AppStrings, GridWidget, WidgetData, resolveLocalizedText } from '@macro-deck/runtime';
import { ButtonComponent, LocalizationService, ModalComponent, TranslatePipe, WidgetTypeInfo, dismissModal } from '@shared';
import { ActionConfigSessionFlusher } from '../../action-builder/services/action-config-session-flusher.service';
import {
  WidgetConfigurationEditorComponent,
} from '../widget-editors/widget-configuration-editor/widget-configuration-editor.component';

@Component({
  selector: 'app-widget-setup-dialog',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [ModalComponent, ButtonComponent, TranslatePipe, WidgetConfigurationEditorComponent],
  templateUrl: './widget-setup-dialog.component.html',
  styleUrls: ['./widget-setup-dialog.component.scss'],
})
export class WidgetSetupDialogComponent implements OnInit {
  @Input({ required: true }) type!: WidgetTypeInfo;

  @Output() completed = new EventEmitter<Record<string, unknown>>();
  @Output() cancel = new EventEmitter<void>();

  @ViewChild(ModalComponent) private modal?: ModalComponent;

  private readonly localization = inject(LocalizationService);
  private readonly flusher = inject(ActionConfigSessionFlusher);

  protected widget!: GridWidget;
  protected readonly busy = signal(false);
  protected readonly heading = computed(() => this.localization.translateKey(AppStrings.Widgets.Setup.Title, {
    name: resolveLocalizedText(this.type.name, this.localization) || this.type.id,
  }));

  ngOnInit(): void {
    this.widget = {
      id: '',
      folderId: '',
      x: 0,
      y: 0,
      w: 1,
      h: 1,
      type: this.type.id,
      data: structuredClone(this.type.defaultData ?? {}) as unknown as WidgetData,
    };
  }

  async onAdd(): Promise<void> {
    if (this.busy()) return;
    this.busy.set(true);
    await this.flusher.flushAll();
    const data = structuredClone(this.widget.data) as unknown as Record<string, unknown>;
    dismissModal(this.modal, () => this.completed.emit(data));
  }

  onSkip(): void {
    if (this.busy()) return;
    const data = structuredClone(this.type.defaultData ?? {});
    dismissModal(this.modal, () => this.completed.emit(data));
  }

  onCancel(): void {
    dismissModal(this.modal, () => this.cancel.emit());
  }
}
