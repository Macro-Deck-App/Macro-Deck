import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';
import { type Variable, type VariableUsage } from '@macro-deck/runtime';
import { Subject } from 'rxjs';
import { ApiService, VariableService, WidgetRegistryService } from '@shared';
import { VariableReferenceNavigator } from './variable-reference-navigator.service';
import { VariableReferencesDialogComponent } from './variable-references-dialog.component';

const target: Variable = {
  id: 'v1',
  name: 'volume',
  scope: 'global',
  type: 'numeric',
  classification: 'user',
  value: '0',
};

describe('VariableReferencesDialogComponent', () => {
  let fixture: ComponentFixture<VariableReferencesDialogComponent>;
  let references: jasmine.Spy;
  let navigator: jasmine.SpyObj<VariableReferenceNavigator>;

  beforeEach(() => {
    references = jasmine.createSpy('references');
    navigator = jasmine.createSpyObj<VariableReferenceNavigator>('VariableReferenceNavigator', ['open', 'canOpen']);
    navigator.open.and.resolveTo();
    navigator.canOpen.and.callFake(reference => reference.kind !== 'variable');

    const api = jasmine.createSpyObj<ApiService>('ApiService', ['onNotification']);
    api.onNotification.and.callFake(() => new Subject());
    Object.defineProperty(api, 'connectionStateSignal', { value: signal('disconnected') });

    TestBed.configureTestingModule({
      imports: [VariableReferencesDialogComponent],
      providers: [
        provideZonelessChangeDetection(),
        { provide: ApiService, useValue: api },
        { provide: VariableService, useValue: { references } },
        { provide: WidgetRegistryService, useValue: { getWidgetTypeName: (type: string) => `type:${type}` } },
        { provide: VariableReferenceNavigator, useValue: navigator },
      ],
    });
  });

  async function render(result: VariableUsage[] | null | Error): Promise<HTMLElement> {
    if (result instanceof Error) {
      references.and.rejectWith(result);
    } else {
      references.and.resolveTo(result);
    }
    fixture = TestBed.createComponent(VariableReferencesDialogComponent);
    fixture.componentRef.setInput('variable', target);
    fixture.detectChanges();
    await fixture.whenStable();
    fixture.detectChanges();
    return fixture.nativeElement as HTMLElement;
  }

  function text(element: Element | null): string {
    return element?.textContent?.trim() ?? '';
  }

  it('asks the host for the references of the variable it was opened for', async () => {
    await render([]);

    expect(references).toHaveBeenCalledWith('v1');
  });

  it('says the variable is not used anywhere when the host found nothing', async () => {
    const element = await render([]);

    expect(element.querySelector('shared-empty-state')).not.toBeNull();
    expect(element.querySelector('.refs-group')).toBeNull();
  });

  it('says the references could not be loaded rather than showing an empty list', async () => {
    const failed = await render(null);
    expect(failed.querySelector('shared-error-banner')).not.toBeNull();
    expect(failed.querySelector('shared-empty-state')).toBeNull();
  });

  it('treats an unreachable host as a failed load', async () => {
    const element = await render(new Error('offline'));

    expect(element.querySelector('shared-error-banner')).not.toBeNull();
  });

  it('groups the references by kind, widgets first, whatever order the host sent', async () => {
    const element = await render([
      { kind: 'script', id: 's1', name: 'Count' },
      { kind: 'variable', id: 'v2', name: 'greeting' },
      { kind: 'widget', id: 'w1', name: 'Play', widgetType: 'action-button', profileName: 'Main', folderName: 'Home', column: 0, row: 2 },
      { kind: 'automation', id: 'a1', name: 'Morning' },
    ]);

    const kinds = Array.from(element.querySelectorAll('.refs-group')).map(group => group.getAttribute('data-kind'));
    expect(kinds).toEqual(['widget', 'automation', 'script', 'variable']);
  });

  it('names a widget by its type and label and places it by profile, folder and 1-based cell', async () => {
    const element = await render([
      { kind: 'widget', id: 'w1', name: 'Play', widgetType: 'action-button', profileName: 'Main', folderName: 'Home', column: 0, row: 2 },
    ]);

    const row = element.querySelector('.refs-group[data-kind="widget"] .refs-row');
    expect(text(row!.querySelector('.vr-primary'))).toContain('type:action-button');
    expect(text(row!.querySelector('.vr-primary'))).toContain('Play');
    expect(text(row!.querySelector('.vr-secondary'))).toContain('Main');
    expect(text(row!.querySelector('.vr-secondary'))).toContain('Home');
    expect(text(row!.querySelector('.vr-secondary'))).toMatch(/\b1\b[\s\S]*\b3\b/);
  });

  it('offers Open only where the reference can be opened', async () => {
    const element = await render([
      { kind: 'automation', id: 'a1', name: 'Morning' },
      { kind: 'variable', id: 'v2', name: 'greeting' },
    ]);

    expect(element.querySelector('.refs-group[data-kind="automation"] .refs-row button')).not.toBeNull();
    expect(element.querySelector('.refs-group[data-kind="variable"] .refs-row button')).toBeNull();
    expect(element.querySelector('.refs-group[data-kind="variable"] .vr-action')).toBeNull();
  });

  it('tells its host it is leaving, then opens the reference', async () => {
    const automation: VariableUsage = { kind: 'automation', id: 'a1', name: 'Morning' };
    const element = await render([automation]);
    const order: string[] = [];
    fixture.componentInstance.opening.subscribe(() => order.push('opening'));
    navigator.open.and.callFake(async () => {
      order.push('open');
    });

    (element.querySelector('.refs-row button') as HTMLButtonElement).click();
    await fixture.whenStable();

    expect(order).toEqual(['opening', 'open']);
    expect(navigator.open).toHaveBeenCalledWith(automation);
  });
});
