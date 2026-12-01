import { ChangeDetectionStrategy, Component, computed, effect, forwardRef, inject, input, signal, untracked } from '@angular/core';
import { DomSanitizer, SafeResourceUrl } from '@angular/platform-browser';

import { AppStrings, UiConfigProperties, UiNode, nodeNumber, nodeString, nodeText } from '@macro-deck/runtime';
import { LocalizationService } from '@shared';
import { UiNodeComponent } from './ui-node.component';
import { UiRenderContext } from './ui-render-context';

const MinHeight = 120;
const MaxHeight = 1200;
const DefaultHeight = 360;
const MaxPathLength = 2048;
const ControlCharacters = /[\u0000-\u001f\u007f]/;

type WebContentState =
  | { kind: 'pending' }
  | { kind: 'available'; listenerPort: number }
  | { kind: 'not-local' }
  | { kind: 'unsupported-platform' }
  | { kind: 'unavailable' };

export function webContentPath(raw: unknown): string | null {
  if (typeof raw !== 'string' || raw.length === 0 || raw.length > MaxPathLength) return null;
  if (!raw.startsWith('/') || raw.startsWith('//') || raw.includes('\\') || ControlCharacters.test(raw)) return null;
  return raw;
}

// The frame gets the other loopback name than the UI's own, because cookies ignore ports: on the same name
// the desktop session cookie would ride along to the plugin's listener.
export function webContentUrl(path: string, listenerPort: number, uiHostname: string): string | null {
  if (!Number.isInteger(listenerPort) || listenerPort < 1 || listenerPort > 65535) return null;
  const origin = `http://${uiHostname === 'localhost' ? '127.0.0.1' : 'localhost'}:${listenerPort}`;
  try {
    const url = new URL(path, origin);
    return url.origin === origin ? url.href : null;
  } catch {
    return null;
  }
}

// Only verified shells draw the frame: WebView2 runs the shell's start scripts in every frame, and the
// Linux shell has not been probed. A plain browser has no shell channel at all.
export function shellIsolatesFrames(shell: unknown, userAgent: string): boolean {
  return !shell || /Macintosh|Mac OS X/.test(userAgent);
}

@Component({
  selector: 'shared-ui-web-content',
  standalone: true,
  imports: [forwardRef(() => UiNodeComponent)],
  changeDetection: ChangeDetectionStrategy.OnPush,
  template: `
    @switch (state().kind) {
      @case ('available') {
        <iframe
          class="config-web-content-frame"
          sandbox="allow-scripts allow-forms"
          referrerpolicy="no-referrer"
          allow=""
          [title]="title()"
          [src]="frameSrc()"
          [style.height.px]="height()"></iframe>
      }
      @case ('pending') {
        <div class="config-web-content-pending" [style.height.px]="height()"></div>
      }
      @default {
        @if (node().fallback; as fallback) {
          <shared-ui-node [node]="fallback" />
        } @else {
          <div class="config-web-content-unavailable">{{ message() }}</div>
        }
      }
    }
  `,
  styles: [`
    :host { display: block; }
    .config-web-content-frame {
      display: block;
      width: 100%;
      border: 1px solid var(--color-border);
      border-radius: var(--radius-md);
      background-color: var(--color-bg-secondary);
    }
    .config-web-content-unavailable {
      padding: var(--space-2) var(--space-3);
      border: 1px dashed var(--color-border);
      border-radius: var(--radius-sm);
      color: var(--color-text-secondary);
      font-size: var(--text-sm);
    }
  `],
})
export class UiWebContentComponent {
  readonly node = input.required<UiNode>();

  private readonly context = inject(UiRenderContext);
  private readonly localization = inject(LocalizationService);
  private readonly sanitizer = inject(DomSanitizer);

  private readonly resolved = signal<WebContentState>({ kind: 'pending' });

  protected readonly path = computed(() => webContentPath(nodeString(this.node(), UiConfigProperties.Path)));

  protected readonly height = computed(() => {
    const height = nodeNumber(this.node(), UiConfigProperties.Height) ?? DefaultHeight;
    return Math.min(MaxHeight, Math.max(MinHeight, Math.round(height)));
  });

  protected readonly title = computed(() =>
    nodeText(this.node(), UiConfigProperties.Label, this.localization)
      ?? this.localization.translateKey(AppStrings.UiRender.WebContentTitle));

  protected readonly state = computed<WebContentState>(() => {
    const resolved = this.resolved();
    return resolved.kind === 'available' && this.frameUrl() === null ? { kind: 'unavailable' } : resolved;
  });

  private readonly frameUrl = computed(() => {
    const resolved = this.resolved();
    const path = this.path();
    return resolved.kind === 'available' && path !== null
      ? webContentUrl(path, resolved.listenerPort, window.location.hostname)
      : null;
  });

  protected readonly frameSrc = computed<SafeResourceUrl | null>(() => {
    const url = this.frameUrl();
    return url === null ? null : this.sanitizer.bypassSecurityTrustResourceUrl(url);
  });

  protected readonly message = computed(() => {
    switch (this.state().kind) {
      case 'not-local':
        return this.localization.translateKey(AppStrings.UiRender.WebContentNotLocal);
      case 'unsupported-platform':
        return this.localization.translateKey(AppStrings.UiRender.WebContentUnsupportedPlatform);
      default:
        return this.localization.translateKey(AppStrings.UiRender.WebContentUnavailable);
    }
  });

  constructor() {
    let generation = 0;
    effect(() => {
      const path = this.path();
      const resolver = this.context.webContentResolver();
      const current = ++generation;

      if (path === null || !resolver) {
        this.resolved.set({ kind: 'unavailable' });
        return;
      }
      if (!shellIsolatesFrames(window.macroDeckShell, navigator.userAgent)) {
        this.resolved.set({ kind: 'unsupported-platform' });
        return;
      }

      untracked(() => this.resolved.set({ kind: 'pending' }));
      void resolver().then(
        availability => {
          if (current === generation) this.resolved.set(availability);
        },
        () => {
          if (current === generation) this.resolved.set({ kind: 'unavailable' });
        },
      );
    });
  }
}
