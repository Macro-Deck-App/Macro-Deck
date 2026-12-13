import {
  ChangeDetectionStrategy,
  Component,
  EventEmitter,
  Input,
  OnChanges,
  Output,
  SimpleChanges,
  ViewChild,
  computed,
  inject,
  signal,
  viewChild,
} from '@angular/core';

import { AppStrings, ConfigFlowStepDto, Strings, UiConfigEvents, UiConfigProperties, nodeBoolean, nodeText, resolveLocalizedText } from '@macro-deck/runtime';
import { ButtonComponent, LocalizationService, LocalizedTextPipe, ModalComponent, ToggleSwitchComponent, TranslatePipe, dismissModal } from '@shared';
import type { ActionParameterDef, UiNode, UiNodeEvent } from '@macro-deck/runtime';
import { isFieldVisible } from '../../domain/parameter-visibility.util';
import { ConfigFlowService } from '../../services/config-flow.service';
import { ExternalLinkService } from '../../services/external-link.service';
import { CopyValueComponent } from '../copy-value/copy-value.component';
import { UiTreeComponent } from '../ui-render/ui-tree.component';
import { ConfigFieldComponent } from './config-field.component';
import { ConfigFlowInstructionsComponent } from './config-flow-instructions.component';
import { ActionConfigSessionFlusher } from '../action-builder/services/action-config-session-flusher.service';

const COPY_FALLBACK_Z_INDEX = 1100;

