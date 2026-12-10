import { TestBed } from '@angular/core/testing';
import { By } from '@angular/platform-browser';
import type { GetActionParameterOptionsRequest, UiNode } from '@macro-deck/runtime';
import { ActionOptionsService } from '../../services/action-options.service';
import { ComboboxComponent } from '../forms/combobox/combobox.component';
import { SelectComponent } from '../forms/select/select.component';
import { renderTree, tick, type RenderedTree } from './ui-render-test-support';

interface HostOption {
  value: string;
  label: string;
}

async function until(condition: () => boolean): Promise<void> {
  for (let attempt = 0; attempt < 100 && !condition(); attempt++) {
    await new Promise(resolve => setTimeout(resolve, 20));
  }
}

describe('shared-ui-node options a provider tree asks the host for', () => {
  let requests: GetActionParameterOptionsRequest[];
  let answer: (request: GetActionParameterOptionsRequest) => Promise<HostOption[]>;

  const fakeOptions = {
    getOptions: async (request: GetActionParameterOptionsRequest) => {
      requests.push(request);
      return { options: await answer(request) };
    },
  };

  beforeEach(() => {
    requests = [];
    answer = async () => [{ value: 'inter-bold', label: 'Inter Bold' }];
  });
  afterEach(() => TestBed.resetTestingModule());

  function dynamicChoice(properties: Record<string, unknown>): UiNode {
    return { id: 'fontFaceId', type: 'dynamic-choice', properties: { label: 'Font', ...properties } };
  }

  async function render(node: UiNode): Promise<RenderedTree> {
    const rendered = await renderTree(node, null, [{ provide: ActionOptionsService, useValue: fakeOptions }]);
    await tick(rendered);
    await tick(rendered);
    return rendered;
  }

  function combobox(rendered: RenderedTree): ComboboxComponent {
    return rendered.fixture.debugElement.query(By.directive(ComboboxComponent)).componentInstance as ComboboxComponent;
  }

  function values(rendered: RenderedTree): string[] {
    return combobox(rendered).options.map(option => option.value);
  }

  it('lists the host fonts for the macrodeck.fonts source in a searchable field, each in its own typeface', async () => {
    const rendered = await render(dynamicChoice({ optionsSourceId: 'macrodeck.fonts', dynamicOptions: true }));

    expect(requests.map(request => request.optionsSourceId)).toEqual(['macrodeck.fonts']);
    expect(combobox(rendered).options).toEqual([{ value: 'inter-bold', label: 'Inter Bold', fontFaceId: 'inter-bold' }]);
  });

  it('asks the host again with the typed text, so fonts beyond the first page can be found', async () => {
    answer = async request => request.filter === 'gothic'
      ? [{ value: 'nanum-gothic', label: 'Nanum Gothic Regular' }]
      : [{ value: 'inter-bold', label: 'Inter Bold' }];
    const rendered = await render(dynamicChoice({ optionsSourceId: 'macrodeck.fonts', dynamicOptions: true }));

    combobox(rendered).filterChange.emit('gothic');
    await until(() => values(rendered).includes('nanum-gothic'));

    expect(requests.at(-1)?.filter).toBe('gothic');
    expect(values(rendered)).toEqual(['nanum-gothic']);
  });

  it('keeps the answer to the latest text when an older answer arrives after it', async () => {
    let releaseSlow: () => void = () => undefined;
    answer = request => request.filter === 'go'
      ? new Promise(resolve => (releaseSlow = () => resolve([{ value: 'old', label: 'Old' }])))
      : Promise.resolve([{ value: request.filter ? 'new' : 'inter-bold', label: 'New' }]);
    const rendered = await render(dynamicChoice({ optionsSourceId: 'macrodeck.fonts', dynamicOptions: true }));

    combobox(rendered).filterChange.emit('go');
    await until(() => requests.some(request => request.filter === 'go'));
    combobox(rendered).filterChange.emit('goth');
    await until(() => values(rendered).includes('new'));
    releaseSlow();
    await new Promise(resolve => setTimeout(resolve, 50));
    await tick(rendered);

    expect(values(rendered)).toEqual(['new']);
  });

  it('shows a saved font that is not on the first page by asking for it by id', async () => {
    answer = async request => request.filter === 'rare-face'
      ? [{ value: 'rare-face', label: 'Rare Face Bold' }]
      : [{ value: 'inter-bold', label: 'Inter Bold' }];
    const rendered = await render(dynamicChoice({
      optionsSourceId: 'macrodeck.fonts',
      dynamicOptions: true,
      value: 'rare-face',
    }));
    await until(() => values(rendered).includes('rare-face'));

    expect(values(rendered)).toEqual(['inter-bold', 'rare-face']);
  });

  it('does not ask the host for another Macro Deck source', async () => {
    await render(dynamicChoice({ optionsSourceId: 'macrodeck.variables', dynamicOptions: true }));

    expect(requests).toEqual([]);
  });

  it('keeps the options a tree ships itself', async () => {
    const rendered = await render(dynamicChoice({
      optionsSourceId: 'macrodeck.fonts',
      dynamicOptions: true,
      options: [{ value: 'own', label: 'Own' }],
    }));

    expect(requests).toEqual([]);
    const select = rendered.fixture.debugElement.query(By.directive(SelectComponent)).componentInstance as SelectComponent;
    expect(select.options).toEqual([{ value: 'own', label: 'Own' }]);
  });

  it('says that typing finds more fonts only when the host answered a full page', async () => {
    const page = Array.from({ length: 2000 }, (_, index) => ({ value: `face-${index}`, label: `Face ${index}` }));
    answer = async () => page;
    const capped = await render(dynamicChoice({ optionsSourceId: 'macrodeck.fonts', dynamicOptions: true }));
    const cappedPlaceholder = combobox(capped).placeholder;
    TestBed.resetTestingModule();
    answer = async () => page.slice(0, 30);
    const complete = await render(dynamicChoice({ optionsSourceId: 'macrodeck.fonts', dynamicOptions: true }));

    expect(cappedPlaceholder).not.toBe('');
    expect(combobox(complete).placeholder).toBe('');
  });
});

describe('shared-ui-node filter text of a searchable choice', () => {
  afterEach(() => TestBed.resetTestingModule());

  function fontChoice(events: string[]): UiNode {
    return {
      id: 'fontFamily',
      type: 'choice',
      properties: {
        label: 'Font',
        searchable: true,
        value: '',
        events,
        options: [{ value: 'Arial', label: 'Arial', metadata: { fontFaceId: 'arial-400-100-upright' } }],
      },
    };
  }

  async function typeInto(rendered: RenderedTree, text: string): Promise<void> {
    (rendered.fixture.debugElement.query(By.directive(ComboboxComponent)).componentInstance as ComboboxComponent)
      .filterChange.emit(text);
    await tick(rendered);
  }

  it('sends the typed text to a provider that declares the filter event', async () => {
    const rendered = await renderTree(fontChoice(['change', 'filter']));
    await tick(rendered);

    await typeInto(rendered, 'ari');

    expect(rendered.events).toContain(jasmine.objectContaining({ nodeId: 'fontFamily', name: 'filter', data: 'ari' }));
  });

  it('keeps the typed text local for a provider that does not declare it', async () => {
    const rendered = await renderTree(fontChoice(['change']));
    await tick(rendered);

    await typeInto(rendered, 'ari');

    expect(rendered.events.filter(event => event.name === 'filter')).toEqual([]);
  });
});
