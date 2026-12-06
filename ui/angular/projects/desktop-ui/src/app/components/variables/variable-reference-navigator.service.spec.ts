import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Router } from '@angular/router';
import { type VariableUsage } from '@macro-deck/runtime';
import { FolderService, ProfileService } from '@shared';
import { SettingsModalService } from '../../services/settings-modal.service';
import { VariableReferenceNavigator } from './variable-reference-navigator.service';

describe('VariableReferenceNavigator', () => {
  let navigator: VariableReferenceNavigator;
  let events: string[];
  let url: string;
  let refuseLeaving: boolean;
  const selectedProfileId = signal('profile-a');
  let loadedFolderProfileId: string | null;
  let settingsOpen: jasmine.Spy;

  beforeEach(() => {
    events = [];
    url = '/variables';
    refuseLeaving = false;
    selectedProfileId.set('profile-a');
    loadedFolderProfileId = 'profile-a';
    settingsOpen = jasmine.createSpy('open');

    const router = {
      get url() {
        return url;
      },
      navigate: async (commands: unknown[], extras?: { queryParams?: Record<string, unknown> }) => {
        if (refuseLeaving) return false;
        const query = extras?.queryParams ? '?id=' + String(extras.queryParams['id']) : '';
        url = (commands as string[]).join('/').replace('//', '/') + query;
        events.push('navigate ' + url);
        return true;
      },
    };
    const profiles = {
      selectedProfileId,
      selectProfile: (id: string) => {
        events.push('select profile ' + id);
        selectedProfileId.set(id);
      },
    };
    const folders = {
      get loadedFolderProfileId() {
        return loadedFolderProfileId;
      },
      loadFolders: async (id: string) => {
        await Promise.resolve();
        loadedFolderProfileId = id;
        events.push('folders loaded ' + id);
      },
      selectFolder: (id: string) => events.push('select folder ' + id),
    };

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        { provide: Router, useValue: router },
        { provide: ProfileService, useValue: profiles },
        { provide: FolderService, useValue: folders },
        { provide: SettingsModalService, useValue: { open: settingsOpen } },
      ],
    });
    navigator = TestBed.inject(VariableReferenceNavigator);
  });

  function widget(profileId: string): VariableUsage {
    return { kind: 'widget', id: 'w1', name: 'Play', widgetType: 'action-button', profileId, folderId: 'f1' };
  }

  it('opens a widget of the current profile straight in its editor', async () => {
    await navigator.open(widget('profile-a'));

    expect(events).toEqual(['navigate /deck/widgets/w1']);
  });

  it('switches to the widget\'s profile and waits for its folders before opening the editor', async () => {
    await navigator.open(widget('profile-b'));

    expect(events).toEqual([
      'navigate /deck',
      'select profile profile-b',
      'folders loaded profile-b',
      'navigate /deck/widgets/w1',
    ]);
  });

  it('leaves the profile alone when the current page refuses to be left', async () => {
    refuseLeaving = true;

    await navigator.open(widget('profile-b'));

    expect(selectedProfileId()).toBe('profile-a');
    expect(events).toEqual([]);
  });

  it('does nothing when the widget is already open', async () => {
    url = '/deck/widgets/w1';

    await navigator.open(widget('profile-a'));

    expect(events).toEqual([]);
  });

  it('opens a folder on the deck in its profile', async () => {
    await navigator.open({ kind: 'folder', id: 'f2', name: 'Games', profileId: 'profile-b', folderId: 'f2' });

    expect(events).toEqual([
      'navigate /deck',
      'select profile profile-b',
      'folders loaded profile-b',
      'select folder f2',
    ]);
  });

  it('opens automations and scripts with the referencing item selected', async () => {
    await navigator.open({ kind: 'automation', id: 'a1', name: 'Morning' });
    await navigator.open({ kind: 'script', id: 's1', name: 'Count' });

    expect(events).toEqual(['navigate /automations?id=a1', 'navigate /scripts?id=s1']);
  });

  it('opens the appearance settings for the accent colour', async () => {
    await navigator.open({ kind: 'appearance' });

    expect(settingsOpen).toHaveBeenCalledWith('appearance');
  });

  it('offers no way to open a template variable or a reference without an id', () => {
    expect(navigator.canOpen({ kind: 'variable', id: 'v1', name: 'greeting' })).toBeFalse();
    expect(navigator.canOpen({ kind: 'widget' })).toBeFalse();
    expect(navigator.canOpen({ kind: 'appearance' })).toBeTrue();
    expect(navigator.canOpen(widget('profile-a'))).toBeTrue();
  });
});
