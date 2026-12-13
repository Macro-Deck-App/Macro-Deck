import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { ConfigFlowStepDto } from '@macro-deck/runtime';
import { HOST_URL_RESOLVER } from '@shared';
import type { UiNode } from '@macro-deck/runtime';
import { ConfigFlowService } from '../../services/config-flow.service';
import { ActionConfigSessionFlusher } from '../action-builder/services/action-config-session-flusher.service';
import { ExternalLinkService } from '../../services/external-link.service';
import { ConfigFlowDialogComponent } from './config-flow-dialog.component';

let setValues: Array<[string, unknown]>;
let backCalls = 0;

function seedEnglishChrome(): void {
  localStorage.setItem('md.localization.translations', JSON.stringify({
    'macrodeck:Common.Back': 'Back',
    'macrodeck:Common.Continue': 'Continue',
    'macrodeck:ConfigFlow.SetUpIntegration': 'Set up integration',
  }));
}

function makeFlowStub(step: ConfigFlowStepDto | null) {
  const values = signal<Record<string, unknown>>({});
  const storedSecretFields = signal<ReadonlySet<string>>(new Set());
  return {
    starting: signal(false),
    notSupported: signal(false),
    done: signal(false),
    waitingForAuth: signal(false),
    submitting: signal(false),
    runningAction: signal<string | null>(null),
    runAction: jasmine.createSpy('runAction').and.resolveTo(),
    step: signal(step),
    message: signal<string | null>(null),
    values,
    fieldErrors: signal<Record<string, string>>({}),
    storedSecretFields,
    canSubmit: signal(true),
    canSubmitWith: (current: Record<string, unknown>) => (step?.fields ?? []).every(field =>
      !(field as { required?: boolean }).required || ![undefined, null, ''].includes(current[(field as { name: string }).name] as never)),
    canGoBack: signal(false),
    back: () => { backCalls++; },
    setValue: (name: string, value: unknown) => {
      setValues.push([name, value]);
      values.update(current => ({ ...current, [name]: value }));
    },
    clearStoredSecret: (name: string) => {
      storedSecretFields.update(current => {
        const next = new Set(current);
        next.delete(name);
        return next;
      });
    },
    submit: jasmine.createSpy('submit').and.resolveTo(),
    start: async () => {},
    reset: () => {},
    sendTreeEvent: jasmine.createSpy('sendTreeEvent'),
  };
}

function stepWith(links: ConfigFlowStepDto['links'], overrides: Partial<ConfigFlowStepDto> = {}): ConfigFlowStepDto {
  return { stepId: 'credentials', title: 'Connect', links, fields: [], ...overrides };
}

let openedLinks: string[];

function stepWithAdvanced(): ConfigFlowStepDto {
  return {
    stepId: 'link',
    title: 'Connect a Twitch account',
    fields: [],
    advancedFields: [{ name: 'clientId', type: 'string', label: 'Own Client ID (advanced)' } as never],
  };
}

async function renderWith(step: ConfigFlowStepDto | null): Promise<ComponentFixture<ConfigFlowDialogComponent>> {
  openedLinks = [];
  setValues = [];
  seedEnglishChrome();
  TestBed.configureTestingModule({
    imports: [ConfigFlowDialogComponent],
    providers: [
      provideZonelessChangeDetection(),
      { provide: ConfigFlowService, useValue: makeFlowStub(step) },
      { provide: ExternalLinkService, useValue: { open: (url: string) => openedLinks.push(url) } },
      { provide: HOST_URL_RESOLVER, useValue: async () => 'http://host' },
    ],
  });
  const fixture = TestBed.createComponent(ConfigFlowDialogComponent);
  fixture.detectChanges();
  await fixture.whenStable();
  return fixture;
}

