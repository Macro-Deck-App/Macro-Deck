import { Injectable, computed, effect, inject, signal, untracked } from '@angular/core';
import { filter, take } from 'rxjs';
import { ActionParameterType, AppStrings, ConfigFlowAuthorizedNotification, ConfigFlowStepDto, LocalizedText, SubmitConfigFlowStepResponse, UiConfigEntryPoints, UiConfigEvents, resolveLocalizedText } from '@macro-deck/runtime';
import { ApiService, LocalizationService, UiSessionHandle, UiSessionService } from '@shared';
import type { UiNode, UiNodeEvent } from '@macro-deck/runtime';
import { isFieldVisible } from '../domain/parameter-visibility.util';
import { ExternalLinkService } from './external-link.service';

const PROVIDER_RELOADED = 'PROVIDER_RELOADED';

interface StepSnapshot {
  step: ConfigFlowStepDto;
  values: Record<string, unknown>;
  storedSecretFields: ReadonlySet<string>;
  clearedSecretFields: ReadonlySet<string>;
}

@Injectable({ providedIn: 'root' })
export class ConfigFlowService {
  private readonly api = inject(ApiService);
  private readonly externalLinks = inject(ExternalLinkService);
  private readonly localization = inject(LocalizationService);
  private readonly uiSessions = inject(UiSessionService);

  private readonly session = signal<UiSessionHandle | null>(null);

  readonly root = computed<UiNode | null>(() => this.session()?.root() ?? null);

  readonly integrationId = signal<string | null>(null);
  readonly flowId = signal<string | null>(null);
  readonly step = signal<ConfigFlowStepDto | null>(null);
  readonly values = signal<Record<string, unknown>>({});
  readonly fieldErrors = signal<Record<string, string>>({});
  readonly message = signal<string | null>(null);
  readonly storedSecretFields = signal<ReadonlySet<string>>(new Set());
  private readonly clearedSecretFields = signal<ReadonlySet<string>>(new Set());
  private readonly history = signal<StepSnapshot[]>([]);

  readonly starting = signal(false);
  readonly submitting = signal(false);
  readonly runningAction = signal<string | null>(null);
  readonly notSupported = signal(false);
  readonly done = signal(false);

  readonly waitingForAuth = signal(false);

  readonly canGoBack = computed(() => this.history().length > 0);

  readonly canSubmit = computed(() => this.canSubmitWith(this.values()));

  private touched = new Set<string>();
  private treeGeneration = 0;
  private retainedRoot: UiNode | null = null;
  private shownRoot: UiNode | null = null;
  private replayPending = false;
  private replayedGeneration = 0;

  constructor() {
    effect(() => {
      const session = this.session();
      if (!session) return;
      const generation = session.generation();
      const root = session.root();
      untracked(() => this.replayDraft(session, generation, root));
    });
  }

  canSubmitWith(values: Record<string, unknown>): boolean {
    const step = this.step();
    if (!step) return false;
    const siblings = [...step.fields, ...(step.advancedFields ?? [])];
    return step.fields.every(field => {
      if (!field.required || !isFieldVisible(field, siblings, values)) return true;
      const value = values[field.name];
      if (this.storedSecretFields().has(field.name)) return true;
      if (Array.isArray(value)) return value.length > 0;
      return value !== undefined && value !== null && value !== '';
    });
  }

  async start(integrationId: string, options?: { title?: string; entryId?: string }): Promise<void> {
    this.reset();
    this.integrationId.set(integrationId);
    this.starting.set(true);

    try {
      const response = options?.entryId
        ? await this.api.startEditConfigFlow(integrationId, options.entryId)
        : options?.title !== undefined
          ? await this.api.startNewConfigFlow(integrationId, options.title)
          : await this.api.startConfigFlow(integrationId);
      if (!response.supported || !response.flowId || !response.step) {
        this.notSupported.set(true);
        return;
      }
      this.flowId.set(response.flowId);
      this.storedSecretFields.set(new Set(response.storedSecretFields ?? []));
      this.applyStep(response.step, response.initialValues ?? {});

      if (response.supportsConfigUi) {
        this.session.set(this.uiSessions.open({
          kind: 'config',
          entryPoint: UiConfigEntryPoints.IntegrationConfig,
          integrationId,
          flowId: response.flowId,
          configUiModelVersion: response.configUiModelVersion ?? 0,
        }));
      }
    } finally {
      this.starting.set(false);
    }
  }

