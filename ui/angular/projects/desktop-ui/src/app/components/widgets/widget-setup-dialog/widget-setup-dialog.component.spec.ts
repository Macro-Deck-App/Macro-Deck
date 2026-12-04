import { provideZonelessChangeDetection, signal } from '@angular/core';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import {
  UiConfigEntryPoints, UiConfigEvents, UiConfigPrimitives, UiConfigProperties, UiNode, UiNodeEvent, WidgetType,
} from '@macro-deck/runtime';
import {
  UiSessionHandle, UiSessionOpenRequest, UiSessionOpenRequestSource, UiSessionRejection, UiSessionService,
  WidgetTypeCatalogService, WidgetTypeInfo,
} from '@shared';
import { provideLocalizationTesting } from '../../../../testing/localization-test-support';
import { WidgetSetupDialogComponent } from './widget-setup-dialog.component';

class FakeUiSessionHandle implements UiSessionHandle {
  readonly root = signal<UiNode | null>(null);
  readonly revision = signal(0);
  readonly rejection = signal<UiSessionRejection | null>(null);
  readonly fault = signal<UiSessionRejection | null>(null);
  readonly generation = signal(0);
  readonly sent: UiNodeEvent[] = [];
  answerFlushWith: (() => void) | null = null;

  send(event: UiNodeEvent): void {
    this.sent.push(event);
  }

  flush(): Promise<void> {
    this.answerFlushWith?.();
    return Promise.resolve();
  }

  close(): void {
    return;
  }
}

function field(id: string, value: string): UiNode {
  return {
    id,
    type: UiConfigPrimitives.String,
    properties: { [UiConfigProperties.Events]: [UiConfigEvents.Change], [UiConfigProperties.Value]: value },
  };
}

function setupTree(valueVariable: string, label: string): UiNode {
  return {
    id: 'root',
    type: UiConfigPrimitives.WidgetConfiguration,
    children: [{
      id: 'properties',
      type: UiConfigPrimitives.WidgetProperties,
      children: [field('valueVariable', valueVariable), field('label', label)],
    }],
  };
}

const sliderDefaults = { orientation: 'horizontal', label: '' };

function sliderType(overrides: Partial<WidgetTypeInfo> = {}): WidgetTypeInfo {
  return {
    id: WidgetType.Slider,
    providerId: 'macro-deck',
    isBuiltIn: true,
    name: 'Slider',
    defaultData: sliderDefaults,
    supportsConfigUi: true,
    supportsSetup: true,
    configUiModelVersion: 1,
    ...overrides,
  };
}

describe('WidgetSetupDialogComponent', () => {
  let opens: UiSessionOpenRequest[];
  let handles: FakeUiSessionHandle[];
  let fixture: ComponentFixture<WidgetSetupDialogComponent>;
  let completed: Record<string, unknown>[];
  let cancelled: number;

  function setupHandle(): FakeUiSessionHandle {
    return handles[opens.findIndex(request => request.kind === 'config')];
  }

  async function settle(): Promise<void> {
    fixture.detectChanges();
    await fixture.whenStable();
    await fixture.whenStable();
  }

  async function afterDismiss(): Promise<void> {
    await fixture.whenStable();
    await new Promise(resolve => setTimeout(resolve, 400));
  }

  function button(label: string): HTMLButtonElement {
    const found = Array.from(fixture.nativeElement.querySelectorAll('button') as NodeListOf<HTMLButtonElement>)
      .find(candidate => candidate.textContent?.trim() === label);
    if (!found) throw new Error(`no button ${label}`);
    return found;
  }

  async function createFixture(type: WidgetTypeInfo): Promise<void> {
    TestBed.configureTestingModule({
      imports: [WidgetSetupDialogComponent],
      providers: [
        provideZonelessChangeDetection(),
        ...provideLocalizationTesting(),
        {
          provide: UiSessionService,
          useValue: {
            open: (source: UiSessionOpenRequestSource): UiSessionHandle => {
              const handle = new FakeUiSessionHandle();
              opens.push(typeof source === 'function' ? source() : source);
              handles.push(handle);
              return handle;
            },
          },
        },
        { provide: WidgetTypeCatalogService, useValue: { infoFor: () => Promise.resolve(type) } },
      ],
    });
    fixture = TestBed.createComponent(WidgetSetupDialogComponent);
    fixture.componentRef.setInput('type', type);
    fixture.componentInstance.completed.subscribe(data => completed.push(data));
    fixture.componentInstance.cancel.subscribe(() => cancelled++);
    await settle();
  }

  beforeEach(() => {
    opens = [];
    handles = [];
    completed = [];
    cancelled = 0;
  });

  it('opens the type setup with its default data and names the type in the heading', async () => {
    await createFixture(sliderType());

    expect(opens.find(request => request.kind === 'config')).toEqual(jasmine.objectContaining({
      entryPoint: UiConfigEntryPoints.WidgetSetup,
      widgetType: WidgetType.Slider,
      widgetData: JSON.stringify(sliderDefaults),
    }));
    expect(fixture.nativeElement.textContent).toContain('Set up Slider');
  });

  it('adds with the values the setup holds once its last edit has been answered', async () => {
    await createFixture(sliderType());
    setupHandle().root.set(setupTree('', ''));
    await settle();
    setupHandle().answerFlushWith = () => setupHandle().root.set(setupTree('volume', 'Volume'));

    button('Add').click();
    await afterDismiss();

    expect(completed).toEqual([{ orientation: 'horizontal', valueVariable: 'volume', label: 'Volume' }]);
    expect(cancelled).toBe(0);
  });

  it('adds with the default data when the setup is skipped, whatever was picked', async () => {
    await createFixture(sliderType());
    setupHandle().root.set(setupTree('', ''));
    await settle();
    setupHandle().root.set(setupTree('volume', 'Volume'));
    await settle();

    button('Skip').click();
    await afterDismiss();

    expect(completed).toEqual([sliderDefaults]);
  });

  it('adds nothing when it is closed', async () => {
    await createFixture(sliderType());

    fixture.nativeElement.querySelector('.modal-close-btn').click();
    await afterDismiss();

    expect(completed).toEqual([]);
    expect(cancelled).toBe(1);
  });

  it('explains a declined setup and still lets the widget be added without it', async () => {
    await createFixture(sliderType());
    setupHandle().rejection.set({ code: 'WIDGET_PROVIDER_UNAVAILABLE', message: 'gone' });
    await settle();

    expect(fixture.nativeElement.textContent).toContain('not available right now');
    expect(button('Skip').disabled).toBeFalse();

    button('Skip').click();
    await afterDismiss();

    expect(completed).toEqual([sliderDefaults]);
  });
});
