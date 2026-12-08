import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { EMPTY } from 'rxjs';
import { BackupSummary } from '@macro-deck/runtime';
import { ApiService } from '@shared';
import { BackupService } from '../../../../services/backup.service';
import { BackupStatisticsComponent } from './backup-statistics.component';

const MB = 1024 * 1024;

function backup(id: string, overrides: Partial<BackupSummary> = {}): BackupSummary {
  return {
    id,
    providerId: 'local',
    providerDisplayName: 'This computer',
    name: `Backup ${id}`,
    createdAt: '2026-08-17T03:00:00Z',
    trigger: 'Manual',
    macroDeckVersion: '3.0.0',
    sizeBytes: 10 * MB,
    formatVersion: 1,
    isRemote: false,
    decryptableLocally: true,
    imported: false,
    damaged: false,
    unreadable: false,
    components: ['Profiles'],
    ...overrides,
  };
}

describe('BackupStatisticsComponent', () => {
  let fixture: ComponentFixture<BackupStatisticsComponent>;

  function create(backups: BackupSummary[], storageBytes: number): HTMLElement {
    const api = jasmine.createSpyObj<ApiService>('ApiService', ['onNotification']);
    api.onNotification.and.returnValue(EMPTY);
    TestBed.configureTestingModule({
      imports: [BackupStatisticsComponent],
      providers: [
        provideZonelessChangeDetection(),
        { provide: ApiService, useValue: api },
        {
          provide: BackupService,
          useValue: { backups: signal(backups), storageBytes: signal(storageBytes) },
        },
      ],
    });
    fixture = TestBed.createComponent(BackupStatisticsComponent);
    fixture.detectChanges();
    return fixture.nativeElement;
  }

  function figure(element: HTMLElement, name: string): string {
    return element.querySelector(`[data-testid="backup-statistics-${name}"] dd`)!.textContent!.trim();
  }

  it('shows nothing while there is no backup', () => {
    const element = create([], 0);

    expect(element.querySelector('[data-testid="backup-statistics"]')).toBeNull();
  });

  it('tells how many backups there are and how much disk space they use together', () => {
    const element = create([backup('a'), backup('b'), backup('c')], 12 * MB);

    expect(figure(element, 'count')).toBe('3');
    expect(figure(element, 'used')).toBe('12 MB');
  });

  it('counts the backups by kind and counts an imported backup as imported', () => {
    const element = create(
      [
        backup('a'),
        backup('b'),
        backup('c', { trigger: 'BeforeRestore' }),
        backup('d', { trigger: 'Scheduled', imported: true }),
      ],
      MB);

    const kinds = Array.from(element.querySelectorAll('.bst-kind'))
      .map(kind => [kind.getAttribute('data-kind'), kind.querySelector('.bst-kind-count')!.textContent!.trim()]);

    expect(kinds).toEqual([['Manual', '2'], ['BeforeRestore', '1'], ['Imported', '1']]);
  });
});
