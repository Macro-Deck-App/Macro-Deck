import { Routes } from '@angular/router';

import { unsavedChangesGuard } from './guards';
import { recreateOnParamChange } from './util/recreate-on-param-change.strategy';

export const routes: Routes = [
  {
    path: '',
    loadComponent: () => import('./components/shell').then(m => m.ShellComponent),
    children: [
      {
        path: '',
        redirectTo: 'deck',
        pathMatch: 'full'
      },
      {
        path: 'deck',
        loadComponent: () => import('./components/pages').then(m => m.DeckPageComponent)
      },
      {
        path: 'deck/widgets/:widgetId',
        loadComponent: () => import('./components/pages').then(m => m.WidgetEditorPageComponent),
        canDeactivate: [unsavedChangesGuard]
      },
      {
        path: 'scripts',
        loadComponent: () => import('./components/pages').then(m => m.ScriptsPageComponent),
        canDeactivate: [unsavedChangesGuard]
      },
      {
        path: 'automations',
        loadComponent: () => import('./components/pages').then(m => m.AutomationsPageComponent),
        canDeactivate: [unsavedChangesGuard]
      },
      {
        path: 'approvals',
        loadComponent: () => import('./components/pages').then(m => m.SecretApprovalsPageComponent)
      },
      {
        path: 'integrations',
        loadComponent: () => import('./components/pages').then(m => m.IntegrationsPageComponent)
      },
      {
        path: 'integrations/:integrationId',
        loadComponent: () => import('./components/pages').then(m => m.IntegrationDetailPageComponent)
      },
      {
        path: 'library',
        loadComponent: () => import('./components/pages').then(m => m.LibraryPageComponent),
        children: [
          {
            path: '',
            loadComponent: () => import('./components/pages').then(m => m.LibraryOverviewComponent)
          },
          {
            path: 'icon-packs',
            loadComponent: () => import('./components/pages').then(m => m.IconPacksPageComponent)
          },
          {
            path: 'fonts',
            loadComponent: () => import('./components/pages').then(m => m.FontsLibraryPageComponent)
          },
          {
            path: 'themes',
            loadComponent: () => import('./components/pages').then(m => m.ThemesLibraryPageComponent)
          }
        ]
      },
      {
        path: 'icon-packs',
        redirectTo: 'library/icon-packs',
        pathMatch: 'full'
      },
      {
        path: 'store',
        loadComponent: () => import('./components/pages').then(m => m.StorePageComponent)
      },
      {
        path: 'store/installed',
        loadComponent: () => import('./components/pages').then(m => m.StoreInstalledPageComponent)
      },
      {
        path: 'store/tests',
        loadComponent: () => import('./components/pages').then(m => m.StoreTestsPageComponent)
      },
      {
        path: 'store/:kind/:extensionId',
        data: recreateOnParamChange(),
        loadComponent: () => import('./components/pages').then(m => m.StoreDetailPageComponent)
      },
      {
        path: 'devices',
        loadComponent: () => import('./components/pages').then(m => m.DevicesPageComponent)
      },
      {
        path: 'variables',
        loadComponent: () => import('./components/pages').then(m => m.VariablesPageComponent)
      },
      {
        path: 'developer',
        loadComponent: () => import('./components/pages').then(m => m.DeveloperPageComponent)
      }
    ]
  }
];
