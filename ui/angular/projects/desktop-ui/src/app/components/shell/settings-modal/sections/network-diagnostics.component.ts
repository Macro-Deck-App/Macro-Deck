import { ChangeDetectionStrategy, Component, OnInit, inject, signal } from '@angular/core';
import {
  GetNetworkDiagnosticsResponse,
  NetworkDiagnosticAddress,
  NetworkDiagnosticCheck,
  NetworkFirewallFixOutcome
} from '@macro-deck/runtime';
import { ApiService, ButtonComponent, ErrorBannerComponent, LocalizationService, SettingsSectionComponent, TranslatePipe } from '@shared';
import { ConfirmationModalComponent } from '../../../overlay/confirmation-modal/confirmation-modal.component';
import { ExternalLinkService, troubleshootingUrl } from '../../../../services/external-link.service';

const Scope = 'macrodeck.app:';
const Prefix = `${Scope}Settings.Network.Diagnostics.`;

const CheckTitleKeys: Record<string, string> = {
  listener: `${Scope}Settings.Network.ListeningPortLabel`,
  addresses: `${Scope}Shell.ConnectionPanel.Addresses`,
  firewall: `${Prefix}Check.Firewall`,
  rule: `${Prefix}Check.Rule`
};

const StatusIcons: Record<string, string> = {
  pass: 'icon-circle-check',
  warning: 'icon-alert-triangle',
  fail: 'icon-circle-x'
};

const ProfileKeys: Record<string, string> = {
  domain: `${Prefix}Profile.Domain`,
  private: `${Prefix}Profile.Private`,
  public: `${Prefix}Profile.Public`
};

const KindKeys: Record<string, string> = {
  lan: `${Prefix}Kind.Lan`,
  virtual: `${Prefix}Kind.Virtual`,
  container: `${Prefix}Kind.Container`,
  vpn: `${Prefix}Kind.Vpn`,
  linkLocal: `${Prefix}Kind.LinkLocal`
};

const FixOutcomeKeys: Record<NetworkFirewallFixOutcome, string> = {
  fixed: `${Prefix}Fix.Fixed`,
  declined: `${Prefix}Fix.Declined`,
  failed: `${Prefix}Fix.Failed`,
  timedOut: `${Prefix}Fix.TimedOut`,
  busy: `${Prefix}Fix.Busy`,
  notAvailable: `${Prefix}Fix.NotAvailable`
};

export interface DiagnosticRow {
  id: string;
  status: string;
  icon: string;
  title: string;
  statusLabel: string;
  detail: string;
  docsAnchor: string;
}

export interface AddressRow {
  address: string;
  adapter: string;
  kind: string;
  profile: string;
  offered: boolean;
}

@Component({
  selector: 'app-network-diagnostics',
  standalone: true,
  imports: [SettingsSectionComponent, ButtonComponent, ErrorBannerComponent, ConfirmationModalComponent, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './network-diagnostics.component.html',
  styleUrls: ['./network-diagnostics.component.scss']
})
export class NetworkDiagnosticsComponent implements OnInit {
  private readonly api = inject(ApiService);
  private readonly localization = inject(LocalizationService);
  private readonly externalLinks = inject(ExternalLinkService);

  readonly loading = signal(false);
  readonly error = signal<string | null>(null);
  readonly checks = signal<DiagnosticRow[]>([]);
  readonly addresses = signal<AddressRow[]>([]);
  readonly showProfiles = signal(false);
  readonly fixAvailable = signal(false);
  readonly fixing = signal(false);
  readonly fixConfirmOpen = signal(false);
  readonly fixResult = signal<{ outcome: NetworkFirewallFixOutcome; message: string } | null>(null);

  ngOnInit(): void {
    void this.run();
  }

  async run(): Promise<void> {
    if (this.loading() || this.fixing()) {
      return;
    }

    this.loading.set(true);
    this.error.set(null);
    this.fixResult.set(null);
    try {
      this.apply(await this.api.getNetworkDiagnostics());
    } catch {
      this.error.set(this.localization.translateKey(`${Prefix}LoadFailed`));
    } finally {
      this.loading.set(false);
    }
  }

  askToFix(): void {
    this.fixConfirmOpen.set(true);
  }

  cancelFix(): void {
    this.fixConfirmOpen.set(false);
  }

  async fix(): Promise<void> {
    this.fixConfirmOpen.set(false);
    if (this.fixing()) {
      return;
    }

    this.fixing.set(true);
    this.fixResult.set(null);
    this.error.set(null);
    try {
      const response = await this.api.fixNetworkFirewall();
      this.apply(response.diagnostics);
      this.fixResult.set({
        outcome: response.outcome,
        message: this.localization.translateKey(FixOutcomeKeys[response.outcome] ?? FixOutcomeKeys.failed)
      });
    } catch {
      this.fixResult.set({ outcome: 'failed', message: this.localization.translateKey(FixOutcomeKeys.failed) });
    } finally {
      this.fixing.set(false);
    }
  }

  openDocs(row: DiagnosticRow): void {
    this.externalLinks.open(troubleshootingUrl(row.docsAnchor));
  }

  dismissError(): void {
    this.error.set(null);
  }

  private apply(report: GetNetworkDiagnosticsResponse): void {
    this.checks.set(report.checks.map(check => this.toRow(check)));
    this.addresses.set(report.addresses.map(address => this.toAddressRow(address)));
    this.showProfiles.set(report.addresses.some(address => address.profile));
    this.fixAvailable.set(report.firewallFixAvailable);
  }

  private toRow(check: NetworkDiagnosticCheck): DiagnosticRow {
    const parameters: Record<string, string> = { ...check.parameters };
    if (parameters['profiles'] !== undefined) {
      parameters['profiles'] = this.profileNames(parameters['profiles']);
    }

    const statusKey = check.status.charAt(0).toUpperCase() + check.status.slice(1);
    return {
      id: check.id,
      status: check.status,
      icon: StatusIcons[check.status] ?? StatusIcons['warning'],
      title: this.localization.translateKey(CheckTitleKeys[check.id] ?? `${Prefix}Check.Firewall`),
      statusLabel: this.localization.translateKey(`${Prefix}Status.${statusKey}`),
      detail: this.localization.translateKey(`${Prefix}Outcome.${check.outcome}`, parameters),
      docsAnchor: check.docsAnchor
    };
  }

  private toAddressRow(address: NetworkDiagnosticAddress): AddressRow {
    const adapter = address.adapterDescription && address.adapterDescription !== address.adapterName
      ? `${address.adapterName} (${address.adapterDescription})`
      : address.adapterName;
    return {
      address: address.address,
      adapter,
      kind: this.localization.translateKey(KindKeys[address.kind] ?? KindKeys['virtual']),
      profile: address.profile ? this.profileNames(address.profile) : '',
      offered: address.offeredToDevices
    };
  }

  private profileNames(codes: string): string {
    return codes
      .split(',')
      .map(code => code.trim())
      .filter(code => code.length > 0)
      .map(code => ProfileKeys[code] ? this.localization.translateKey(ProfileKeys[code]) : code)
      .join(', ');
  }
}
