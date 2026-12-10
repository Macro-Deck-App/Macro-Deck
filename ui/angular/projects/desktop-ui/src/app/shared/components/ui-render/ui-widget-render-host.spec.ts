import { computed, provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { EMPTY, Observable } from 'rxjs';
import { UiRenderHost, UiResource } from '@macro-deck/runtime';

import { ThemeService } from '../../services/theme.service';
import { ApiService, HOST_URL_RESOLVER } from '../../transport';
import { UiNodeEventBus } from './ui-node-event-bus';
import { UiWidgetRenderHostFactory } from './ui-widget-render-host';
import { UiWidgetResourceBaseUrl } from './ui-widget-resource-base-url';
import { LocalizationService } from '../../localization';

describe('UiWidgetRenderHostFactory resource urls', () => {
  const theme = signal<'light' | 'dark'>('dark');
  let host: UiRenderHost;

  beforeEach(async () => {
    theme.set('dark');
    const api = jasmine.createSpyObj<ApiService>('ApiService', ['getLocalization', 'onNotification']);
    api.onNotification.and.callFake(<T>(): Observable<T> => EMPTY);
    (api as unknown as { connectionStateSignal: () => string }).connectionStateSignal = () => 'disconnected';

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        { provide: HOST_URL_RESOLVER, useValue: async () => 'http://host' },
        { provide: ApiService, useValue: api },
        { provide: ThemeService, useValue: { resolvedTheme: theme.asReadonly() } },
      ],
    });
    host = TestBed.inject(UiWidgetRenderHostFactory).bind(new UiNodeEventBus());
    await TestBed.inject(UiWidgetResourceBaseUrl).get();
  });

  it('asks again for an icon with appearances when the theme changes', () => {
    const icon: UiResource = { resourceId: 'app.macro-deck.widget-icon.icon-pack.1.a', contentHash: 'h' };
    const url = computed(() => host.resourceUrl(icon));

    const dark = url();
    theme.set('light');
    const light = url();

    expect(dark).toContain('colorScheme=dark');
    expect(light).toContain('colorScheme=light');
    expect(light).not.toBe(dark);
  });

  it('leaves the url of an icon without appearances untouched by the theme', () => {
    const icon: UiResource = { resourceId: 'app.macro-deck.widget-icon.icon-pack.1', contentHash: 'h' };

    expect(host.resourceUrl(icon)).toBe('http://host/api/ui/resources/app.macro-deck.widget-icon.icon-pack.1?v=h');
    theme.set('light');
    expect(host.resourceUrl(icon)).toBe('http://host/api/ui/resources/app.macro-deck.widget-icon.icon-pack.1?v=h');
  });

  describe('icon size', () => {
    const icon: UiResource = { resourceId: 'app.macro-deck.widget-icon.icon-pack.1', contentHash: 'h' };

    function sizeIn(url: string | null): number | null {
      const match = /[?&]size=(\d+)/.exec(url ?? '');
      return match ? Number(match[1]) : null;
    }

    function bindScaled(scale: () => number): UiRenderHost {
      return TestBed.inject(UiWidgetRenderHostFactory).bind(new UiNodeEventBus(), () => false, scale);
    }

    it('asks for an icon at least as large as the tile draws it on screen', () => {
      spyOnProperty(window, 'devicePixelRatio').and.returnValue(2);

      const tall = bindScaled(() => 2.5).resourceUrl(icon, { displayPx: 380 });
      const small = bindScaled(() => 1).resourceUrl(icon, { displayPx: 100 });

      expect(sizeIn(tall)).toBe(1024);
      expect(sizeIn(small)).toBeGreaterThanOrEqual(200);
      expect(sizeIn(small)).toBeLessThan(512);
    });

    it('keeps the larger icon when the tile shrinks again', () => {
      spyOnProperty(window, 'devicePixelRatio').and.returnValue(1);
      const scale = signal(2.5);
      const scaled = bindScaled(scale);

      const large = sizeIn(scaled.resourceUrl(icon, { displayPx: 380 }));
      scale.set(0.5);
      const afterShrink = sizeIn(scaled.resourceUrl(icon, { displayPx: 380 }));

      expect(large).toBeGreaterThanOrEqual(950);
      expect(afterShrink).toBe(large);
    });

    it('sends no size for a resource that is not an icon, or without a painted size', () => {
      const artwork: UiResource = { resourceId: 'app.macro-deck.music-player.artwork', contentHash: 'h' };

      expect(sizeIn(host.resourceUrl(artwork, { displayPx: 400 }))).toBeNull();
      expect(sizeIn(host.resourceUrl(icon))).toBeNull();
    });
  });
});

describe('UiWidgetRenderHostFactory time format', () => {
  it('hands a tile the hour cycle and leading zero the host stated', () => {
    const api = jasmine.createSpyObj<ApiService>('ApiService', ['getLocalization', 'onNotification']);
    api.onNotification.and.callFake(<T>(): Observable<T> => EMPTY);
    (api as unknown as { connectionStateSignal: () => string }).connectionStateSignal = () => 'disconnected';
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        { provide: HOST_URL_RESOLVER, useValue: async () => 'http://host' },
        { provide: ApiService, useValue: api },
        { provide: ThemeService, useValue: { resolvedTheme: signal('dark').asReadonly() } },
      ],
    });
    const localization = TestBed.inject(LocalizationService);
    const host = TestBed.inject(UiWidgetRenderHostFactory).bind(new UiNodeEventBus());

    localization.hourCycle.set('h23');
    localization.hourPadded.set(false);

    expect(host.hourCycle?.()).toBe('h23');
    expect(host.hourPadded?.()).toBeFalse();
  });
});
