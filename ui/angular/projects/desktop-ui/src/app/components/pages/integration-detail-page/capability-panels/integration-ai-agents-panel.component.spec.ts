import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { GetIntegrationAiAgentsResponse, IntegrationCapabilityDataChangedEvent, IpcIntegrationAiAgentSession } from '@macro-deck/runtime';
import { ApiService } from '@shared';
import { EMPTY, Subject } from 'rxjs';
import { IntegrationAiAgentsPanelComponent } from './integration-ai-agents-panel.component';

describe('IntegrationAiAgentsPanelComponent', () => {
  let dataEvents: Subject<IntegrationCapabilityDataChangedEvent>;
  let getIntegrationAiAgents: jasmine.Spy;

  function response(overrides: Partial<GetIntegrationAiAgentsResponse> = {}): GetIntegrationAiAgentsResponse {
    return { found: true, available: true, hasSessions: true, hasUsage: true, isConnected: true, pendingRequests: 0, sessions: [], accounts: [], ...overrides };
  }

  function session(overrides: Partial<IpcIntegrationAiAgentSession> = {}): IpcIntegrationAiAgentSession {
    return { ref: 'agent:1', title: 'Fix the login page', status: 'Running', pendingRequests: 0, isStale: false, ...overrides };
  }

  async function render(): Promise<ComponentFixture<IntegrationAiAgentsPanelComponent>> {
    const fixture = TestBed.createComponent(IntegrationAiAgentsPanelComponent);
    fixture.componentRef.setInput('integrationId', 'com.example.agent');
    await settle(fixture);
    return fixture;
  }

  async function settle(fixture: ComponentFixture<IntegrationAiAgentsPanelComponent>): Promise<void> {
    fixture.detectChanges();
    await new Promise(resolve => setTimeout(resolve));
    await fixture.whenStable();
    fixture.detectChanges();
  }

  function text(fixture: ComponentFixture<IntegrationAiAgentsPanelComponent>): string {
    return (fixture.nativeElement as HTMLElement).textContent?.replace(/\s+/g, ' ') ?? '';
  }

  beforeEach(() => {
    localStorage.clear();
    dataEvents = new Subject<IntegrationCapabilityDataChangedEvent>();
    getIntegrationAiAgents = jasmine.createSpy('getIntegrationAiAgents').and.resolveTo(response());
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        {
          provide: ApiService,
          useValue: {
            getIntegrationAiAgents: (...args: unknown[]) => getIntegrationAiAgents(...args),
            getLocalization: async () => ({ culture: 'en', fallbackCulture: 'en', translations: {}, availableCultures: ['en'] }),
            onNotification: (name: string) =>
              name === 'IntegrationCapabilityDataChangedEvent' ? dataEvents.asObservable() : EMPTY,
            connectionStateSignal: signal('connected'),
          },
        },
      ],
    });
  });

  afterEach(() => localStorage.clear());

  it('lists sessions with their status and shows open requests instead of it while one waits', async () => {
    getIntegrationAiAgents.and.resolveTo(response({
      pendingRequests: 2,
      sessions: [session(), session({ ref: 'agent:2', title: 'Update the docs', pendingRequests: 2 })],
    }));

    const rows = Array.from<HTMLElement>((await render()).nativeElement.querySelectorAll('.session-row'));

    expect(getIntegrationAiAgents).toHaveBeenCalledWith('com.example.agent');
    expect(rows.length).toBe(2);
    expect(rows[0].textContent).toContain('Fix the login page');
    expect(rows[0].textContent).toContain('Running');
    expect(rows[1].textContent).toContain('2 open requests');
    expect(rows[1].textContent).not.toContain('Running');
  });

  it('marks the last known data of a disconnected provider instead of showing it as running', async () => {
    getIntegrationAiAgents.and.resolveTo(response({ available: false, sessions: [session({ isStale: true })] }));

    const row = (await render()).nativeElement.querySelector('.session-row') as HTMLElement;

    expect(row.textContent).toContain('Not connected');
    expect(row.textContent).not.toContain('Running');
  });

  it('shows the limits of an account and does not invent a percentage for an unknown amount', async () => {
    getIntegrationAiAgents.and.resolveTo(response({
      accounts: [{
        ref: 'agent:personal', name: 'Personal', plan: 'Pro', availability: 'Available', isStale: false,
        limits: [
          { ref: 'a', name: '5-hour limit', scope: '', usedPercent: 42.4 },
          { ref: 'b', name: 'Weekly limit', scope: '', usedPercent: null },
        ],
      }],
    }));

    const fields = Array.from<HTMLElement>((await render()).nativeElement.querySelectorAll('.cap-field'));

    expect(fields[0].textContent).toContain('5-hour limit');
    expect(fields[0].textContent).toContain('42% used');
    expect(fields[1].textContent).toContain('Weekly limit');
    expect(fields[1].textContent).not.toContain('%');
  });

  it('tells limits of the same name apart and says when the usage was read', async () => {
    getIntegrationAiAgents.and.resolveTo(response({
      accounts: [{
        ref: 'agent:personal', name: 'Personal', availability: 'Available', isStale: false, updatedAt: '2026-01-01T12:00:00Z',
        limits: [
          { ref: 'a', name: 'Weekly', scope: 'Large', usedPercent: 10 },
          { ref: 'b', name: 'Weekly', scope: 'Small', usedPercent: 20 },
        ],
      }],
    }));

    const element = (await render()).nativeElement as HTMLElement;
    const labels = Array.from(element.querySelectorAll('.cap-field-label'), label => label.textContent?.trim());

    expect(labels).toEqual(['Weekly · Large', 'Weekly · Small']);
    expect(element.querySelector('.updated-at')?.textContent).toContain('2026');
  });

  it('tells an integration that is not running from one with nothing to show', async () => {
    getIntegrationAiAgents.and.resolveTo(response({ available: false }));
    expect(text(await render())).toContain('Not available right now');

    getIntegrationAiAgents.and.resolveTo(response());
    expect(text(await render())).toContain('Nothing to show');

    getIntegrationAiAgents.and.resolveTo(response({ isConnected: false }));
    const failed = text(await render());
    expect(failed).toContain('Not connected');
    expect(failed).not.toContain('Nothing to show');
  });

  it('reloads when the host reports changed AI agent data for this integration', async () => {
    const fixture = await render();
    getIntegrationAiAgents.and.resolveTo(response({ sessions: [session({ title: 'New session' })] }));

    dataEvents.next({ kind: 'ai-agent-provider', integrationIds: ['com.example.other'] });
    await new Promise(resolve => setTimeout(resolve, 250));
    expect(getIntegrationAiAgents).toHaveBeenCalledTimes(1);

    dataEvents.next({ kind: 'ai-agent-provider', integrationIds: ['com.example.agent'] });
    await new Promise(resolve => setTimeout(resolve, 250));
    await settle(fixture);
    expect(text(fixture)).toContain('New session');
  });
});
