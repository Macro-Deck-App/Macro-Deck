import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';
import { ActionParameterType, ConfigFlowAuthorizedNotification, ConfigFlowStepDto, RunConfigFlowActionRequest, StartConfigFlowResponse, SubmitConfigFlowStepRequest, SubmitConfigFlowStepResponse, UiConfigEvents, UiNode, UiNodeEvent } from '@macro-deck/runtime';
import { ApiService, UiSessionHandle, UiSessionRejection, UiSessionService } from '@shared';
import { ConfigFlowService } from './config-flow.service';
import { ExternalLinkService } from './external-link.service';

const AUTH_URL = 'https://accounts.spotify.com/authorize?client_id=abc';

describe('ConfigFlowService', () => {
  let service: ConfigFlowService;
  let openedLinks: string[];
  let submitted: SubmitConfigFlowStepRequest[];
  let actions: RunConfigFlowActionRequest[];
  let actionResponses: SubmitConfigFlowStepResponse[];
  let submitResponses: SubmitConfigFlowStepResponse[];
  let notifications: Subject<ConfigFlowAuthorizedNotification>;
  let editResponse: StartConfigFlowResponse;
  let abandoned: { integrationId: string; flowId: string }[];

  beforeEach(() => {
    abandoned = [];
    openedLinks = [];
    submitted = [];
    actions = [];
    actionResponses = [];
    submitResponses = [];
    notifications = new Subject<ConfigFlowAuthorizedNotification>();
    editResponse = {
      supported: true,
      flowId: 'flow-edit',
      step: {
        stepId: 'connection',
        fields: [
          { name: 'host', type: ActionParameterType.String, description: '', required: true },
          { name: 'password', type: ActionParameterType.Password, description: '', required: false },
        ],
      },
      initialValues: { host: 'studio.local' },
      storedSecretFields: ['password'],
    };

    const api = {
      startConfigFlow: (): Promise<StartConfigFlowResponse> =>
        Promise.resolve({
          supported: true,
          flowId: 'flow-1',
          step: { stepId: 'credentials', title: 'Connect Spotify', fields: [] },
        }),
      startEditConfigFlow: (): Promise<StartConfigFlowResponse> => Promise.resolve(editResponse),
      startNewConfigFlow: (): Promise<StartConfigFlowResponse> => Promise.resolve(editResponse),
      submitConfigFlowStep: (_integrationId: string, request: SubmitConfigFlowStepRequest) => {
        submitted.push(request);
        return Promise.resolve(submitResponses.shift() ?? { kind: 'Complete' as const });
      },
      runConfigFlowAction: (_integrationId: string, request: RunConfigFlowActionRequest) => {
        actions.push(request);
        return Promise.resolve(actionResponses.shift() ?? { kind: 'Complete' as const });
      },
      abandonConfigFlow: (integrationId: string, flowId: string): Promise<void> => {
        abandoned.push({ integrationId, flowId });
        return Promise.resolve();
      },
      onNotification: () => notifications.asObservable(),
    };

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ConfigFlowService,
        { provide: ApiService, useValue: api },
        { provide: ExternalLinkService, useValue: { open: (url: string) => openedLinks.push(url) } },
      ],
    });
    service = TestBed.inject(ConfigFlowService);
  });

  async function startAndSubmitCredentials(): Promise<void> {
    await service.start('spotify');
    await service.submit();
  }

  it('opens an External step through the external-link service', async () => {
    // window.open is dropped by the desktop shell's WebView, which left the consent page
    // unopened and the flow waiting forever (issue #133).
    submitResponses.push({ kind: 'External', externalUrl: AUTH_URL, resumeStepId: 'authorize' });

    await startAndSubmitCredentials();

    expect(openedLinks).toEqual([AUTH_URL]);
    expect(service.waitingForAuth()).toBeTrue();
  });

  it('submits the resume step once the authorization callback arrives', async () => {
    submitResponses.push({ kind: 'External', externalUrl: AUTH_URL, resumeStepId: 'authorize' });
    submitResponses.push({ kind: 'Complete' });

    await startAndSubmitCredentials();
    notifications.next({ flowId: 'flow-1', success: true });
    await Promise.resolve();

    expect(service.waitingForAuth()).toBeFalse();
    expect(submitted.map(request => request.stepId)).toEqual(['credentials', 'authorize']);
  });

  it('reports a failed authorization instead of resuming', async () => {
    submitResponses.push({ kind: 'External', externalUrl: AUTH_URL, resumeStepId: 'authorize' });

    await startAndSubmitCredentials();
    notifications.next({ flowId: 'flow-1', success: false, error: 'Access denied' });

    expect(service.message()).toBe('Access denied');
    expect(submitted.map(request => request.stepId)).toEqual(['credentials']);
  });

  it('opens nothing and reports an External step without a url', async () => {
    submitResponses.push({ kind: 'External', resumeStepId: 'authorize' });

    await startAndSubmitCredentials();

    expect(openedLinks).toEqual([]);
    expect(service.waitingForAuth()).toBeFalse();
    expect(service.message()).toBe('Authorization could not be started. Please try again.');
  });

  it('resolves localized config-flow messages before rendering them', async () => {
    submitResponses.push({
      kind: 'Error',
      message: {
        $localized: {
          scope: 'macrodeck.app',
          key: 'Integrations.Obs.Config.ConnectionFailed',
          arguments: {
            host: '127.0.0.1',
            port: 4455,
            details: {
              $localized: { scope: 'macrodeck.app', key: 'Integrations.Obs.Config.ConnectionRefused' },
            },
          },
        },
      },
      fieldErrors: {
        host: { $localized: { scope: 'macrodeck', key: 'Common.Done' } },
      },
    });

    await startAndSubmitCredentials();

    expect(service.message()).toBe('Could not connect to OBS at 127.0.0.1:4455. Connection refused.');
    expect(service.fieldErrors()).toEqual({ host: 'Done' });
  });

  it('resolves a localized transport error before rendering it', async () => {
    submitResponses.push({
      kind: 'Error',
      error: {
        code: 'FLOW_NOT_FOUND',
        message: { $localized: { scope: 'macrodeck', key: 'Common.Cancel' } },
      },
    });

    await startAndSubmitCredentials();

    expect(service.message()).toBe('Cancel');
  });

  const workspaceStep = { stepId: 'workspace', fields: [{ name: 'workspace', type: ActionParameterType.String, description: '', required: true }] };

  it('goes back to the previous step with the values entered there', async () => {
    submitResponses.push({ kind: 'Step', step: workspaceStep });
    await service.start('spotify');
    expect(service.canGoBack()).toBeFalse();
    service.setValue('clientId', 'abc');
    await service.submit();
    expect(service.step()?.stepId).toBe('workspace');
    expect(service.canGoBack()).toBeTrue();

    service.setValue('workspace', 'w1');
    service.back();

    expect(service.step()?.stepId).toBe('credentials');
    expect(service.values()).toEqual({ clientId: 'abc' });
    expect(service.canGoBack()).toBeFalse();
  });

  it('resubmits the earlier step with the corrected values after going back', async () => {
    submitResponses.push({ kind: 'Step', step: workspaceStep });
    submitResponses.push({ kind: 'Step', step: workspaceStep });
    await service.start('spotify');
    service.setValue('clientId', 'abc');
    await service.submit();
    service.back();

    service.setValue('clientId', 'xyz');
    await service.submit();

    expect(submitted.map(request => [request.stepId, request.stepIndex, request.values])).toEqual([
      ['credentials', 0, { clientId: 'abc' }],
      ['credentials', 0, { clientId: 'xyz' }],
    ]);
    expect(service.step()?.stepId).toBe('workspace');
    expect(service.canGoBack()).toBeTrue();
  });

  it('keeps the history untouched when the resubmitted step comes back with an error', async () => {
    submitResponses.push({ kind: 'Step', step: workspaceStep });
    submitResponses.push({ kind: 'Step', step: { stepId: 'confirm', fields: [] } });
    submitResponses.push({ kind: 'Error', step: workspaceStep, message: { $localized: { scope: 'macrodeck', key: 'Common.Cancel' } } });
    await service.start('spotify');
    await service.submit();
    service.setValue('workspace', 'w1');
    await service.submit();
    service.back();

    await service.submit();

    expect(submitted[2].stepIndex).toBe(1);
    expect(service.message()).toBe('Cancel');
    expect(service.step()?.stepId).toBe('workspace');
    expect(service.canGoBack()).toBeTrue();
    service.back();
    expect(service.step()?.stepId).toBe('credentials');
  });

  it('restores stored-secret markers when going back in an edit flow', async () => {
    submitResponses.push({ kind: 'Step', step: workspaceStep });
    await service.start('obs', { entryId: 'entry-a' });
    service.clearStoredSecret('password');
    await service.submit();

    service.back();
    expect(service.storedSecretFields().has('password')).toBeFalse();
    expect(service.values()).toEqual({ host: 'studio.local' });

    await service.submit();
    expect(submitted[1].clearedSecretFields).toEqual(['password']);
  });

  it('lets the user go back to the step that started an authorization', async () => {
    submitResponses.push({ kind: 'External', externalUrl: AUTH_URL, resumeStepId: 'authorize' });
    submitResponses.push({ kind: 'Step', step: workspaceStep });
    await service.start('spotify');
    service.setValue('clientId', 'abc');
    await service.submit();
    notifications.next({ flowId: 'flow-1', success: true });
    await Promise.resolve();
    await Promise.resolve();
    expect(service.step()?.stepId).toBe('workspace');

    service.back();

    expect(service.step()?.stepId).toBe('credentials');
    expect(service.values()).toEqual({ clientId: 'abc' });
  });

  it('preselects a step offered after an authorization and signs in again after going back', async () => {
    const calendarsStep = {
      stepId: 'calendars',
      fields: [{
        name: 'calendarIds',
        type: ActionParameterType.MultiSelect,
        description: '',
        required: true,
        defaultValue: ['cal-1', 'cal-3'],
      }],
    };
    submitResponses.push({ kind: 'External', externalUrl: AUTH_URL, resumeStepId: 'authorize' });
    submitResponses.push({ kind: 'Step', step: calendarsStep });
    submitResponses.push({ kind: 'External', externalUrl: AUTH_URL, resumeStepId: 'authorize' });
    await service.start('spotify');
    service.setValue('clientId', 'abc');
    await service.submit();
    notifications.next({ flowId: 'flow-1', success: true });
    await Promise.resolve();
    await Promise.resolve();

    expect(service.step()?.stepId).toBe('calendars');
    expect(service.values()).toEqual({ calendarIds: ['cal-1', 'cal-3'] });

    service.back();
    await service.submit();

    expect(submitted.map(request => request.stepId)).toEqual(['credentials', 'authorize', 'credentials']);
    expect(openedLinks).toEqual([AUTH_URL, AUTH_URL]);
    expect(service.waitingForAuth()).toBeTrue();
  });

  it('abandons a started flow on the host when it is closed unfinished', async () => {
    submitResponses.push({ kind: 'External', externalUrl: AUTH_URL, resumeStepId: 'authorize' });
    await startAndSubmitCredentials();

    service.reset();
    service.reset();

    expect(abandoned).toEqual([{ integrationId: 'spotify', flowId: 'flow-1' }]);
  });

  it('abandons nothing when a completed flow is closed', async () => {
    await startAndSubmitCredentials();

    const completed = service.done();

    service.reset();

    expect(completed).toBeTrue();
    expect(abandoned).toEqual([]);
  });

  it('abandons nothing when no flow was started', () => {
    service.reset();

    expect(abandoned).toEqual([]);
  });

  it('still closes the dialog state when the host cannot be told about the abandoned flow', async () => {
    const api = TestBed.inject(ApiService) as unknown as { abandonConfigFlow: () => Promise<void> };
    api.abandonConfigFlow = () => Promise.reject(new Error('offline'));
    await service.start('spotify');

    service.reset();
    await Promise.resolve();

    expect(service.flowId()).toBeNull();
    expect(service.integrationId()).toBeNull();
  });

  it('does not treat an empty array as satisfying a required MultiSelect field', () => {
    service.step.set({
      stepId: 'entities',
      fields: [{ name: 'entities', type: ActionParameterType.MultiSelect, description: '', required: true }],
    });
    service.values.set({ entities: [] });
    expect(service.canSubmit()).toBeFalse();

    service.setValue('entities', ['light.kitchen']);
    expect(service.canSubmit()).toBeTrue();
  });

  it('does not require a required field while its OnlyWhen condition hides it', () => {
    service.step.set({
      stepId: 'device',
      fields: [
        { name: 'brand', type: ActionParameterType.String, description: '', required: true },
        { name: 'model1', type: ActionParameterType.String, description: '', required: true, visibleWhen: { parameterName: 'brand', values: ['option1'] } },
        { name: 'model2', type: ActionParameterType.String, description: '', required: true, visibleWhen: { parameterName: 'brand', values: ['option2'] } },
      ],
    });
    service.values.set({ brand: 'option1', model1: 'm1' });
    expect(service.canSubmit()).toBeTrue();

    service.setValue('brand', 'option2');
    expect(service.canSubmit()).toBeFalse();
  });

  it('edits with non-secret initial values while retaining a stored password without exposing it', async () => {
    await service.start('obs', { entryId: 'entry-a' });

    expect(service.values()).toEqual({ host: 'studio.local' });
    expect(service.storedSecretFields().has('password')).toBeTrue();

    await service.submit();

    expect(submitted[0].values).toEqual({ host: 'studio.local' });
    expect(submitted[0].clearedSecretFields).toEqual([]);
  });

  const pickStep = (extra: ConfigFlowStepDto['fields'] = []): ConfigFlowStepDto => ({
    stepId: 'pick',
    fields: [
      { name: 'device', type: ActionParameterType.String, description: '', required: true },
      { name: 'host', type: ActionParameterType.String, description: '' },
      { name: 'token', type: ActionParameterType.Password, description: '' },
      ...extra,
    ],
    actions: [{ id: 'rescan', label: 'Search again' }],
  });

  async function reachPickStep(): Promise<void> {
    submitResponses.push({ kind: 'Step', step: pickStep() });
    await service.start('spotify');
    await service.submit();
  }

  it('runs a step action with the values entered so far, even when a required field is empty', async () => {
    await reachPickStep();
    service.setValue('host', 'lab');
    expect(service.canSubmit()).toBeFalse();

    actionResponses.push({ kind: 'Step', step: pickStep() });
    await service.runAction('rescan');

    expect(actions).toEqual([
      { flowId: 'flow-1', stepId: 'pick', actionId: 'rescan', values: { host: 'lab' }, clearedSecretFields: [], stepIndex: 1 },
    ]);
  });

  it('keeps what the user entered when an action rebuilds the same step, and fills only new fields', async () => {
    await reachPickStep();
    service.setValue('host', 'lab');
    service.setValue('token', 'typed-secret');

    actionResponses.push({
      kind: 'Step',
      step: pickStep([{ name: 'port', type: ActionParameterType.Number, description: '', defaultValue: 8080 }]),
    });
    await service.runAction('rescan');

    expect(service.values()).toEqual({ host: 'lab', token: 'typed-secret', port: 8080 });
  });

  it('shows a different step returned by an action with its own defaults', async () => {
    await reachPickStep();
    service.setValue('host', 'lab');

    actionResponses.push({ kind: 'Step', step: workspaceStep });
    await service.runAction('rescan');

    expect(service.step()?.stepId).toBe('workspace');
    expect(service.values()).toEqual({});
  });

  it('adds no Back entry for an action, so Back still leads to the step before', async () => {
    await reachPickStep();
    actionResponses.push({ kind: 'Step', step: pickStep() });
    await service.runAction('rescan');

    service.back();

    expect(service.step()?.stepId).toBe('credentials');
    expect(service.canGoBack()).toBeFalse();
  });

  it('shows the errors of an action on the step without losing the entered values', async () => {
    await reachPickStep();
    service.setValue('host', 'lab');
    actionResponses.push({ kind: 'Error', step: pickStep(), fieldErrors: { host: 'Unreachable' } });

    await service.runAction('rescan');

    expect(service.fieldErrors()).toEqual({ host: 'Unreachable' });
    expect(service.values()).toEqual({ host: 'lab' });
    expect(service.runningAction()).toBeNull();
  });

  it('sends clearing a stored password as a distinct intent', async () => {
    await service.start('obs', { entryId: 'entry-a' });

    service.clearStoredSecret('password');
    await service.submit();

    expect(submitted[0].values['password']).toBeUndefined();
    expect(submitted[0].clearedSecretFields).toEqual(['password']);
  });
});