@Component({
  selector: 'shared-config-flow-dialog',
  standalone: true,
  changeDetection: ChangeDetectionStrategy.OnPush,
  imports: [
    ModalComponent,
    ButtonComponent,
    ConfigFieldComponent,
    ToggleSwitchComponent,
    CopyValueComponent,
    ConfigFlowInstructionsComponent,
    UiTreeComponent,
    LocalizedTextPipe,
    TranslatePipe,
  ],
  template: `
    <shared-modal [heading]="title" [showFooter]="true" maxWidth="520px" (close)="onClose()">
      @if (flow.starting()) {
        <p class="cfd-status">{{ 'macrodeck:Common.Loading' | translate }}</p>
      } @else if (flow.notSupported()) {
        <p class="cfd-status">{{ 'macrodeck.app:ConfigFlow.NotSupported' | translate }}</p>
      } @else if (flow.done()) {
        <div class="cfd-done">
          <span class="cfd-check" aria-hidden="true">
            <span class="icon icon-check icon-md"></span>
          </span>
          <p>{{ 'macrodeck.app:ConfigFlow.SetupComplete' | translate }}</p>
        </div>
      } @else if (flow.waitingForAuth()) {
        <div class="cfd-waiting">
          <span class="cfd-spinner" aria-hidden="true"></span>
          <p>{{ 'macrodeck.app:ConfigFlow.WaitingForAuthorization' | translate }}</p>
          <p class="cfd-status">{{ 'macrodeck.app:ConfigFlow.CompleteLoginInBrowser' | translate }}</p>
          @if (flow.message()) {
            <div class="cfd-banner">{{ flow.message() }}</div>
          }
        </div>
      } @else if (root; as node) {
        @if (flow.message()) {
          <div class="cfd-banner">{{ flow.message() }}</div>
        }
        <shared-ui-tree [root]="node" (nodeEvent)="onTreeEvent($event)" />
      } @else if (flow.step(); as step) {
        @if (step.description) {
          <p class="cfd-description">{{ step.description | localizedText }}</p>
        }
        @if (step.values?.length) {
          <div class="cfd-values">
            @for (value of step.values; track $index) {
              <shared-copy-value
                [label]="value.label | localizedText"
                [value]="value.value"
                [fallbackZIndex]="copyFallbackZIndex" />
            }
          </div>
        }
        @if (step.instructions?.length) {
          <shared-config-flow-instructions
            [instructions]="step.instructions"
            [fallbackZIndex]="copyFallbackZIndex" />
        }
        @if (step.links?.length) {
          <div class="cfd-links">
            @for (link of step.links; track link.url) {
              <a
                class="cfd-doclink"
                [href]="link.url"
                target="_blank"
                rel="noopener noreferrer"
                (click)="onLinkClick($event, link.url)">
                <span>{{ link.label | localizedText }}</span>
                <span class="icon icon-external-link icon-xs" aria-hidden="true"></span>
              </a>
            }
          </div>
        }
        @if (flow.message()) {
          <div class="cfd-banner">{{ flow.message() }}</div>
        }
        @if (hasSetupContent(step) && step.fields.length) {
          <div class="cfd-config-separator"></div>
          <div class="cfd-config-label">{{ 'macrodeck.app:ConfigFlow.Configuration' | translate }}</div>
        }
        <div class="cfd-fields">
          @for (field of step.fields; track field.name) {
            @if (isVisible(field, step)) {
              <shared-config-field
                [field]="field"
                [value]="flow.values()[field.name]"
                [error]="flow.fieldErrors()[field.name] || null"
                [secretStored]="flow.storedSecretFields().has(field.name)"
                (clearSecret)="flow.clearStoredSecret(field.name)"
                (valueChange)="flow.setValue(field.name, $event)">
              </shared-config-field>
            }
          }
        </div>
        @if (step.advancedFields?.length) {
          <div class="cfd-advanced">
            <shared-toggle-switch
              [label]="advancedConfigurationLabel"
              [checked]="showAdvanced()"
              (changed)="onToggleAdvanced($event)">
            </shared-toggle-switch>
            @if (showAdvanced()) {
              <div class="cfd-fields">
                @for (field of step.advancedFields; track field.name) {
                  @if (isVisible(field, step)) {
                    <shared-config-field
                      [field]="field"
                      [value]="flow.values()[field.name]"
                      [error]="flow.fieldErrors()[field.name] || null"
                      [secretStored]="flow.storedSecretFields().has(field.name)"
                      (clearSecret)="flow.clearStoredSecret(field.name)"
                      (valueChange)="flow.setValue(field.name, $event)">
                    </shared-config-field>
                  }
                }
              </div>
            }
          </div>
        }
      }

      <div modal-footer>
        @if (flow.done()) {
          <shared-button variant="primary" (click)="onClose()">{{ 'macrodeck:Common.Done' | translate }}</shared-button>
        } @else if (flow.waitingForAuth()) {
          <shared-button variant="secondary" (click)="onClose()">{{ 'macrodeck:Common.Cancel' | translate }}</shared-button>
        } @else {
          @if (!root) {
            @for (action of flow.step()?.actions ?? []; track action.id) {
              <shared-button
                variant="secondary"
                [disabled]="flow.submitting()"
                [loading]="flow.runningAction() === action.id"
                (click)="onAction(action.id)">
                {{ action.label | localizedText }}
              </shared-button>
            }
          }
          @if (!root && flow.canGoBack()) {
            <shared-button variant="secondary" [disabled]="flow.submitting()" (click)="flow.back()">{{ 'macrodeck:Common.Back' | translate }}</shared-button>
          }
          <shared-button variant="secondary" (click)="onClose()">{{ 'macrodeck:Common.Cancel' | translate }}</shared-button>
          <shared-button
            variant="primary"
            [disabled]="!canContinue() || flow.submitting()"
            [loading]="flow.submitting() && !flow.runningAction()"
            (click)="onSubmit()">
            {{ submitLabel }}
          </shared-button>
        }
      </div>
    </shared-modal>
  `,
  styleUrls: ['./config-flow-dialog.component.scss'],
})
export class ConfigFlowDialogComponent implements OnChanges {
  protected readonly flow = inject(ConfigFlowService);
  private readonly externalLinks = inject(ExternalLinkService);
  private readonly localization = inject(LocalizationService);
  private readonly flusher = inject(ActionConfigSessionFlusher);

  protected readonly copyFallbackZIndex = COPY_FALLBACK_Z_INDEX;

  @Input() integrationId: string | null = null;
  @Input() entryId: string | null = null;
  @Input() configurationTitle: string | null = null;

  @Input() root: UiNode | null = null;

  @Output() closed = new EventEmitter<boolean>();

  @ViewChild(ModalComponent) private modal?: ModalComponent;
  private readonly tree = viewChild(UiTreeComponent);