  sendTreeEvent(event: UiNodeEvent): void {
    if (event.name === UiConfigEvents.Change) this.touched.add(event.nodeId);
    this.session()?.send(event);
  }

  // A reopened session renders the provider's defaults, and Submit reads the rendered values.
  private replayDraft(session: UiSessionHandle, generation: number, root: UiNode | null): void {
    if (generation !== this.treeGeneration) {
      this.treeGeneration = generation;
      this.retainedRoot = this.shownRoot;
      this.replayPending = generation > 1;
    }
    if (root) this.shownRoot = root;
    if (!this.replayPending || !root || root === this.retainedRoot) return;
    this.replayPending = false;

    // A replay the new code faulted on must not be replayed into the session that reopens after it.
    const reason = session.reopenReason?.() ?? null;
    if (reason !== PROVIDER_RELOADED && this.replayedGeneration === generation - 1) return;

    const values = this.values();
    const names = [...this.touched].filter(name => name in values);
    if (names.length === 0) return;

    this.replayedGeneration = generation;
    for (const name of names) {
      session.send({ nodeId: name, name: UiConfigEvents.Change, data: values[name] });
    }
  }

  setValue(name: string, value: unknown): void {
    this.clearedSecretFields.update(current => {
      if (!current.has(name)) return current;
      const next = new Set(current);
      next.delete(name);
      return next;
    });
    this.values.update(current => ({ ...current, [name]: value }));
  }

  clearStoredSecret(name: string): void {
    this.clearedSecretFields.update(current => new Set(current).add(name));
    this.storedSecretFields.update(current => {
      const next = new Set(current);
      next.delete(name);
      return next;
    });
    this.values.update(current => {
      const next = { ...current };
      delete next[name];
      return next;
    });
  }

  async submit(): Promise<void> {
    const step = this.step();
    if (!step) return;
    await this.submitStep(step.stepId, this.values());
  }

  async runAction(actionId: string): Promise<void> {
    const step = this.step();
    const flowId = this.flowId();
    const integrationId = this.integrationId();
    if (!step || !flowId || !integrationId || this.submitting()) return;

    this.runningAction.set(actionId);
    try {
      await this.send(false, () =>
        this.api.runConfigFlowAction(integrationId, {
          flowId,
          stepId: step.stepId,
          actionId,
          values: this.values(),
          clearedSecretFields: [...this.clearedSecretFields()],
          stepIndex: this.history().length,
        }),
      );
    } finally {
      this.runningAction.set(null);
    }
  }

  back(): void {
    const snapshot = this.history().at(-1);
    if (!snapshot || this.submitting()) return;
    this.history.update(current => current.slice(0, -1));
    this.step.set(snapshot.step);
    this.values.set(snapshot.values);
    this.touched = new Set();
    this.storedSecretFields.set(snapshot.storedSecretFields);
    this.clearedSecretFields.set(snapshot.clearedSecretFields);
    this.fieldErrors.set({});
    this.message.set(null);
  }

  private async submitStep(stepId: string, values: Record<string, unknown>): Promise<void> {
    const flowId = this.flowId();
    const integrationId = this.integrationId();
    if (!flowId || !integrationId) return;

    await this.send(true, () =>
      this.api.submitConfigFlowStep(integrationId, {
        flowId,
        stepId,
        values,
        clearedSecretFields: [...this.clearedSecretFields()],
        stepIndex: this.history().length,
      }),
    );
  }

  private async send(advances: boolean, request: () => Promise<SubmitConfigFlowStepResponse>): Promise<void> {
    const previous = this.snapshot();
    this.submitting.set(true);
    this.message.set(null);
    this.fieldErrors.set({});

    try {
      const response = await request();

      if (response.error) {
        this.message.set(this.resolveMessage(response.error.message));
        return;
      }

      switch (response.kind) {
        case 'Step':
          if (!response.step) break;
          if (advances) {
            if (previous) this.history.update(current => [...current, previous]);
            this.applyStep(response.step);
          } else if (response.step.stepId === previous?.step.stepId) {
            this.reapplyStep(response.step);
          } else {
            this.applyStep(response.step);
          }
          break;
        case 'Error':
          if (response.step) this.step.set(response.step);
          this.fieldErrors.set(this.resolveFieldErrors(response.fieldErrors));
          this.message.set(this.resolveMessage(response.message));
          break;
        case 'External':
          this.handleExternal(response.externalUrl, response.resumeStepId);
          break;
        case 'Complete':
          this.done.set(true);
          this.closeSession();
          break;
      }
    } finally {
      this.submitting.set(false);
    }
  }

