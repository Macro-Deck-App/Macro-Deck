import { provideZonelessChangeDetection } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { GetNetworkDiagnosticsResponse } from '@macro-deck/runtime';
import { ApiService } from '@shared';
import { EMPTY } from 'rxjs';
import { ExternalLinkService } from '../../../../services/external-link.service';
import { NetworkDiagnosticsComponent } from './network-diagnostics.component';

describe('NetworkDiagnosticsComponent', () => {
  let api: jasmine.SpyObj<ApiService>;
  let links: jasmine.SpyObj<ExternalLinkService>;

  const blockedOnPublic: GetNetworkDiagnosticsResponse = {
    checks: [
      {
        id: 'listener',
        status: 'pass',
        outcome: 'Http',
        parameters: { port: '8191' },
        docsAnchor: 'macro-deck-is-not-listening-on-its-port'
      },
      {
        id: 'rule',
        status: 'fail',
        outcome: 'WindowsBlocked',
        parameters: { profiles: 'private,public' },
        docsAnchor: 'windows-firewall-blocks-macro-deck'
      }
    ],
    addresses: [
      {
        address: '192.168.1.20',
        adapterName: 'Ethernet',
        adapterDescription: 'Intel Ethernet',
        kind: 'lan',
        offeredToDevices: true,
        profile: 'private'
      },
      {
        address: '172.20.0.1',
        adapterName: 'vEthernet (WSL)',
        adapterDescription: 'Hyper-V Virtual Ethernet Adapter',
        kind: 'virtual',
        offeredToDevices: false,
        profile: 'public'
      }
    ],
    firewallFixAvailable: true
  };

  const allowed: GetNetworkDiagnosticsResponse = {
    ...blockedOnPublic,
    checks: [
      blockedOnPublic.checks[0],
      {
        id: 'rule',
        status: 'pass',
        outcome: 'WindowsAllowed',
        parameters: { profiles: 'domain,private,public' },
        docsAnchor: 'windows-firewall-blocks-macro-deck'
      }
    ],
    firewallFixAvailable: false
  };

  beforeEach(async () => {
    // These specs match English text, and LocalizationService restores whatever catalog an earlier suite
    // left in localStorage.
    localStorage.clear();

    api = jasmine.createSpyObj<ApiService>('ApiService', ['getNetworkDiagnostics', 'fixNetworkFirewall', 'onNotification']);
    api.onNotification.and.returnValue(EMPTY);
    links = jasmine.createSpyObj<ExternalLinkService>('ExternalLinkService', ['open']);

    await TestBed.configureTestingModule({
      imports: [NetworkDiagnosticsComponent],
      providers: [
        provideZonelessChangeDetection(),
        { provide: ApiService, useValue: api },
        { provide: ExternalLinkService, useValue: links }
      ]
    }).compileComponents();
  });

  async function settle(fixture: ComponentFixture<NetworkDiagnosticsComponent>): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
  }

  async function create(): Promise<ComponentFixture<NetworkDiagnosticsComponent>> {
    const fixture = TestBed.createComponent(NetworkDiagnosticsComponent);
    await settle(fixture);
    return fixture;
  }

  function text(fixture: ComponentFixture<NetworkDiagnosticsComponent>, selector: string): string {
    return (fixture.nativeElement.querySelector(selector)?.textContent ?? '').replace(/\s+/g, ' ').trim();
  }

  it('runs the check on open and explains each result with the network names spelled out', async () => {
    api.getNetworkDiagnostics.and.resolveTo(blockedOnPublic);

    const fixture = await create();

    expect(api.getNetworkDiagnostics).toHaveBeenCalledTimes(1);
    const rule = text(fixture, '[data-testid="network-diagnostics-check-rule"]');
    expect(rule).toContain('A Windows Firewall rule blocks Macro Deck on these networks: Private, Public.');
    const status = fixture.nativeElement.querySelector(
      '[data-testid="network-diagnostics-check-rule"] [role="img"]') as HTMLElement;
    expect(status.getAttribute('aria-label')).toBe('Problem');
    expect(text(fixture, '[data-testid="network-diagnostics-check-listener"]'))
      .toContain('Macro Deck is listening on port 8191 without HTTPS.');
  });

  it('opens the matching section of the troubleshooting guide', async () => {
    api.getNetworkDiagnostics.and.resolveTo(blockedOnPublic);
    const fixture = await create();

    const learnMore = fixture.nativeElement.querySelector(
      '[data-testid="network-diagnostics-check-rule"] shared-button button') as HTMLButtonElement;
    learnMore.click();

    expect(links.open).toHaveBeenCalledWith(
      'https://docs.macro-deck.app/guide/troubleshooting/#windows-firewall-blocks-macro-deck');
  });

  it('lists every address and says which ones are left out of the QR code', async () => {
    api.getNetworkDiagnostics.and.resolveTo(blockedOnPublic);
    const fixture = await create();

    const rows: HTMLTableRowElement[] = Array.from(
      fixture.nativeElement.querySelectorAll('[data-testid="network-diagnostics-addresses"] tbody tr'));
    expect(rows.length).toBe(2);
    const wsl = rows[1].textContent!.replace(/\s+/g, ' ');
    expect(wsl).toContain('172.20.0.1');
    expect(wsl).toContain('vEthernet (WSL) (Hyper-V Virtual Ethernet Adapter)');
    expect(wsl).toContain('Virtual adapter');
    expect(wsl).toContain('Public');
    expect(wsl).toContain('Not in the QR code');
  });

  it('fixes the firewall rule after confirmation and shows the new result', async () => {
    api.getNetworkDiagnostics.and.resolveTo(blockedOnPublic);
    api.fixNetworkFirewall.and.resolveTo({ outcome: 'fixed', diagnostics: allowed });
    const fixture = await create();

    (fixture.nativeElement.querySelector('[data-testid="network-diagnostics-fix"] button') as HTMLButtonElement).click();
    await settle(fixture);
    expect(fixture.nativeElement.querySelector('shared-confirmation-modal')).not.toBeNull();
    expect(api.fixNetworkFirewall).not.toHaveBeenCalled();

    await fixture.componentInstance.fix();
    await settle(fixture);

    expect(api.fixNetworkFirewall).toHaveBeenCalledTimes(1);
    expect(text(fixture, '[data-testid="network-diagnostics-fix-result"]'))
      .toBe('The firewall rule for Macro Deck was created.');
    expect(text(fixture, '[data-testid="network-diagnostics-check-rule"]'))
      .toContain('Windows Firewall allows Macro Deck on these networks: Domain, Private, Public.');
    expect(fixture.nativeElement.querySelector('[data-testid="network-diagnostics-fix"]')).toBeNull();
  });

  it('says so when the administrator prompt is declined and keeps the fix available', async () => {
    api.getNetworkDiagnostics.and.resolveTo(blockedOnPublic);
    api.fixNetworkFirewall.and.resolveTo({ outcome: 'declined', diagnostics: blockedOnPublic });
    const fixture = await create();

    await fixture.componentInstance.fix();
    await settle(fixture);

    expect(text(fixture, '[data-testid="network-diagnostics-fix-result"]'))
      .toBe('Administrator permission was not granted, so the firewall rule was not created.');
    expect(fixture.nativeElement.querySelector('[data-testid="network-diagnostics-fix"]')).not.toBeNull();
  });

  it('offers no fix when nothing needs fixing', async () => {
    api.getNetworkDiagnostics.and.resolveTo(allowed);
    const fixture = await create();

    expect(fixture.nativeElement.querySelector('[data-testid="network-diagnostics-fix"]')).toBeNull();
  });

  it('shows an error when the check cannot be run', async () => {
    api.getNetworkDiagnostics.and.rejectWith(new Error('offline'));
    const fixture = await create();

    expect(text(fixture, 'shared-error-banner')).toContain('The connection check could not be run.');
  });
});