class FakeFlowSession implements UiSessionHandle {
  readonly root = signal<UiNode | null>(null);
  readonly revision = signal(0);
  readonly rejection = signal<UiSessionRejection | null>(null);
  readonly generation = signal(1);
  readonly reopenReason = signal<string | null>(null);
  readonly sent: UiNodeEvent[] = [];

  send(event: UiNodeEvent): void {
    this.sent.push(event);
  }

  closed = false;

  close(): void {
    this.closed = true;
  }

  replace(reason: string): void {
    this.reopenReason.set(reason);
    this.generation.update(value => value + 1);
  }
}

describe('ConfigFlowService with a tree-based flow', () => {
  let service: ConfigFlowService;
  let session: FakeFlowSession;

  const tree = (value: string): UiNode => ({ id: 'root', type: 'ui.config-stack', properties: { value } } as UiNode);

  beforeEach(async () => {
    session = new FakeFlowSession();
    const api = {
      startConfigFlow: (): Promise<StartConfigFlowResponse> => Promise.resolve({
        supported: true,
        flowId: 'flow-1',
        supportsConfigUi: true,
        step: {
          stepId: 'connection',
          fields: [
            { name: 'host', type: ActionParameterType.String, description: '', required: true },
            { name: 'port', type: ActionParameterType.String, description: '', required: false },
          ],
        },
      }),
      onNotification: () => new Subject().asObservable(),
    };

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ConfigFlowService,
        { provide: ApiService, useValue: api },
        { provide: ExternalLinkService, useValue: { open: () => undefined } },
        { provide: UiSessionService, useValue: { open: () => session } },
      ],
    });
    service = TestBed.inject(ConfigFlowService);
    await service.start('acme');
    session.root.set(tree('first'));
    TestBed.tick();
  });

  function edit(name: string, value: unknown): void {
    service.sendTreeEvent({ nodeId: name, name: UiConfigEvents.Change, data: value });
    service.setValue(name, value);
  }

  function changesSent(): UiNodeEvent[] {
    return session.sent.filter(event => event.name === UiConfigEvents.Change);
  }

  it('gives a replaced session the values the user changed, once its own tree arrives', () => {
    edit('host', 'studio.local');
    session.sent.length = 0;

    session.replace('PROVIDER_RELOADED');
    TestBed.tick();
    expect(changesSent()).toEqual([]);

    session.root.set(tree('second'));
    TestBed.tick();

    expect(changesSent()).toEqual([{ nodeId: 'host', name: UiConfigEvents.Change, data: 'studio.local' }]);
  });

  it('replays nothing the user did not change', () => {
    session.replace('PROVIDER_RELOADED');
    TestBed.tick();
    session.root.set(tree('second'));
    TestBed.tick();

    expect(changesSent()).toEqual([]);
  });

  it('does not replay into a session that replaces one the replay itself made fault', () => {
    edit('host', 'studio.local');
    session.replace('PROVIDER_RELOADED');
    TestBed.tick();
    session.root.set(tree('second'));
    TestBed.tick();
    session.sent.length = 0;

    session.replace('PROVIDER_FAULTED');
    TestBed.tick();
    session.root.set(tree('third'));
    TestBed.tick();

    expect(changesSent()).toEqual([]);
  });

  it('replays again after every reload', () => {
    edit('host', 'studio.local');
    for (const name of ['second', 'third']) {
      session.replace('PROVIDER_RELOADED');
      TestBed.tick();
      session.root.set(tree(name));
      TestBed.tick();
    }

    expect(changesSent().filter(event => event.data === 'studio.local').length).toBe(3);
  });
});
