import { ChangeDetectionStrategy, Component, inject, signal } from '@angular/core';
import {
  GetAutostartSettingsResponse,
} from '@macro-deck/runtime';
import {
  ApiService,
  SettingsRowComponent,
  SettingsSectionComponent,
  ToggleSwitchComponent,
  TranslatePipe,
} from '@shared';
import { DockIconSettingsComponent } from './dock-icon-settings.component';

@Component({
  selector: 'app-startup-settings',
  standalone: true,
  imports: [
    SettingsSectionComponent, SettingsRowComponent, ToggleSwitchComponent, DockIconSettingsComponent, TranslatePipe,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './startup-settings.component.html',
  styleUrls: ['./startup-settings.component.scss'],
})
export class StartupSettingsComponent {
  private readonly api = inject(ApiService);

  readonly supported = signal(false);
  readonly enabled = signal(false);
  readonly openMinimized = signal(false);
  readonly openMinimizedAvailable = signal(false);
  readonly loaded = signal(false);
  readonly enabledBusy = signal(false);
  readonly openMinimizedBusy = signal(false);

  constructor() {
    void this.load();
  }

  async setEnabled(value: boolean): Promise<void> {
    if (!this.supported() || this.enabledBusy()) {
      return;
    }
    this.enabledBusy.set(true);
    this.enabled.set(value);
    try {
      await this.apply(value, this.openMinimized());
    } finally {
      this.enabledBusy.set(false);
    }
  }

  async setOpenMinimized(value: boolean): Promise<void> {
    const bridge = window.macroDeckShell;
    if (this.openMinimizedBusy() || typeof bridge?.setStartMinimized !== 'function') {
      return;
    }
    const previous = this.openMinimized();
    this.openMinimizedBusy.set(true);
    this.openMinimized.set(value);
    try {
      const status = await bridge.setStartMinimized(value);
      this.openMinimized.set(status.enabled);
    } catch {
      this.openMinimized.set(previous);
      this.openMinimizedBusy.set(false);
      return;
    }
    try {
      if (this.supported() && this.enabled()) {
        await this.apply(true, this.openMinimized());
      }
    } finally {
      this.openMinimizedBusy.set(false);
    }
  }

  private async load(): Promise<void> {
    let host: GetAutostartSettingsResponse | null = null;
    try {
      host = await this.api.getAutostartSettings();
      this.applyState(host);
    } catch {
    }
    await this.loadStartMinimized(host);
    this.loaded.set(true);
  }

  private async loadStartMinimized(host: GetAutostartSettingsResponse | null): Promise<void> {
    const bridge = window.macroDeckShell;
    if (typeof bridge?.getStartMinimized !== 'function' || typeof bridge.setStartMinimized !== 'function') {
      return;
    }
    try {
      let status = await bridge.getStartMinimized();
      // Adopts the choice an older version kept only in the autostart entry; never guesses without the host.
      if (!status.stored && host) {
        status = await bridge.setStartMinimized(host.enabled && host.openMinimized);
      }
      this.openMinimized.set(status.enabled);
      this.openMinimizedAvailable.set(true);
    } catch {
    }
  }

  private async apply(enabled: boolean, openMinimized: boolean): Promise<void> {
    try {
      this.applyState(await this.api.updateAutostartSettings({ enabled, openMinimized }));
    } catch {
      await this.load();
    }
  }

  private applyState(state: GetAutostartSettingsResponse): void {
    this.supported.set(state.supported);
    this.enabled.set(state.enabled);
  }
}
