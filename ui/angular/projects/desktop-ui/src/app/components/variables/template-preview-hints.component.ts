import { ChangeDetectionStrategy, Component, input } from '@angular/core';
import { AppStrings } from '@macro-deck/runtime';
import { TranslatePipe } from '@shared';

@Component({
  selector: 'shared-template-preview-hints',
  standalone: true,
  imports: [TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @if (isRandom()) {
      <p class="template-hint">{{ strings.TemplateSampleHint | translate }}</p>
    }
    @if (followsChanges() === false) {
      <p class="template-hint">{{ strings.TemplateStaticHint | translate }}</p>
      @if (isRandom()) {
        <p class="template-hint">{{ strings.TemplateRefreshHint | translate: { action: (refreshActionName | translate) } }}</p>
      }
    }
  `,
  styles: [`
    .template-hint {
      margin: var(--space-1) 0 0;
      font-size: var(--text-sm);
      color: var(--color-text-secondary);
      line-height: 1.5;
    }
  `],
})
export class TemplatePreviewHintsComponent {
  readonly followsChanges = input<boolean | null | undefined>(null);
  readonly isRandom = input<boolean | null | undefined>(null);

  protected readonly strings = AppStrings.Variables.Manager;
  protected readonly refreshActionName = AppStrings.Integrations.Variables.Actions.RefreshTemplateName;
}