  private handleExternal(url: string | undefined, resumeStepId: string | undefined): void {
    if (!url || !resumeStepId) {
      this.message.set(this.localization.translateKey(AppStrings.ConfigFlow.AuthorizationStartFailed));
      return;
    }

    const flowId = this.flowId();
    this.waitingForAuth.set(true);
    this.externalLinks.open(url);

    this.api
      .onNotification<ConfigFlowAuthorizedNotification>('ConfigFlowAuthorizedNotification')
      .pipe(
        filter(notification => notification.flowId === flowId),
        take(1),
      )
      .subscribe(notification => {
        this.waitingForAuth.set(false);
        if (!notification.success) {
          this.message.set(notification.error ?? this.localization.translateKey(AppStrings.ConfigFlow.AuthorizationIncomplete));
          return;
        }
        void this.submitStep(resumeStepId, {});
      });
  }

  private abandonUnfinishedFlow(): void {
    const flowId = this.flowId();
    const integrationId = this.integrationId();
    if (!flowId || !integrationId || this.done()) return;
    void this.api.abandonConfigFlow(integrationId, flowId).catch(() => undefined);
  }

  reset(): void {
    this.abandonUnfinishedFlow();
    this.closeSession();
    this.integrationId.set(null);
    this.flowId.set(null);
    this.step.set(null);
    this.values.set({});
    this.fieldErrors.set({});
    this.message.set(null);
    this.storedSecretFields.set(new Set());
    this.clearedSecretFields.set(new Set());
    this.history.set([]);
    this.starting.set(false);
    this.submitting.set(false);
    this.runningAction.set(null);
    this.notSupported.set(false);
    this.done.set(false);
    this.waitingForAuth.set(false);
  }

  private closeSession(): void {
    this.session()?.close();
    this.session.set(null);
    this.treeGeneration = 0;
    this.retainedRoot = null;
    this.shownRoot = null;
    this.replayPending = false;
    this.replayedGeneration = 0;
  }

  private resolveMessage(message: LocalizedText | undefined): string | null {
    return resolveLocalizedText(message, this.localization) || null;
  }

  private resolveFieldErrors(errors: Record<string, LocalizedText> | undefined): Record<string, string> {
    if (!errors) return {};

    return Object.fromEntries(
      Object.entries(errors)
        .map(([field, message]) => [field, resolveLocalizedText(message, this.localization)])
        .filter((entry): entry is [string, string] => Boolean(entry[1])),
    );
  }

  private snapshot(): StepSnapshot | null {
    const step = this.step();
    if (!step) return null;
    return {
      step,
      values: this.values(),
      storedSecretFields: this.storedSecretFields(),
      clearedSecretFields: this.clearedSecretFields(),
    };
  }

  private applyStep(step: ConfigFlowStepDto, initialValues: Record<string, unknown> = {}): void {
    this.step.set(step);
    this.values.set({ ...defaultValuesFor(step), ...initialValues });
    this.touched = new Set();
    this.fieldErrors.set({});
    this.message.set(null);
  }

  private reapplyStep(step: ConfigFlowStepDto): void {
    const current = this.values();
    const kept: Record<string, unknown> = {};
    for (const field of [...step.fields, ...(step.advancedFields ?? [])]) {
      if (field.name in current) kept[field.name] = current[field.name];
    }
    this.step.set(step);
    this.values.set({ ...defaultValuesFor(step), ...kept });
    this.fieldErrors.set({});
    this.message.set(null);
  }
}

function defaultValuesFor(step: ConfigFlowStepDto): Record<string, unknown> {
  const values: Record<string, unknown> = {};
  for (const field of step.fields) {
    if (field.defaultValue !== undefined && field.defaultValue !== null) {
      values[field.name] = field.defaultValue;
    } else if (field.type === ActionParameterType.Boolean) {
      values[field.name] = false;
    }
  }
  return values;
}
