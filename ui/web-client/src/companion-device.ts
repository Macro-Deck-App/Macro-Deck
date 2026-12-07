import {
  collectUserAgentInfo,
  type CompanionCommandEvent,
  type ReportCompanionStateRequest,
} from '@macro-deck/runtime';
import type { LinkOpener } from './link-opener';

const COMPANION_CAPABILITY_OPEN_URL = 'openUrl';
const COMPANION_CAPABILITY_CLIPBOARD = 'clipboard';
const COMPANION_CAPABILITY_SCREENSAVER = 'screensaver';

const HIDDEN_TAB_CLAIM_DELAY_MS = 300;

export interface ScreenSaverControl {
  start(): boolean;
  stop(): void;
}

export interface CompanionDeviceEnvironment {
  visible(): boolean;
  writeClipboard: ((text: string) => Promise<void>) | null;
  platform(): string | null;
  delay(ms: number): Promise<void>;
}

export interface CompanionDeviceTransport {
  request(type: string, payload: unknown): Promise<unknown>;
  post(path: string, body?: unknown): Promise<unknown>;
}

type Outcome = 'done' | 'failed' | 'unavailable';

export function browserCompanionEnvironment(): CompanionDeviceEnvironment {
  const clipboard = typeof navigator !== 'undefined' && window.isSecureContext ? navigator.clipboard : undefined;
  return {
    visible: () => document.visibilityState === 'visible',
    writeClipboard: clipboard && typeof clipboard.writeText === 'function'
      ? text => clipboard.writeText(text)
      : null,
    platform: () => collectUserAgentInfo().platform,
    delay: ms => new Promise(resolve => setTimeout(resolve, ms)),
  };
}

export class CompanionDevice {
  screenSaver: ScreenSaverControl | null = null;

  constructor(
    private readonly transport: CompanionDeviceTransport,
    private readonly links: LinkOpener,
    private readonly environment: CompanionDeviceEnvironment = browserCompanionEnvironment(),
  ) {}

  report(): Promise<void> {
    const capabilities = [COMPANION_CAPABILITY_OPEN_URL, COMPANION_CAPABILITY_SCREENSAVER];
    if (this.environment.writeClipboard !== null) capabilities.push(COMPANION_CAPABILITY_CLIPBOARD);
    const state: ReportCompanionStateRequest = {
      batteryLevelPercent: null,
      charging: false,
      orientation: null,
      screenBrightnessPercent: null,
      model: null,
      platform: this.environment.platform(),
      appVersion: null,
      capabilities,
      requestableCapabilities: [],
      inFocus: null,
    };
    // A client without a paired device, such as one on the host's own loopback port, is refused.
    return this.transport.request('ReportCompanionState', [state]).then(() => undefined, () => undefined);
  }

  async handle(command: CompanionCommandEvent): Promise<void> {
    const requestId = typeof command.requestId === 'string' && command.requestId !== '' ? command.requestId : null;
    if (command.command === 'cancelRequest') return;

    if (!this.environment.visible()) {
      if (requestId === null) return;
      // Every tab of this browser gets the command: a visible one is given time to take it first.
      await this.environment.delay(HIDDEN_TAB_CLAIM_DELAY_MS);
      if (await this.claim(requestId)) await this.answer(requestId, 'unavailable');
      return;
    }

    if (requestId === null) {
      await this.run(command);
      return;
    }
    if (await this.claim(requestId)) await this.answer(requestId, await this.run(command));
  }

  private async run(command: CompanionCommandEvent): Promise<Outcome> {
    switch (command.command) {
      case 'openUrl':
        return this.links.open(command.url) ? 'done' : 'failed';
      case 'setClipboardText':
        if (this.environment.writeClipboard === null || typeof command.text !== 'string') return 'failed';
        try {
          await this.environment.writeClipboard(command.text);
          return 'done';
        } catch {
          return 'failed';
        }
      case 'startScreensaver':
        return this.screenSaver !== null && this.screenSaver.start() ? 'done' : 'unavailable';
      case 'stopScreensaver':
        if (this.screenSaver !== null) this.screenSaver.stop();
        return 'done';
      default:
        return 'failed';
    }
  }

  private claim(requestId: string): Promise<boolean> {
    return this.transport.post(`/api/companion/commands/${encodeURIComponent(requestId)}/claim`)
      .then(() => true, () => false);
  }

  private answer(requestId: string, outcome: Outcome): Promise<void> {
    const path = `/api/companion/commands/${encodeURIComponent(requestId)}`;
    const sent = outcome === 'done'
      ? this.transport.post(path)
      : this.transport.post(`${path}/failed`, { reason: outcome });
    return sent.then(() => undefined, () => undefined);
  }
}
