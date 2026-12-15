import { ApplicationConfig, inject, provideAppInitializer, provideZonelessChangeDetection } from '@angular/core';
import { RouteReuseStrategy, provideRouter, withHashLocation } from '@angular/router';
import { detectWebpSupport } from '@macro-deck/runtime';

import { HOST_URL_RESOLVER, AUTH_REQUIRED_SCOPE, CLIENT_TYPE, provideVersionCheck, UiWidgetResourceBaseUrl } from '@shared';
import { TEMPLATE_PREVIEW_SERVICE } from './domain/template-preview.interface';
import { OriginLinkService } from './services/origin-link.service';
import { TemplatePreviewApiService } from './services/template-preview.service';
import { routes } from './app.routes';
import { RecreateOnParamChangeStrategy } from './util/recreate-on-param-change.strategy';
import { provideWidgetRegistry } from './widget-registration';

async function resolveHostUrl(): Promise<string | null> {
  return window.location.origin;
}

export const appConfig: ApplicationConfig = {
  providers: [
    provideZonelessChangeDetection(),
    provideRouter(routes, withHashLocation()),
    { provide: RouteReuseStrategy, useClass: RecreateOnParamChangeStrategy },
    provideWidgetRegistry(),
    { provide: HOST_URL_RESOLVER, useValue: resolveHostUrl },
    { provide: AUTH_REQUIRED_SCOPE, useValue: 'admin' as const },
    // Device classification (issue #250): the loopback desktop UI never calls login() and so never
    // registers a device - this only matters for a remote admin login over the public port.
    { provide: CLIENT_TYPE, useValue: 'admin-ui' as const },
    { provide: TEMPLATE_PREVIEW_SERVICE, useExisting: TemplatePreviewApiService },
    provideVersionCheck(),
    // Resolves the host base URL before the first widget tree ever renders, so a folder switch does
    // not turn every button/slider artwork into a cold fetch behind an async resolve (#748).
    provideAppInitializer(() => inject(UiWidgetResourceBaseUrl).get()),
    provideAppInitializer(() => detectWebpSupport()),
    provideAppInitializer(() => {
      inject(OriginLinkService);
    }),
  ]
};