  private readonly advancedOpened = signal(false);

  protected readonly showAdvanced = computed(() => {
    if (this.advancedOpened()) return true;
    const step = this.flow.step();
    if (!step) return false;
    const values = this.flow.values();
    return (step.advancedFields ?? []).some(field => {
      const value = values[field.name];
      return value !== undefined && value !== null && value !== '' && value !== false && this.isVisible(field, step);
    });
  });

  protected isVisible(field: ActionParameterDef, step: ConfigFlowStepDto): boolean {
    return isFieldVisible(field, [...step.fields, ...(step.advancedFields ?? [])], this.flow.values());
  }

  async ngOnChanges(changes: SimpleChanges): Promise<void> {
    if (changes['integrationId'] && this.integrationId) {
      this.advancedOpened.set(false);
      await this.flow.start(this.integrationId, {
        entryId: this.entryId ?? undefined,
        title: this.configurationTitle ?? undefined,
      });
    }
  }

  onToggleAdvanced(open: boolean): void {
    this.advancedOpened.set(open);

    if (!open) {
      for (const field of this.flow.step()?.advancedFields ?? []) {
        this.flow.setValue(field.name, '');
      }
    }
  }

  get title(): string {
    if (this.root) {
      const title =
        nodeText(this.root, UiConfigProperties.Title, this.localization)
        ?? nodeText(this.root, UiConfigProperties.Label, this.localization);
      return title ?? this.localization.translateKey(Strings.ConfigFlow.SetUpIntegration);
    }

    const step = this.flow.step();
    const stepTitle = step ? resolveLocalizedText(step.title, this.localization) : '';
    return stepTitle || this.localization.translateKey(Strings.ConfigFlow.SetUpIntegration);
  }

  get submitLabel(): string {
    return this.localization.translateKey(Strings.Common.Continue);
  }

  get advancedConfigurationLabel(): string {
    return this.localization.translateKey(AppStrings.ConfigFlow.AdvancedConfiguration);
  }

  protected hasSetupContent(step: ConfigFlowStepDto): boolean {
    return !!step.description || !!step.values?.length || !!step.instructions?.length;
  }

  protected canContinue(): boolean {
    if (!this.root) return this.flow.canSubmit();
    return nodeBoolean(this.root, UiConfigProperties.CanSubmit) ?? this.flow.canSubmitWith(this.shownValues());
  }

  async onSubmit(): Promise<void> {
    await this.flusher.flushAll();
    if (this.root) {
      const current = this.flow.values();
      for (const [name, value] of Object.entries(this.shownValues())) {
        if (value !== current[name]) this.flow.setValue(name, value);
      }
    }
    await this.flow.submit();
  }

  async onAction(actionId: string): Promise<void> {
    await this.flusher.flushAll();
    await this.flow.runAction(actionId);
  }

  // Read from the renderer, not from the flow: a keystroke reaches the tree's overlay before any
  // change event or plugin patch reaches the flow's values.
  private shownValues(): Record<string, unknown> {
    const step = this.flow.step();
    const tree = this.tree();
    const values = { ...this.flow.values() };
    if (!step || !tree) return values;
    for (const field of [...step.fields, ...(step.advancedFields ?? [])]) {
      const value = tree.renderedValue(field.name);
      if (value !== undefined) values[field.name] = value;
    }
    return values;
  }

  protected onTreeEvent(event: UiNodeEvent): void {
    this.flow.sendTreeEvent(event);

    if (event.name === UiConfigEvents.Change) {
      this.flow.setValue(event.nodeId, event.data);
      return;
    }

    if (!this.root || event.nodeId !== this.root.id) return;

    switch (event.name) {
      case UiConfigEvents.Submit:
        void this.onSubmit();
        break;
      case UiConfigEvents.Cancel:
        this.onClose();
        break;
    }
  }

  onLinkClick(event: MouseEvent, url: string): void {
    event.preventDefault();
    this.externalLinks.open(url);
  }

  onClose(): void {
    dismissModal(this.modal, () => {
      const completed = this.flow.done();
      this.flow.reset();
      this.closed.emit(completed);
    });
  }
}
