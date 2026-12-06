import { Injectable, inject } from '@angular/core';

import { AppStrings } from '@macro-deck/runtime';
import type { ActionBlock, ActionBlockDefinition } from '@macro-deck/runtime';
import { ApiService, LocalizationService } from '@shared';
import { IntegrationService } from '../../../services/integration.service';

export interface ActionSource {
  name: string;
  iconUrl: string | null;
  glyph: string;
}

const CategoryGlyphs: Readonly<Record<string, string>> = {
  'app.macro-deck.deck': 'icon-grid',
  'app.macro-deck.scripts': 'icon-list-play',
  'app.macro-deck.variables': 'icon-braces-x',
  'app.macro-deck.widget': 'icon-action-button-type',
  Logic: 'icon-code',
};

@Injectable({ providedIn: 'root' })
export class ActionSourceService {
  private readonly api = inject(ApiService);
  private readonly integrationService = inject(IntegrationService);
  private readonly localization = inject(LocalizationService);

  glyphFor(def: Pick<ActionBlockDefinition, 'icon' | 'categoryId'>): string {
    return def.icon ?? CategoryGlyphs[def.categoryId ?? ''] ?? 'icon-puzzle';
  }

  iconUrlFor(integrationId?: string): string | null {
    if (!integrationId) return null;
    const integration = this.integrationService.integrations().find(i => i.id === integrationId);
    return integration?.hasIcon ? this.api.getIntegrationIconUrl(integrationId, integration.iconVersion) : null;
  }

  sourceFor(block: ActionBlock, definition?: ActionBlockDefinition): ActionSource | null {
    const integrationId = block.integrationId;
    if (integrationId) {
      return {
        name: definition?.category ?? this.integrationService.displayName(integrationId),
        iconUrl: this.iconUrlFor(integrationId),
        glyph: this.glyphFor({ categoryId: integrationId }),
      };
    }
    if (block.type === 'action') return null;
    return {
      name: this.localization.translateKey(AppStrings.ActionBuilder.Defaults.CategoryLogic),
      iconUrl: null,
      glyph: this.glyphFor({ categoryId: 'Logic' }),
    };
  }
}
