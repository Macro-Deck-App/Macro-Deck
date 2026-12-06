import { Injectable, inject } from '@angular/core';
import { Router } from '@angular/router';
import { type VariableUsage } from '@macro-deck/runtime';
import { FolderService, ProfileService } from '@shared';
import { SettingsModalService } from '../../services/settings-modal.service';

const WIDGET_EDITOR_PATH = '/deck/widgets/';

@Injectable({ providedIn: 'root' })
export class VariableReferenceNavigator {
  private readonly router = inject(Router);
  private readonly profiles = inject(ProfileService);
  private readonly folders = inject(FolderService);
  private readonly settings = inject(SettingsModalService);

  canOpen(reference: VariableUsage): boolean {
    return reference.kind !== 'variable' && (reference.kind === 'appearance' || !!reference.id);
  }

  async open(reference: VariableUsage): Promise<void> {
    switch (reference.kind) {
      case 'widget':
        await this.openWidget(reference);
        return;
      case 'folder':
      case 'profile':
        await this.openDeck(reference);
        return;
      case 'automation':
        await this.router.navigate(['/automations'], { queryParams: { id: reference.id } });
        return;
      case 'script':
        await this.router.navigate(['/scripts'], { queryParams: { id: reference.id } });
        return;
      case 'appearance':
        this.settings.open('appearance');
        return;
    }
  }

  // Leaving the current page first lets its unsaved-changes guard refuse before the profile changes.
  private async openWidget(reference: VariableUsage): Promise<void> {
    const url = this.router.url;
    if (url === WIDGET_EDITOR_PATH + reference.id) {
      return;
    }

    if (url.startsWith(WIDGET_EDITOR_PATH) || this.needsProfileSwitch(reference)) {
      if (await this.router.navigate(['/deck']) === false) {
        return;
      }
      await this.switchProfile(reference);
    }

    await this.router.navigate(['/deck/widgets', reference.id]);
  }

  private async openDeck(reference: VariableUsage): Promise<void> {
    if (await this.router.navigate(['/deck']) === false) {
      return;
    }

    await this.switchProfile(reference);
    if (reference.folderId) {
      this.folders.selectFolder(reference.folderId);
    }
  }

  private needsProfileSwitch(reference: VariableUsage): boolean {
    return !!reference.profileId && this.profiles.selectedProfileId() !== reference.profileId;
  }

  private async switchProfile(reference: VariableUsage): Promise<void> {
    if (!reference.profileId) {
      return;
    }

    if (this.needsProfileSwitch(reference)) {
      this.profiles.selectProfile(reference.profileId);
    }
    if (this.folders.loadedFolderProfileId !== reference.profileId) {
      await this.folders.loadFolders(reference.profileId);
    }
  }
}
