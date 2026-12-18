import { ChangeDetectionStrategy, Component, computed, effect, inject, input, untracked } from '@angular/core';
import { AppStrings, IntegrationAiAgentSessionStatus, IpcIntegrationAiAgentAccount, IpcIntegrationAiAgentLimit, IpcIntegrationAiAgentSession } from '@macro-deck/runtime';
import { ApiService, ErrorBannerComponent, LocalizationService, LocalizedTextPipe, TranslatePipe } from '@shared';
import { EmptyStateComponent } from '../../../feedback/empty-state/empty-state.component';
import { LoadingStateComponent } from '../../../feedback/loading-state/loading-state.component';
import { VariableGroupHeaderComponent } from '../../../variables/variable-group-header.component';
import { VariableRowComponent } from '../../../variables/variable-row.component';
import { CapabilityDataLoader } from './capability-data-loader';

const STATUS_LABELS: Record<IntegrationAiAgentSessionStatus, string> = {
  Unknown: AppStrings.Widgets.AiAgents.Status.Unknown,
  Idle: AppStrings.Widgets.AiAgents.Status.Idle,
  Running: AppStrings.Widgets.AiAgents.Status.Running,
  WaitingForUser: AppStrings.Widgets.AiAgents.Status.WaitingForUser,
  Paused: AppStrings.Widgets.AiAgents.Status.Paused,
  Completed: AppStrings.Widgets.AiAgents.Status.Completed,
  Failed: AppStrings.Widgets.AiAgents.Status.Failed,
  Stopped: AppStrings.Widgets.AiAgents.Status.Stopped,
};

const STATUS_TONES: Record<IntegrationAiAgentSessionStatus, string> = {
  Unknown: 'Muted',
  Idle: 'Muted',
  Running: 'Ready',
  WaitingForUser: 'Warning',
  Paused: 'Muted',
  Completed: 'Ready',
  Failed: 'Unavailable',
  Stopped: 'Muted',
};

@Component({
  selector: 'app-integration-ai-agents-panel',
  standalone: true,
  imports: [EmptyStateComponent, ErrorBannerComponent, LoadingStateComponent, LocalizedTextPipe, TranslatePipe, VariableGroupHeaderComponent, VariableRowComponent],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './integration-ai-agents-panel.component.html',
  styleUrls: ['./capability-panel.scss'],
})
export class IntegrationAiAgentsPanelComponent {
  readonly integrationId = input.required<string>();

  private readonly api = inject(ApiService);
  private readonly localization = inject(LocalizationService);

  protected readonly loader = new CapabilityDataLoader('ai-agent-provider', id => this.api.getIntegrationAiAgents(id));

  protected readonly isEmpty = computed(() => {
    const data = this.loader.data();
    return !data || (data.sessions.length === 0 && data.accounts.length === 0 && data.pendingRequests === 0);
  });

  constructor() {
    effect(() => {
      const id = this.integrationId();
      untracked(() => void this.loader.load(id));
    });
  }

  protected statusLabel(session: IpcIntegrationAiAgentSession): string {
    return session.pendingRequests > 0
      ? this.openRequests(session.pendingRequests)
      : this.localization.translateKey(STATUS_LABELS[session.status] ?? AppStrings.Integrations.Detail.ValueUnknown);
  }

  protected statusTone(session: IpcIntegrationAiAgentSession): string {
    return session.pendingRequests > 0 ? 'Warning' : STATUS_TONES[session.status] ?? 'Muted';
  }

  protected openRequests(count: number): string {
    return this.localization.translateKey(AppStrings.Widgets.AiAgents.OpenRequests, { count });
  }

  protected subtitle(session: IpcIntegrationAiAgentSession): string | null {
    return [session.agentName, session.model, session.project].filter(Boolean).join(' · ') || null;
  }

  protected accountTitle(account: IpcIntegrationAiAgentAccount): string {
    return [account.name, account.plan].filter(Boolean).join(' · ');
  }

  protected limitValue(limit: IpcIntegrationAiAgentLimit): string {
    const used = typeof limit.usedPercent === 'number'
      ? this.localization.translateKey(AppStrings.Widgets.AiAgents.PercentUsed, { percent: String(Math.round(limit.usedPercent)) })
      : null;
    const resets = limit.resetsAt
      ? this.localization.translateKey(AppStrings.Integrations.Detail.AiAgents.ResetsAt, { time: this.format(limit.resetsAt) })
      : null;
    return [used, resets].filter(Boolean).join(' · ') || this.localization.translateKey(AppStrings.Integrations.Detail.ValueUnknown);
  }

  protected updatedAt(value: string): string {
    return this.localization.translateKey(AppStrings.Widgets.AiAgents.UpdatedAt, { time: this.format(value) });
  }

  protected format(value: string | null | undefined): string {
    if (!value) {
      return '';
    }
    const date = new Date(value);
    if (Number.isNaN(date.getTime())) {
      return value;
    }
    const { locale, hourCycle } = this.localization.timeLocale();
    return date.toLocaleString(locale, { hourCycle, dateStyle: 'medium', timeStyle: 'short' });
  }
}