async function renderWithRoot(
  step: ConfigFlowStepDto | null,
  root: UiNode,
  canSubmit = true,
): Promise<{ fixture: ComponentFixture<ConfigFlowDialogComponent>; flow: ReturnType<typeof makeFlowStub> }> {
  openedLinks = [];
  setValues = [];
  seedEnglishChrome();
  const flow = makeFlowStub(step);
  flow.canSubmit = signal(canSubmit);
  TestBed.configureTestingModule({
    imports: [ConfigFlowDialogComponent],
    providers: [
      provideZonelessChangeDetection(),
      { provide: ConfigFlowService, useValue: flow },
      { provide: ExternalLinkService, useValue: { open: (url: string) => openedLinks.push(url) } },
      { provide: HOST_URL_RESOLVER, useValue: async () => 'http://host' },
    ],
  });
  const fixture = TestBed.createComponent(ConfigFlowDialogComponent);
  fixture.componentRef.setInput('root', root);
  fixture.detectChanges();
  await fixture.whenStable();
  return { fixture, flow };
}

describe('ConfigFlowDialogComponent', () => {
  afterEach(() => TestBed.resetTestingModule());

  it('renders no shared-ui-tree when no root is supplied (legacy path unchanged)', async () => {
    const fixture = await renderWith(stepWith([]));
    expect(fixture.nativeElement.querySelector('shared-ui-tree')).toBeNull();
  });

  it('renders a config tree in place of the legacy fields when a root is supplied', async () => {
    const root: UiNode = {
      id: 'flow',
      type: 'flow',
      properties: { title: 'Connect an account', events: ['submit', 'cancel'] },
      children: [
        {
          id: 'step',
          type: 'step',
          children: [
            { id: 'clientId', type: 'string', properties: { label: 'Client ID', literalOnly: true, events: ['change'] } },
            { id: 'note', type: 'prose', properties: { text: 'Use the app you registered.' } },
          ],
        },
      ],
    };

    const clientId = { name: 'clientId', type: 'string', label: 'Client ID', required: true } as never;
    const { fixture } = await renderWithRoot(stepWith([], { fields: [clientId] }), root, false);
    const host = fixture.nativeElement as HTMLElement;

    expect(host.querySelectorAll('shared-config-field').length).toBe(0);
    expect(host.querySelector('[data-node-id="clientId"] input')).not.toBeNull();
    expect(host.textContent).toContain('Use the app you registered.');

    const cancelButton = Array.from(host.querySelectorAll('shared-button')).find(
      b => b.textContent?.trim() === 'Cancel',
    ) as HTMLElement;
    const continueButton = Array.from(host.querySelectorAll('shared-button')).find(
      b => b.textContent?.trim() === 'Continue',
    ) as HTMLElement;
    expect(cancelButton).toBeTruthy();
    expect(continueButton).toBeTruthy();
    expect(continueButton.querySelector('button')?.disabled).toBeTrue();

    const input = host.querySelector('[data-node-id="clientId"] input') as HTMLInputElement;
    input.value = 'my-client';
    input.dispatchEvent(new Event('input'));
    fixture.detectChanges();
    await fixture.whenStable();

    expect(continueButton.querySelector('button')?.disabled).toBeFalse();
  });

  it('offers Back only once an earlier step exists and hands the click to the flow', async () => {
    const fixture = await renderWith(stepWith([]));
    const flow = TestBed.inject(ConfigFlowService) as unknown as ReturnType<typeof makeFlowStub>;
    const backButton = (): HTMLElement | undefined =>
      Array.from(fixture.nativeElement.querySelectorAll('shared-button') as NodeListOf<HTMLElement>).find(
        b => b.textContent?.trim() === 'Back',
      );

    expect(backButton()).toBeUndefined();

    backCalls = 0;
    flow.canGoBack.set(true);
    fixture.detectChanges();
    await fixture.whenStable();

    const button = backButton();
    expect(button).toBeTruthy();
    button!.querySelector('button')!.click();
    expect(backCalls).toBe(1);
  });

  it('offers no Back on the UI-tree path even when the flow has history', async () => {
    const root: UiNode = { id: 'flow', type: 'flow', properties: { events: ['submit', 'cancel'] }, children: [] };
    const { fixture, flow } = await renderWithRoot(stepWith([]), root);
    flow.canGoBack.set(true);
    fixture.detectChanges();
    await fixture.whenStable();

    const back = Array.from(fixture.nativeElement.querySelectorAll('shared-button') as NodeListOf<HTMLElement>).find(
      b => b.textContent?.trim() === 'Back',
    );
    expect(back).toBeUndefined();
  });

  it('offers each step action as a button and runs it only after pending edits are flushed', async () => {
    const fixture = await renderWith(stepWith([], {
      actions: [{ id: 'rescan', label: 'Search again' }, { id: 'test', label: 'Test connection' }],
    }));
    const flow = TestBed.inject(ConfigFlowService) as unknown as ReturnType<typeof makeFlowStub>;
    const order: string[] = [];
    spyOn(TestBed.inject(ActionConfigSessionFlusher), 'flushAll').and.callFake(async () => { order.push('flush'); });
    flow.runAction.and.callFake(async (id: string) => { order.push(`run:${id}`); });
    const buttons = Array.from(fixture.nativeElement.querySelectorAll('shared-button') as NodeListOf<HTMLElement>);
    const labels = buttons.map(b => b.textContent?.trim());

    buttons.find(b => b.textContent?.trim() === 'Search again')!.querySelector('button')!.click();
    await fixture.whenStable();

    expect(labels).toContain('Search again');
    expect(labels).toContain('Test connection');
    expect(order).toEqual(['flush', 'run:rescan']);
  });

  it('offers no step action on the UI-tree path', async () => {
    const root: UiNode = { id: 'flow', type: 'flow', properties: { events: ['submit', 'cancel'] }, children: [] };
    const { fixture } = await renderWithRoot(stepWith([], { actions: [{ id: 'rescan', label: 'Search again' }] }), root);

    const labels = Array.from(fixture.nativeElement.querySelectorAll('shared-button') as NodeListOf<HTMLElement>)
      .map(b => b.textContent?.trim());
    expect(labels).not.toContain('Search again');
  });

  it('renders one link per config-flow link using its own label', async () => {
    const fixture = await renderWith(stepWith([
      { label: 'Open Spotify Developer Dashboard', url: 'https://developer.spotify.com/dashboard' },
      { label: 'Documentation', url: 'https://example.com/docs' },
    ]));

    const links = fixture.nativeElement.querySelectorAll('a.cfd-doclink');
    expect(links.length).toBe(2);
    expect(links[0].textContent).toContain('Open Spotify Developer Dashboard');
    expect(links[0].getAttribute('href')).toBe('https://developer.spotify.com/dashboard');
    expect(links[1].textContent).toContain('Documentation');
    expect(links[1].getAttribute('href')).toBe('https://example.com/docs');
  });

  it('opens a link through the external-link service instead of navigating', async () => {
    // The desktop shell's WebView drops a target="_blank" navigation, so the click has to
    // be taken over and routed to the OS browser (issue #133).
    const fixture = await renderWith(stepWith([
      { label: 'Open Spotify Developer Dashboard', url: 'https://developer.spotify.com/dashboard' },
    ]));

    const link = fixture.nativeElement.querySelector('a.cfd-doclink') as HTMLAnchorElement;
    const event = new MouseEvent('click', { bubbles: true, cancelable: true });
    link.dispatchEvent(event);

    expect(openedLinks).toEqual(['https://developer.spotify.com/dashboard']);
    expect(event.defaultPrevented).toBeTrue();
  });

  it('opens a link node in the config tree exactly once and still forwards its activate', async () => {
    const root: UiNode = {
      id: 'flow',
      type: 'flow',
      children: [
        {
          id: 'docs',
          type: 'link',
          properties: { label: 'Open dashboard', url: 'https://developer.example.com', events: ['activate'] },
        },
      ],
    };
    const { fixture, flow } = await renderWithRoot(stepWith([], { fields: [] }), root);

    const anchor = fixture.nativeElement.querySelector('[data-node-id="docs"] a') as HTMLAnchorElement;
    anchor.dispatchEvent(new MouseEvent('click', { bubbles: true, cancelable: true }));
    await fixture.whenStable();

    expect(openedLinks).toEqual(['https://developer.example.com']);
    expect(flow.sendTreeEvent).toHaveBeenCalledWith({ nodeId: 'docs', name: 'activate' });
  });

  it('renders no link container when the step has no links', async () => {
    const fixture = await renderWith(stepWith([]));

    expect(fixture.nativeElement.querySelector('.cfd-links')).toBeNull();
    expect(fixture.nativeElement.querySelector('a.cfd-doclink')).toBeNull();
  });

  it('hides advanced fields behind a switch and shows them once it is on', async () => {
    const fixture = await renderWith(stepWithAdvanced());

    expect(fixture.nativeElement.querySelector('shared-toggle-switch')).not.toBeNull();
    expect(fixture.nativeElement.querySelectorAll('shared-config-field').length).toBe(0);

    fixture.componentInstance.onToggleAdvanced(true);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelectorAll('shared-config-field').length).toBe(1);
  });

  it('shows only the fields whose OnlyWhen condition matches and follows a changed value', async () => {
    const fixture = await renderWith(stepWith(undefined, {
      fields: [
        { name: 'brand', type: 'string', label: 'Brand' } as never,
        { name: 'model1', type: 'string', label: 'Model 1', visibleWhen: { parameterName: 'brand', values: ['option1'] } } as never,
        { name: 'model2', type: 'string', label: 'Model 2', visibleWhen: { parameterName: 'brand', values: ['option2'] } } as never,
      ],
    }));
    const flow = TestBed.inject(ConfigFlowService);
    const fieldsText = async (): Promise<string> => {
      fixture.detectChanges();
      await fixture.whenStable();
      return fixture.nativeElement.querySelector('.cfd-fields').textContent;
    };

    flow.setValue('brand', 'option1');
    let text = await fieldsText();
    expect(fixture.nativeElement.querySelectorAll('shared-config-field').length).toBe(2);
    expect(text).toContain('Model 1');
    expect(text).not.toContain('Model 2');

    flow.setValue('brand', 'option2');
    text = await fieldsText();
    expect(fixture.nativeElement.querySelectorAll('shared-config-field').length).toBe(2);
    expect(text).toContain('Model 2');
    expect(text).not.toContain('Model 1');
  });

  it('shows no switch when the step declares no advanced fields', async () => {
    const fixture = await renderWith(stepWith([]));

    expect(fixture.nativeElement.querySelector('shared-toggle-switch')).toBeNull();
  });

  it('opens the section on its own when an advanced field already carries a value', async () => {
    const fixture = await renderWith(stepWithAdvanced());
    expect(fixture.nativeElement.querySelectorAll('shared-config-field').length).toBe(0);

    fixture.componentInstance['flow'].setValue('clientId', 'my-own-id');
    fixture.detectChanges();
    await fixture.whenStable();

    expect(fixture.nativeElement.querySelectorAll('shared-config-field').length).toBe(1);
  });

  // Collapsing means "use the defaults", so what was typed must not be submitted invisibly.
  it('clears advanced values when the section is closed again', async () => {
    const fixture = await renderWith(stepWithAdvanced());
    fixture.componentInstance.onToggleAdvanced(true);
    fixture.componentInstance['flow'].setValue('clientId', 'my-own-id');
    setValues = [];

    fixture.componentInstance.onToggleAdvanced(false);
    fixture.detectChanges();
    await fixture.whenStable();

    expect(setValues).toEqual([['clientId', '']]);
    expect(fixture.nativeElement.querySelectorAll('shared-config-field').length).toBe(0);
  });

  // Backward compat: a step with only a description (no values/instructions) must still render
  // exactly as it did before those fields existed.
  it('still renders a description-only step as a plain paragraph with no instructions component', async () => {
    const fixture = await renderWith(stepWith([], { description: 'Do the thing on the other site.' }));

    const description = fixture.nativeElement.querySelector('p.cfd-description');
    expect(description.textContent).toBe('Do the thing on the other site.');
    expect(fixture.nativeElement.querySelector('shared-config-flow-instructions')).toBeNull();
    expect(fixture.nativeElement.querySelector('shared-copy-value')).toBeNull();
  });

  it('passes standalone values and instructions through to their components', async () => {
    const fixture = await renderWith(stepWith([], {
      values: [{ label: 'Redirect URI', value: 'http://192.168.1.5:8080/callback' }],
      instructions: [
        { text: 'Open the developer dashboard.' },
        { text: 'Paste the redirect URI above into the app settings.' },
      ],
    }));

    expect(fixture.nativeElement.querySelectorAll('.cfd-values shared-copy-value').length).toBe(1);
    const instructionsEl = fixture.nativeElement.querySelector('shared-config-flow-instructions');
    expect(instructionsEl).not.toBeNull();
    expect(instructionsEl.querySelectorAll('li.cfi-item').length).toBe(2);
  });

  it('shows no Configuration label for a fields-only step (unchanged from before setup content existed)', async () => {
    const field = { name: 'clientId', type: 'string', label: 'Client ID' } as never;
    const fixture = await renderWith(stepWith([], { fields: [field] }));

    expect(fixture.nativeElement.querySelector('.cfd-config-label')).toBeNull();
    expect(fixture.nativeElement.querySelector('.cfd-config-separator')).toBeNull();
  });

  it('shows no Configuration label when the step has setup content but no fields', async () => {
    const fixture = await renderWith(stepWith([], { description: 'Do the thing.' }));

    expect(fixture.nativeElement.querySelector('.cfd-config-label')).toBeNull();
  });

  it('shows the Configuration label when the step has both setup content and fields', async () => {
    const field = { name: 'clientId', type: 'string', label: 'Client ID' } as never;
    const fixture = await renderWith(stepWith([], { description: 'Do the thing.', fields: [field] }));

    const label = fixture.nativeElement.querySelector('.cfd-config-label');
    expect(label).not.toBeNull();
    expect(label.textContent).toBe('Configuration');
    expect(fixture.nativeElement.querySelector('.cfd-config-separator')).not.toBeNull();
  });
  describe('Continue on a config tree', () => {
    const locationField = { name: 'location', type: 'string', label: 'Location name', required: true } as never;

    function fixtureTree(value: unknown = 'Berlin, Germany', rootProperties: Record<string, unknown> = {}): UiNode {
      return {
        id: 'setup',
        type: 'flow',
        properties: { stepId: 'location', title: 'Sample location', ...rootProperties },
        children: [
          {
            id: 'setup.location',
            type: 'step',
            children: [
              { id: 'location', type: 'string', properties: { label: 'Location name', required: true, value, events: ['change'] } },
            ],
          },
        ],
      };
    }

    function continueButton(fixture: ComponentFixture<ConfigFlowDialogComponent>): HTMLButtonElement {
      const host = Array.from(fixture.nativeElement.querySelectorAll('shared-button') as NodeListOf<HTMLElement>)
        .find(b => b.textContent?.trim() === 'Continue')!;
      return host.querySelector('button')!;
    }

    async function pressContinue(fixture: ComponentFixture<ConfigFlowDialogComponent>): Promise<void> {
      continueButton(fixture).click();
      await fixture.whenStable();
    }

    it('submits a tree whose root declares no events', async () => {
      const { fixture, flow } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField] }), fixtureTree(), false);

      expect(continueButton(fixture).disabled).toBeFalse();
      await pressContinue(fixture);

      expect(flow.submit).toHaveBeenCalledTimes(1);
    });

    it('submits the value the tree shows, not the value the flow was seeded with', async () => {
      const { fixture, flow } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField] }), fixtureTree());
      flow.values.set({ location: 'Berlin' });
      let submitted: unknown;
      flow.submit.and.callFake(async () => { submitted = flow.values()['location']; });

      await pressContinue(fixture);

      expect(submitted).toBe('Berlin, Germany');
    });

    it('submits what the user typed into the tree', async () => {
      const root = fixtureTree();
      root.children![0].children![0].properties!['literalOnly'] = true;
      const { fixture, flow } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField] }), root);
      const input = fixture.nativeElement.querySelector('[data-node-id="location"] input') as HTMLInputElement;
      input.value = 'Munich';
      input.dispatchEvent(new Event('input'));
      fixture.detectChanges();
      await fixture.whenStable();

      let submitted: unknown;
      flow.submit.and.callFake(async () => { submitted = flow.values()['location']; });
      await pressContinue(fixture);

      expect(flow.submit).toHaveBeenCalledTimes(1);
      expect(submitted).toBe('Munich');
    });

    it('adopts no tree value that is not a declared field', async () => {
      const root = fixtureTree();
      root.children![0].children!.push({ id: 'extra', type: 'string', properties: { value: 'stray', events: ['change'] } });
      const { fixture, flow } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField] }), root);

      await pressContinue(fixture);

      expect('extra' in flow.values()).toBeFalse();
    });

    it('keeps the value of a declared field the tree does not render', async () => {
      const token = { name: 'token', type: 'secret', label: 'Token' } as never;
      const { fixture, flow } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField, token] }), fixtureTree());
      flow.values.set({ token: 'kept' });

      await pressContinue(fixture);

      expect(flow.values()['token']).toBe('kept');
    });

    it('keeps Continue disabled while a required field is empty in the tree', async () => {
      const { fixture, flow } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField] }), fixtureTree(''));
      flow.values.set({ location: 'Berlin' });
      fixture.detectChanges();
      await fixture.whenStable();

      expect(continueButton(fixture).disabled).toBeTrue();
    });

    it('enables Continue when the tree fills a required field the flow has no value for', async () => {
      const { fixture } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField] }), fixtureTree('Berlin, Germany'));

      expect(continueButton(fixture).disabled).toBeFalse();
    });

    it('lets the root canSubmit decide when the tree sets it', async () => {
      const { fixture } = await renderWithRoot(
        stepWith([], { stepId: 'location', fields: [locationField] }),
        fixtureTree('Berlin, Germany', { canSubmit: false }),
      );
      expect(continueButton(fixture).disabled).toBeTrue();

      fixture.componentRef.setInput('root', fixtureTree('', { canSubmit: true }));
      fixture.detectChanges();
      await fixture.whenStable();
      expect(continueButton(fixture).disabled).toBeFalse();
    });

    it('still submits once when the root declares submit', async () => {
      const { fixture, flow } = await renderWithRoot(
        stepWith([], { stepId: 'location', fields: [locationField] }),
        fixtureTree('Berlin, Germany', { events: ['submit', 'cancel'] }),
      );

      await pressContinue(fixture);

      expect(flow.submit).toHaveBeenCalledTimes(1);
    });

    it('shows the message a failed submit returned', async () => {
      const { fixture, flow } = await renderWithRoot(stepWith([], { stepId: 'location', fields: [locationField] }), fixtureTree());
      flow.submit.and.callFake(async () => flow.message.set('Enter a location name.'));

      await pressContinue(fixture);
      fixture.detectChanges();
      await fixture.whenStable();

      expect(fixture.nativeElement.querySelector('.cfd-banner')?.textContent).toContain('Enter a location name.');
    });
  });

  it('keeps gating and submitting declared fields through the flow when there is no tree', async () => {
    const fixture = await renderWith(stepWith([]));
    const flow = TestBed.inject(ConfigFlowService) as unknown as ReturnType<typeof makeFlowStub>;
    const button = (): HTMLButtonElement => Array.from(fixture.nativeElement.querySelectorAll('shared-button') as NodeListOf<HTMLElement>)
      .find(b => b.textContent?.trim() === 'Continue')!.querySelector('button')!;

    flow.canSubmit.set(false);
    fixture.detectChanges();
    await fixture.whenStable();
    expect(button().disabled).toBeTrue();

    flow.canSubmit.set(true);
    fixture.detectChanges();
    await fixture.whenStable();
    button().click();
    await fixture.whenStable();

    expect(flow.submit).toHaveBeenCalledTimes(1);
  });
});
