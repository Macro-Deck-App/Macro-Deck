import { provideZonelessChangeDetection, signal } from '@angular/core';
import { TestBed } from '@angular/core/testing';
import { Subject } from 'rxjs';

import { ActionBlock, ActionBlockDefinition, ActionBranch, ActionFlow, AppStrings, Script, Variable } from '@macro-deck/runtime';
import { ApiService, LocalizationService, ToastService } from '@shared';
import { ActionClipboardService } from '../../../services/action-clipboard.service';
import { ScriptService } from '../../../services/script.service';
import { defaultActionDefs } from '../default-action-defs';
import { ActionFlowStore } from './action-flow.store';

const DEFAULT_ACTION_DEFS = defaultActionDefs(key => key);

function fakeApiService(extra: Record<string, unknown> = {}): ApiService {
  return {
    onNotification: () => new Subject(),
    connectionStateSignal: signal('disconnected'),
    ...extra,
  } as unknown as ApiService;
}

describe('ActionFlowStore.updateParam valueLabel', () => {
  let store: ActionFlowStore;

  const blockId = 'block-1';

  function flowWith(block: ActionBlock): ActionFlow {
    return { triggerId: 't', triggerType: 'onShortPress', children: [block] };
  }

  function currentParam() {
    return store.flows()[0].children[0].parameters!.find(p => p.name === 'folderId')!;
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    store.flows.set([
      flowWith({
        id: blockId,
        type: 'action',
        blockType: 'deck.change-folder',
        label: 'Change Folder',
        color: '#000',
        parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: '' }],
      }),
    ]);
  });

  it('stores the value and the picked label together', () => {
    store.updateParam(blockId, 'folderId', 'guid-123', 'Living Room');

    expect(currentParam().value as string).toBe('guid-123');
    expect(currentParam().valueLabel).toBe('Living Room');
  });

  it('clears a previously cached label when the value changes without one', () => {
    store.updateParam(blockId, 'folderId', 'guid-123', 'Living Room');
    store.updateParam(blockId, 'folderId', 'guid-456');

    expect(currentParam().value as string).toBe('guid-456');
    expect(currentParam().valueLabel).toBeUndefined();
  });

  it('keeps the cached label when the same value is written again without one', () => {
    store.flows.set([
      flowWith({
        id: blockId,
        type: 'action',
        blockType: 'deck.change-folder',
        label: 'Change Folder',
        color: '#000',
        parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123', valueLabel: 'Living Room' }],
      }),
    ]);

    store.updateParam(blockId, 'folderId', 'guid-123');

    expect(currentParam().value as string).toBe('guid-123');
    expect(currentParam().valueLabel).toBe('Living Room');
  });

  it('an explicitly passed label still wins', () => {
    store.flows.set([
      flowWith({
        id: blockId,
        type: 'action',
        blockType: 'deck.change-folder',
        label: 'Change Folder',
        color: '#000',
        parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123', valueLabel: 'Living Room' }],
      }),
    ]);

    store.updateParam(blockId, 'folderId', 'guid-123', 'Wohnzimmer');

    expect(currentParam().valueLabel).toBe('Wohnzimmer');
  });

  it('a reference value drops the label', () => {
    store.flows.set([
      flowWith({
        id: blockId,
        type: 'action',
        blockType: 'deck.change-folder',
        label: 'Change Folder',
        color: '#000',
        parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123', valueLabel: 'Living Room' }],
      }),
    ]);

    store.updateParam(blockId, 'folderId', { $var: 'target' });

    expect(currentParam().valueLabel).toBeUndefined();
    expect(currentParam().value as object).toEqual({ $var: 'target' });
  });

  it('updateEventParam obeys the same rule', () => {
    store.flows.set([
      {
        triggerId: 'evt-1',
        triggerType: 'onEvent',
        event: {
          providerId: 'p',
          eventId: 'e',
          parameters: [{ name: 'deviceId', type: 'dynamic-choice', label: 'Device', value: 'dev-1', valueLabel: 'Kitchen' }],
        },
        children: [],
      },
    ]);

    store.updateEventParam('evt-1', 'deviceId', 'dev-1');
    expect(store.flows()[0].event!.parameters!.find(p => p.name === 'deviceId')!.valueLabel).toBe('Kitchen');

    store.updateEventParam('evt-1', 'deviceId', 'dev-2');
    expect(store.flows()[0].event!.parameters!.find(p => p.name === 'deviceId')!.valueLabel).toBeUndefined();
  });
});

describe('ActionFlowStore.cacheParamLabel', () => {
  let store: ActionFlowStore;
  let emitted: ActionFlow[][];

  const blockId = 'block-1';

  function flowWith(...children: ActionBlock[]): ActionFlow {
    return { triggerId: 't', triggerType: 'onShortPress', children };
  }

  function paramOf(id: string, name: string) {
    return store.flows()[0].children
      .find(b => b.id === id)!.parameters!.find(p => p.name === name)!;
  }

  beforeEach(() => {
    emitted = [];
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    store.connect(flows => emitted.push(flows));
  });

  it('records the label without reporting a change', () => {
    store.flows.set([
      flowWith({
        id: blockId,
        type: 'action',
        blockType: 'deck.change-folder',
        label: 'Change Folder',
        color: '#000',
        parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123' }],
      }),
    ]);

    store.cacheParamLabel(blockId, 'folderId', 'guid-123', 'Living Room');

    expect(paramOf(blockId, 'folderId').valueLabel).toBe('Living Room');
    expect(paramOf(blockId, 'folderId').value as string).toBe('guid-123');
    expect(emitted.length).toBe(0);
  });

  it('ordinary edits still report a change', () => {
    store.flows.set([
      flowWith({
        id: blockId,
        type: 'action',
        blockType: 'deck.change-folder',
        label: 'Change Folder',
        color: '#000',
        parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123' }],
      }),
    ]);

    store.updateParam(blockId, 'folderId', 'guid-456', 'Bedroom');

    expect(emitted.length).toBe(1);
  });

  it('only the named block\'s named parameter', () => {
    store.flows.set([
      flowWith(
        {
          id: 'block-1',
          type: 'action',
          blockType: 'deck.change-folder',
          label: 'Change Folder',
          color: '#000',
          parameters: [
            { name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123' },
            { name: 'sceneName', type: 'string', label: 'Scene', value: 'guid-123' },
          ],
        },
        {
          id: 'block-2',
          type: 'action',
          blockType: 'deck.change-folder',
          label: 'Change Folder',
          color: '#000',
          parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123' }],
        },
      ),
    ]);

    store.cacheParamLabel('block-1', 'folderId', 'guid-123', 'Living Room');

    expect(paramOf('block-1', 'folderId').valueLabel).toBe('Living Room');
    expect(paramOf('block-1', 'sceneName').valueLabel).toBeUndefined();
    expect(paramOf('block-2', 'folderId').valueLabel).toBeUndefined();
  });

  it('ignores a label for a value that has changed since', () => {
    store.flows.set([
      flowWith({
        id: blockId,
        type: 'action',
        blockType: 'deck.change-folder',
        label: 'Change Folder',
        color: '#000',
        parameters: [{ name: 'folderId', type: 'dynamic-choice', label: 'Folder', value: 'guid-123' }],
      }),
    ]);

    store.updateParam(blockId, 'folderId', 'guid-999');
    store.cacheParamLabel(blockId, 'folderId', 'guid-123', 'Living Room');

    expect(paramOf(blockId, 'folderId').value as string).toBe('guid-999');
    expect(paramOf(blockId, 'folderId').valueLabel).toBeUndefined();
    expect(emitted.length).toBe(1);
  });
});

describe('ActionFlowStore.toggleDisabled', () => {
  let store: ActionFlowStore;

  function makeBlock(id: string, children?: ActionBlock[]): ActionBlock {
    return { id, type: 'action', blockType: 'system.run', label: 'Run', color: '#000', children };
  }

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
  });

  function setFlow(...children: ActionBlock[]): void {
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children }]);
  }

  it('switches a block off and back on', () => {
    setFlow(makeBlock('block-1'));

    store.toggleDisabled('block-1');
    expect(store.flows()[0].children[0].disabled).toBeTrue();

    store.toggleDisabled('block-1');
    expect(store.flows()[0].children[0].disabled).toBeFalse();
  });

  it('reaches a nested block without touching its container', () => {
    setFlow(makeBlock('container', [makeBlock('nested')]));

    store.toggleDisabled('nested');

    expect(store.flows()[0].children[0].disabled).toBeFalsy();
    expect(store.flows()[0].children[0].children![0].disabled).toBeTrue();
  });

  it('leaves nested blocks alone when the container is switched off', () => {
    setFlow(makeBlock('container', [makeBlock('nested')]));

    store.toggleDisabled('container');

    expect(store.flows()[0].children[0].children![0].disabled).toBeFalsy();
  });
});

describe('ActionFlowStore.updateBlockComment', () => {
  let store: ActionFlowStore;
  let emitted: ActionFlow[][];

  function makeBlock(id: string, children?: ActionBlock[]): ActionBlock {
    return { id, type: 'action', blockType: 'system.run', label: 'Run', color: '#000', children };
  }

  beforeEach(() => {
    emitted = [];
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    store.connect(flows => emitted.push(flows));
  });

  function setFlow(...children: ActionBlock[]): void {
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children }]);
  }

  it('sets a comment on a top-level block', () => {
    setFlow(makeBlock('block-1'));

    store.updateBlockComment('block-1', 'Retry three times before giving up');

    expect(store.flows()[0].children[0].comment).toBe('Retry three times before giving up');
  });

  it('reaches a nested block without disturbing its container', () => {
    setFlow(makeBlock('container', [makeBlock('nested')]));

    store.updateBlockComment('nested', 'Nested note');

    expect(store.flows()[0].children[0].comment).toBeUndefined();
    expect(store.flows()[0].children[0].children![0].comment).toBe('Nested note');
  });

  it('drops the key entirely for a whitespace-only value', () => {
    setFlow(makeBlock('block-1'));
    store.updateBlockComment('block-1', 'A note');

    store.updateBlockComment('block-1', '   ');

    const block = store.flows()[0].children[0];
    expect('comment' in block).toBeFalse();
  });

  it('leaves other fields untouched', () => {
    setFlow({ ...makeBlock('block-1'), disabled: true, label: 'Run' });

    store.updateBlockComment('block-1', 'A note');

    const block = store.flows()[0].children[0];
    expect(block.disabled).toBeTrue();
    expect(block.label).toBe('Run');
  });

  it('emits the change', () => {
    setFlow(makeBlock('block-1'));

    store.updateBlockComment('block-1', 'A note');

    expect(emitted.length).toBe(1);
  });
});

describe('ActionFlowStore run', () => {
  let store: ActionFlowStore;
  let runActionFlow: jasmine.Spy;

  function makeBlock(id: string, disabled?: boolean): ActionBlock {
    return { id, type: 'action', blockType: 'system.run', label: 'Run', color: '#000', disabled };
  }

  beforeEach(() => {
    runActionFlow = jasmine.createSpy('runActionFlow')
      .and.resolveTo({ success: true, status: 'Succeeded', durationMs: 1, executionId: 'exec-1', actions: [] });

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService({ runActionFlow, clientId: 'client-1' }) },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    store.selectedTriggerId.set('onShortPress');
  });

  function setFlow(...children: ActionBlock[]): void {
    store.flows.set([{ triggerId: 'flow-1', triggerType: 'onShortPress', children }]);
  }

  it('sends the flow as authored, selected by its trigger id', async () => {
    store.previewScope.set('widget');
    store.previewScopeRefId.set('widget-1');
    setFlow(makeBlock('block-1'));

    const response = await store.runSelectedFlow();

    expect(response?.status).toBe('Succeeded');
    expect(runActionFlow).toHaveBeenCalledOnceWith({
      flows: JSON.stringify(store.flows()),
      triggerId: 'flow-1',
      scope: 'widget',
      scopeRefId: 'widget-1',
      clientId: 'client-1',
    });
  });

  it('returns the host response as-is, including a failure', async () => {
    runActionFlow.and.resolveTo({ success: false, status: 'Failed', durationMs: 0, error: { code: 'X', message: 'nope' } });
    setFlow(makeBlock('block-1'));

    const response = await store.runSelectedFlow();

    expect(response?.status).toBe('Failed');
    expect(response?.error?.message).toBe('nope');
  });

  it('reports an unreachable host instead of throwing', async () => {
    runActionFlow.and.rejectWith(new Error('offline'));
    setFlow(makeBlock('block-1'));

    const response = await store.runSelectedFlow();

    expect(response?.success).toBeFalse();
    expect(response?.error?.message).toBe('The actions could not be run');
    expect(store.running()).toBeFalse();
  });

  it('cannot run a flow whose every block is switched off', () => {
    setFlow(makeBlock('block-1', true));

    expect(store.canRun()).toBeFalse();
  });

  it('can run once one block is enabled', () => {
    setFlow(makeBlock('block-1', true), makeBlock('block-2'));

    expect(store.canRun()).toBeTrue();
  });

  it('cannot run a trigger that has no flow yet', () => {
    store.selectedTriggerId.set('onLongPress');
    setFlow(makeBlock('block-1'));

    expect(store.canRun()).toBeFalse();
  });
});

describe('ActionFlowStore.duplicateBlocks', () => {
  let store: ActionFlowStore;
  let emitted: ActionFlow[][];
  let cloneSecret: jasmine.Spy;

  function makeBlock(overrides: Partial<ActionBlock> = {}): ActionBlock {
    return {
      id: 'block-1',
      type: 'action',
      blockType: 'system.kill-process',
      label: 'Kill Application',
      color: '#000',
      parameters: [{ name: 'processName', type: 'string', label: 'Process', value: 'SteelSeriesGG' }],
      ...overrides,
    };
  }

  beforeEach(() => {
    cloneSecret = jasmine.createSpy('cloneSecret');
    emitted = [];

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService({ cloneSecret }) },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    store.connect(flows => emitted.push(flows));
  });

  function setFlow(...children: ActionBlock[]): void {
    store.flows.set([{ triggerId: 't', triggerType: 'onShortPress', children }]);
  }

  it('inserts an independent copy with a fresh id directly after the original', async () => {
    setFlow(makeBlock(), makeBlock({ id: 'block-2', label: 'Other' }));

    await store.duplicateBlocks(['block-1']);

    const children = store.flows()[0].children;
    expect(children.length).toBe(3);
    expect(children[1].label).toBe('Kill Application');
    expect(children[1].id).not.toBe('block-1');
    expect(children[1].parameters![0].value as string).toBe('SteelSeriesGG');
    expect(children[2].id).toBe('block-2');
    expect(emitted.length).toBe(1);
  });

  it('marks the copy expanded so it can be edited right away', async () => {
    setFlow(makeBlock());

    await store.duplicateBlocks(['block-1']);

    expect(store.isExpanded(store.flows()[0].children[1].id)).toBeTrue();
  });

  it('re-keys secret references through the host so the copy owns its secrets', async () => {
    cloneSecret.and.resolveTo({ id: 'secret-copy' });
    setFlow(makeBlock({
      parameters: [{ name: 'token', type: 'secret', label: 'Token', value: { $secret: 'secret-1' } }],
    }));

    await store.duplicateBlocks(['block-1']);

    expect(cloneSecret).toHaveBeenCalledOnceWith('secret-1');
    const copy = store.flows()[0].children[1];
    expect(copy.parameters![0].value as object).toEqual({ $secret: 'secret-copy' });
  });

  it('drops a secret reference the host could not clone instead of sharing it', async () => {
    cloneSecret.and.rejectWith(new Error('host unreachable'));
    setFlow(makeBlock({
      parameters: [{ name: 'token', type: 'secret', label: 'Token', value: { $secret: 'secret-1' } }],
    }));

    await store.duplicateBlocks(['block-1']);

    const copy = store.flows()[0].children[1];
    expect(copy.parameters![0].value).toBeNull();
  });

  it('does nothing for an unknown block id', async () => {
    setFlow(makeBlock());

    await store.duplicateBlocks(['missing']);

    expect(store.flows()[0].children.length).toBe(1);
    expect(emitted.length).toBe(0);
  });

  it('keeps the comment on the copy', async () => {
    setFlow(makeBlock({ comment: 'Do not remove' }));

    await store.duplicateBlocks(['block-1']);

    expect(store.flows()[0].children[1].comment).toBe('Do not remove');
  });
});

describe('ActionFlowStore.addTrigger / removeTrigger', () => {
  let store: ActionFlowStore;
  let emitted: ActionFlow[][];

  beforeEach(() => {
    emitted = [];
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    store.connect(flows => emitted.push(flows));
  });

  it('adds an empty flow for the trigger and selects it', () => {
    store.addTrigger('onLongPress');

    expect(store.flows()).toEqual([
      { triggerId: 'onLongPress', triggerType: 'onLongPress', triggerLabel: 'onLongPress', children: [] },
    ]);
    expect(store.selectedTriggerId()).toBe('onLongPress');
    expect(emitted.length).toBe(1);
  });

  it('uses the connected label lookup for the new flow', () => {
    store.connect(
      flows => emitted.push(flows),
      triggerType => (triggerType === 'onLongPress' ? 'Long Press' : undefined),
    );

    store.addTrigger('onLongPress');

    expect(store.flows()[0].triggerLabel).toBe('Long Press');
  });

  it('matches a differently-cased persisted trigger type, as the host does', () => {
    store.flows.set([
      { triggerId: 'OnLongPress', triggerType: 'OnLongPress', children: [{ id: 'b1' } as never] },
    ]);
    emitted = [];

    store.addTrigger('onLongPress');
    expect(store.flows().length).toBe(1);

    store.removeTrigger('onLongPress');
    expect(store.flows()).toEqual([]);
  });

  it('is idempotent: a second call just re-selects instead of creating a second flow', () => {
    store.addTrigger('onLongPress');
    store.selectedTriggerId.set('onShortPress');
    emitted = [];

    store.addTrigger('onLongPress');

    expect(store.flows().length).toBe(1);
    expect(store.selectedTriggerId()).toBe('onLongPress');
    expect(emitted.length).toBe(0);
  });

  it('reuses the flow addTrigger created when an action is picked into it', () => {
    store.addTrigger('onLongPress');

    store.requestAdd(store.rootListId());
    store.pickAction(DEFAULT_ACTION_DEFS[0]);

    const flows = store.flows().filter(f => f.triggerType === 'onLongPress');
    expect(flows.length).toBe(1);
    expect(flows[0].children.length).toBe(1);
  });

  it('removes the trigger and, when it was selected, falls back to Short Press', () => {
    store.addTrigger('onLongPress');

    store.removeTrigger('onLongPress');

    expect(store.flows()).toEqual([]);
    expect(store.selectedTriggerId()).toBe('onShortPress');
  });

  it('leaves the selection alone when the removed tab was not the selected one', () => {
    store.addTrigger('onLongPress');
    store.addTrigger('onTouchStart');
    store.selectedTriggerId.set('onTouchStart');
    emitted = [];

    store.removeTrigger('onLongPress');

    expect(store.selectedTriggerId()).toBe('onTouchStart');
    expect(store.flows().some(f => f.triggerType === 'onLongPress')).toBeFalse();
    expect(emitted.length).toBe(1);
  });

  it('leaves event flows and other fixed flows untouched', () => {
    store.flows.set([
      { triggerId: 'evt-1', triggerType: 'onEvent', children: [] },
      { triggerId: 'onShortPress', triggerType: 'onShortPress', children: [{ id: 'b1' } as never] },
    ]);
    store.addTrigger('onLongPress');

    store.removeTrigger('onLongPress');

    expect(store.flows().map(f => f.triggerId)).toEqual(['evt-1', 'onShortPress']);
  });

  it('is a no-op for a trigger that was never added', () => {
    store.removeTrigger('onLongPress');

    expect(emitted.length).toBe(0);
  });

  it('does not auto-prune: removing every block leaves the flow present with no children', () => {
    store.addTrigger('onLongPress');
    store.requestAdd(store.rootListId());
    store.pickAction(DEFAULT_ACTION_DEFS[0]);
    const blockId = store.flows().find(f => f.triggerType === 'onLongPress')!.children[0].id;

    store.removeBlock(blockId);

    const flow = store.flows().find(f => f.triggerType === 'onLongPress');
    expect(flow).toBeDefined();
    expect(flow!.children).toEqual([]);
  });
});

describe('ActionFlowStore.hasOwnerWidget', () => {
  let store: ActionFlowStore;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
  });

  it('is false by default', () => {
    expect(store.hasOwnerWidget()).toBeFalse();
  });

  it('is true once the script toggle is on', () => {
    store.scriptRunsOnWidget.set(true);

    expect(store.hasOwnerWidget()).toBeTrue();
  });

  it('has no owner widget in the script editor, whose variable scope is the script', () => {
    store.previewScope.set('script');
    store.previewScopeRefId.set('script-1');

    expect(store.hasOwnerWidget()).toBeFalse();
    expect(store.previewOwnerWidgetId()).toBeUndefined();
    expect(store.resolvedOwner()).toBeNull();
  });

  it('never resolves $self to the script id when the script runs on a widget', () => {
    store.previewScope.set('script');
    store.previewScopeRefId.set('script-1');
    store.scriptRunsOnWidget.set(true);

    expect(store.hasOwnerWidget()).toBeTrue();
    expect(store.previewOwnerWidgetId()).toBeUndefined();
    expect(store.resolvedOwner()).toBeNull();
  });

  it('keeps the edited widget as the owner in the widget editor', () => {
    store.previewScope.set('widget');
    store.previewScopeRefId.set('w-1');
    store.ownerWidgetId.set('w-1');

    expect(store.previewOwnerWidgetId()).toBe('w-1');
    expect(store.resolvedOwner()).toEqual({ kind: 'widget', widgetId: 'w-1' });
  });

  it('is true for a widget flow regardless of the script toggle', () => {
    for (const scriptRunsOnWidget of [true, false]) {
      store.previewScope.set('widget');
      store.previewScopeRefId.set('w-1');
      store.scriptRunsOnWidget.set(scriptRunsOnWidget);

      expect(store.hasOwnerWidget())
        .withContext(`scriptRunsOnWidget=${scriptRunsOnWidget}`)
        .toBeTrue();
    }
  });

  // Acceptance scenario 12 (second half): turning the toggle off while a flow still targets `$self`
  // must surface the validation error, not silently rewrite the flow's stored target value.
  it('surfaces the validation error, without touching the flow, when the toggle is turned off under a $self target', () => {
    const flowWithSelfTarget: ActionFlow[] = [{
      triggerId: 'onRun',
      triggerType: 'onRun',
      children: [{
        id: 'block-1',
        type: 'action',
        blockType: 'app.macro-deck.widget.set-label',
        label: 'Set Label',
        color: '#000',
        parameters: [{ name: 'widget', type: 'widget-target', label: 'Widget', value: '$self', required: true }],
      }],
    }];
    store.flows.set(flowWithSelfTarget);
    store.scriptRunsOnWidget.set(true);
    expect(store.validation().valid).toBeTrue();

    store.scriptRunsOnWidget.set(false);

    expect(store.validation().valid).toBeFalse();
    expect(store.validation().errors.some(e => e.blockId === 'block-1')).toBeTrue();
    expect(store.flows()).toEqual(flowWithSelfTarget);
  });
});

describe('ActionFlowStore copy/cut/paste', () => {
  let store: ActionFlowStore;
  let clipboard: ActionClipboardService;
  let emitted: ActionFlow[][];
  let cloneSecret: jasmine.Spy;

  function makeBlock(overrides: Partial<ActionBlock> = {}): ActionBlock {
    return {
      id: 'block-1',
      type: 'action',
      blockType: 'system.kill-process',
      label: 'Kill Application',
      color: '#000',
      parameters: [{ name: 'processName', type: 'string', label: 'Process', value: 'Steam' }],
      ...overrides,
    };
  }

  function makeLoop(id: string, children: ActionBlock[]): ActionBlock {
    return { id, type: 'loop', blockType: 'flow.repeat', label: 'Repeat', color: '#000', children };
  }

  beforeEach(() => {
    cloneSecret = jasmine.createSpy('cloneSecret');
    emitted = [];

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService({ cloneSecret }) },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    clipboard = TestBed.inject(ActionClipboardService);
    clipboard.clear();
    store.connect(flows => emitted.push(flows));
    store.previewScope.set('widget');
    store.previewScopeRefId.set('widget-a');
    store.selectedTriggerId.set('onShortPress');
  });

  function setFlow(...children: ActionBlock[]): void {
    store.flows.set([{ triggerId: 'onShortPress', triggerType: 'onShortPress', children }]);
  }

  it('pastes an independent copy with fresh ids all the way down', async () => {
    setFlow(makeLoop('loop-1', [makeBlock({ id: 'inner-1' })]));
    store.copyBlocks(['loop-1']);

    await store.pasteAfter('loop-1');

    const children = store.flows()[0].children;
    expect(children.length).toBe(2);
    expect(children[1].id).not.toBe('loop-1');
    expect(children[1].children![0].id).not.toBe('inner-1');
    expect(children[1].children![0].label).toBe('Kill Application');
  });

  it('pastes into a nested list', async () => {
    setFlow(makeBlock(), makeLoop('loop-1', []));
    store.copyBlocks(['block-1']);

    await store.pasteIntoList('children:loop-1');

    const loop = store.flows()[0].children[1];
    expect(loop.children!.length).toBe(1);
    expect(loop.children![0].label).toBe('Kill Application');
    expect(loop.children![0].id).not.toBe('block-1');
  });

  it('pastes into an If branch', async () => {
    const branch = {
      id: 'if-1',
      type: 'condition' as const,
      blockType: 'flow.if',
      label: 'If',
      color: '#000',
      branches: [{ id: 'branch-1', kind: 'if' as const, children: [] }],
    };
    setFlow(makeBlock(), branch);
    store.copyBlocks(['block-1']);

    await store.pasteIntoList('branch:if-1:branch-1');

    const children = store.flows()[0].children[1].branches![0].children;
    expect(children.length).toBe(1);
    expect(children[0].label).toBe('Kill Application');
  });

  it('does not insert anything for a list that does not exist', async () => {
    setFlow(makeBlock());
    store.copyBlocks(['block-1']);

    await store.pasteIntoList('children:nowhere');

    expect(store.flows()[0].children.length).toBe(1);
  });

  it('keeps the copy reusable, so the same action can be pasted onto several targets', async () => {
    setFlow(makeBlock());
    store.copyBlocks(['block-1']);

    await store.pasteAfter('block-1');
    await store.pasteAfter('block-1');

    const ids = store.flows()[0].children.map(c => c.id);
    expect(ids.length).toBe(3);
    expect(new Set(ids).size).toBe(3);
    expect(clipboard.hasContent()).toBeTrue();
  });

  it('gives every paste its own secrets', async () => {
    cloneSecret.and.returnValues(
      Promise.resolve({ id: 'secret-copy-1' }),
      Promise.resolve({ id: 'secret-copy-2' }),
    );
    setFlow(makeBlock({
      parameters: [{ name: 'token', type: 'secret', label: 'Token', value: { $secret: 'secret-1' } }],
    }));
    store.copyBlocks(['block-1']);

    await store.pasteAfter('block-1');
    await store.pasteAfter('block-1');

    const secretIds = store.flows()[0].children
      .map(c => (c.parameters![0].value as { $secret: string }).$secret)
      .sort();
    expect(secretIds).toEqual(['secret-1', 'secret-copy-1', 'secret-copy-2']);
  });

  it('drops a secret the host could not clone rather than sharing the original', async () => {
    cloneSecret.and.rejectWith(new Error('host unreachable'));
    setFlow(makeBlock({
      parameters: [{ name: 'token', type: 'secret', label: 'Token', value: { $secret: 'secret-1' } }],
    }));
    store.copyBlocks(['block-1']);

    await store.pasteAfter('block-1');

    expect(store.flows()[0].children[1].parameters![0].value).toBeNull();
  });

  it('materialises the selected trigger flow when pasting into an empty tab', async () => {
    setFlow(makeBlock());
    store.copyBlocks(['block-1']);
    store.selectedTriggerId.set('onLongPress');

    await store.pasteIntoList(store.rootListId());

    const created = store.flows().find(f => f.triggerId === 'onLongPress');
    expect(created).toBeDefined();
    expect(created!.children.length).toBe(1);
    expect(created!.children[0].label).toBe('Kill Application');
  });

  it('removes the source right away when a cut is pasted into the same record', async () => {
    setFlow(makeBlock(), makeBlock({ id: 'block-2', label: 'Other' }));
    store.cutBlocks(['block-1']);
    expect(store.isCutSource('block-1')).toBeTrue();

    await store.pasteAfter('block-2');

    const children = store.flows()[0].children;
    expect(children.map(c => c.label)).toEqual(['Other', 'Kill Application']);
    expect(children.some(c => c.id === 'block-1')).toBeFalse();
    expect(clipboard.entry()).toBeNull();
  });

  it('leaves the source of a cross-record cut in place and defers it to that record saving', async () => {
    setFlow(makeBlock());
    store.cutBlocks(['block-1']);

    store.previewScopeRefId.set('widget-b');
    store.flows.set([{ triggerId: 'onShortPress', triggerType: 'onShortPress', children: [] }]);
    await store.pasteIntoList(store.rootListId());

    const pasted = store.flows()[0].children[0];
    expect(clipboard.entry()!.pendingPasteOwner).toEqual({ kind: 'widget', widgetId: 'widget-b' });
    expect(clipboard.entry()!.pendingPasteBlockIds).toEqual([pasted.id]);
  });

  it('degrades a cut to a copy when nothing names the record it came from', () => {
    store.previewScopeRefId.set(undefined);
    setFlow(makeBlock());

    store.cutBlocks(['block-1']);

    expect(clipboard.entry()!.isCut).toBeFalse();
    expect(store.isCutSource('block-1')).toBeFalse();
  });

  it('calls off a cut that has not been pasted anywhere', () => {
    setFlow(makeBlock());
    store.cutBlocks(['block-1']);

    store.cancelCut();

    expect(clipboard.entry()).toBeNull();
    expect(store.isCutSource('block-1')).toBeFalse();
  });

  it('does not clone secrets for a paste that cannot land', async () => {
    setFlow(makeBlock({
      parameters: [{ name: 'token', type: 'secret', label: 'Token', value: { $secret: 'secret-1' } }],
    }));
    store.copyBlocks(['block-1']);

    await store.pasteIntoList('children:nowhere');

    expect(cloneSecret).not.toHaveBeenCalled();
  });

  it('aborts a paste whose record changed while the secrets were being cloned', async () => {
    let releaseClone: (value: { id: string }) => void = () => undefined;
    cloneSecret.and.returnValue(new Promise<{ id: string }>(resolve => { releaseClone = resolve; }));
    setFlow(makeBlock({
      parameters: [{ name: 'token', type: 'secret', label: 'Token', value: { $secret: 'secret-1' } }],
    }));
    store.copyBlocks(['block-1']);

    const paste = store.pasteAfter('block-1');
    store.previewScopeRefId.set('widget-b');
    releaseClone({ id: 'secret-copy' });
    await paste;

    expect(store.flows()[0].children.length).toBe(1);
  });

  it('does nothing when there is nothing to paste', async () => {
    setFlow(makeBlock());

    await store.pasteAfter('block-1');

    expect(store.flows()[0].children.length).toBe(1);
    expect(emitted.length).toBe(0);
  });
});

describe('ActionFlowStore switch blocks', () => {
  let store: ActionFlowStore;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    store.flows.set([{
      triggerId: 't',
      triggerType: 'onShortPress',
      children: [{
        id: 'sw',
        type: 'switch',
        blockType: 'switch',
        label: 'Switch',
        color: '#000',
        subject: '',
        branches: [
          { id: 'c1', kind: 'case', value: '', children: [] },
          { id: 'else', kind: 'else', children: [] },
        ],
      }],
    }]);
  });

  const current = () => store.flows()[0].children[0];

  it('stores the subject and each case value on its own branch', () => {
    store.updateSwitchSubject('sw', { $var: 'repeat' });
    store.updateCaseValue('sw', 'c1', 'all');

    expect(current().subject as unknown).toEqual({ $var: 'repeat' });
    expect(current().branches![0].value as unknown).toBe('all');
  });

  it('adds a new case before the default', () => {
    store.addCase('sw');

    expect(current().branches!.map(b => b.kind)).toEqual(['case', 'case', 'else']);
  });

  it('removes a case but never the last one', () => {
    store.addCase('sw');
    const second = current().branches![1].id;

    store.removeCase('sw', second);
    store.removeCase('sw', 'c1');

    expect(current().branches!.map(b => b.id)).toEqual(['c1', 'else']);
  });

  it('removes the default', () => {
    store.removeBranch('sw', 'else');

    expect(current().branches!.map(b => b.id)).toEqual(['c1']);
  });
});

describe('ActionFlowStore if / else branches', () => {
  let store: ActionFlowStore;

  const branch = (id: string, kind: ActionBranch['kind']): ActionBranch => ({
    id,
    kind,
    ...(kind === 'else'
      ? {}
      : { condition: { kind: 'compare', id: `condition-${id}`, left: id, operator: '==', right: '1' } }),
    children: [{ id: `action-${id}`, type: 'action', blockType: 'test', label: id, color: '#000' }],
  });

  const first = branch('first', 'if');
  const second = branch('second', 'elseif');
  const third = branch('third', 'elseif');
  const otherwise = branch('otherwise', 'else');

  function setBranches(...branches: ActionBranch[]): void {
    store.flows.set([{
      triggerId: 't',
      triggerType: 'onShortPress',
      children: [{ id: 'cond', type: 'condition', blockType: 'ifElse', label: 'If / Else', color: '#000', branches }],
    }]);
  }

  const savedBranches = (): unknown => JSON.parse(JSON.stringify(store.flows()[0].children[0].branches));

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService() },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    setBranches(first, second, third, otherwise);
  });

  it('turns the next Else if into the If each time the If is removed', () => {
    store.removeBranch('cond', 'first');
    expect(savedBranches()).toEqual([{ ...second, kind: 'if' }, third, otherwise]);

    store.removeBranch('cond', 'second');
    expect(savedBranches()).toEqual([{ ...third, kind: 'if' }, otherwise]);
  });

  it('keeps the If when no Else if is left to replace it', () => {
    setBranches(first, otherwise);
    store.removeBranch('cond', 'first');
    expect(savedBranches()).toEqual([first, otherwise]);

    setBranches(first);
    store.removeBranch('cond', 'first');
    expect(savedBranches()).toEqual([first]);
  });

  it('removes an Else if or the Otherwise without touching the other branches', () => {
    store.removeBranch('cond', 'second');
    expect(savedBranches()).toEqual([first, third, otherwise]);

    store.removeBranch('cond', 'otherwise');
    expect(savedBranches()).toEqual([first, third]);
  });
});

describe('ActionFlowStore multi-action selection', () => {
  let store: ActionFlowStore;
  let clipboard: ActionClipboardService;
  let cloneSecret: jasmine.Spy;
  let toast: jasmine.Spy;

  function makeBlock(id: string, overrides: Partial<ActionBlock> = {}): ActionBlock {
    return {
      id,
      type: 'action',
      blockType: 'system.kill-process',
      label: `Action ${id}`,
      color: '#000',
      parameters: [{ name: 'processName', type: 'string', label: 'Process', value: id }],
      ...overrides,
    };
  }

  function makeLoop(id: string, children: ActionBlock[]): ActionBlock {
    return { id, type: 'loop', blockType: 'flow.repeat', label: 'Repeat', color: '#000', children };
  }

  function rootLabels(): string[] {
    return store.flows()[0].children.map(c => c.label);
  }

  beforeEach(() => {
    cloneSecret = jasmine.createSpy('cloneSecret');

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService({ cloneSecret }) },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    clipboard = TestBed.inject(ActionClipboardService);
    clipboard.clear();
    toast = spyOn(TestBed.inject(ToastService), 'show');
    store.connect(() => undefined);
    store.previewScope.set('widget');
    store.previewScopeRefId.set('widget-a');
    store.selectedTriggerId.set('onShortPress');
    store.flows.set([{
      triggerId: 'onShortPress',
      triggerType: 'onShortPress',
      children: [
        makeBlock('a'),
        makeBlock('b'),
        makeBlock('c'),
        makeBlock('d'),
        makeLoop('loop', [makeBlock('inner-1'), makeBlock('inner-2')]),
      ],
    }]);
  });

  it('adds and removes single actions with a toggle and reports them in list order', () => {
    store.toggleSelection('c');
    store.toggleSelection('a');
    store.toggleSelection('d');
    store.toggleSelection('c');

    expect(store.selectedIds()).toEqual(['a', 'd']);
    expect(store.isSelected('c')).toBeFalse();
  });

  it('starts a range from the action a plain click last landed on', () => {
    store.anchorSelection('a');
    expect(store.selectedIds()).toEqual([]);

    store.selectRange('c');

    expect(store.selectedIds()).toEqual(['a', 'b', 'c']);
  });

  it('selects the range between the last toggled action and a range click, in either direction', () => {
    store.toggleSelection('d');
    store.selectRange('b');

    expect(store.selectedIds()).toEqual(['b', 'c', 'd']);
  });

  it('keeps the selection within one list: an action from another list starts over there', () => {
    store.toggleSelection('a');
    store.toggleSelection('b');

    store.toggleSelection('inner-1');
    expect(store.selectedIds()).toEqual(['inner-1']);

    store.selectRange('c');
    expect(store.selectedIds()).toEqual(['c']);
  });

  it('selects every action of a list at once', () => {
    store.selectAllSiblings('inner-2');

    expect(store.selectedIds()).toEqual(['inner-1', 'inner-2']);
  });

  it('applies a command to the whole selection only when the action is part of it', () => {
    store.toggleSelection('a');
    store.toggleSelection('c');

    expect(store.commandTargets('c')).toEqual(['a', 'c']);
    expect(store.commandTargets('b')).toEqual(['b']);
  });

  it('forgets selected actions that no longer exist', () => {
    store.toggleSelection('a');
    store.toggleSelection('b');

    store.removeBlocks(['a']);

    expect(store.selectedIds()).toEqual(['b']);
  });

  it('copies several actions and pastes all of them in order with fresh ids', async () => {
    store.copyBlocks(['a', 'c']);

    await store.pasteAfter('d');

    expect(rootLabels()).toEqual(['Action a', 'Action b', 'Action c', 'Action d', 'Action a', 'Action c', 'Repeat']);
    const ids = store.flows()[0].children.map(c => c.id);
    expect(new Set(ids).size).toBe(ids.length);
  });

  it('pastes several actions at the end of a nested list', async () => {
    store.copyBlocks(['a', 'b']);

    await store.pasteIntoList('children:loop');

    expect(store.flows()[0].children[4].children!.map(c => c.label))
      .toEqual(['Action inner-1', 'Action inner-2', 'Action a', 'Action b']);
  });

  it('duplicates the selected actions in order right after the last one', async () => {
    await store.duplicateBlocks(['a', 'b']);

    expect(rootLabels()).toEqual(['Action a', 'Action b', 'Action a', 'Action b', 'Action c', 'Action d', 'Repeat']);
  });

  it('deletes every selected action', () => {
    store.removeBlocks(['b', 'd']);

    expect(rootLabels()).toEqual(['Action a', 'Action c', 'Repeat']);
  });

  it('moves every cut action when they are pasted into the same record', async () => {
    store.cutBlocks(['a', 'b']);
    expect(store.isCutSource('a') && store.isCutSource('b')).toBeTrue();

    await store.pasteAfter('d');

    expect(rootLabels()).toEqual(['Action c', 'Action d', 'Action a', 'Action b', 'Repeat']);
    expect(clipboard.entry()).toBeNull();
  });

  it('defers removing every cut action until another record that received them saves', async () => {
    store.cutBlocks(['a', 'b']);

    store.previewScopeRefId.set('widget-b');
    store.flows.set([{ triggerId: 'onShortPress', triggerType: 'onShortPress', children: [] }]);
    await store.pasteIntoList(store.rootListId());

    const pasted = store.flows()[0].children.map(c => c.id);
    expect(pasted.length).toBe(2);
    expect(clipboard.entry()!.origin!.blockIds).toEqual(['a', 'b']);
    expect(clipboard.entry()!.pendingPasteBlockIds).toEqual(pasted);
  });

  it('refuses to paste a cut into a nested list of an action being moved', async () => {
    store.cutBlocks(['loop']);

    await store.pasteIntoList('children:loop');
    await store.pasteAfter('inner-1');

    expect(store.flows()[0].children[4].children!.map(c => c.id)).toEqual(['inner-1', 'inner-2']);
    expect(clipboard.entry()!.isCut).toBeTrue();
  });

  it('still pastes a cut right after the action being moved', async () => {
    store.cutBlocks(['loop']);

    await store.pasteAfter('loop');

    expect(store.flows()[0].children.map(c => c.label)).toEqual(['Action a', 'Action b', 'Action c', 'Action d', 'Repeat']);
    expect(store.flows()[0].children[4].id).not.toBe('loop');
  });

  it('clones the secrets of every pasted action in one pass and reports a failure once', async () => {
    cloneSecret.and.rejectWith(new Error('host unreachable'));
    const secret = (id: string) => [{ name: 'token', type: 'secret' as const, label: 'Token', value: { $secret: id } }];
    store.flows.set([{
      triggerId: 'onShortPress',
      triggerType: 'onShortPress',
      children: [
        makeBlock('s1', { parameters: secret('secret-1') }),
        makeBlock('s2', { parameters: secret('secret-2') }),
        makeBlock('s3', { parameters: secret('secret-1') }),
      ],
    }]);
    store.copyBlocks(['s1', 's2', 's3']);

    await store.pasteAfter('s3');

    expect(cloneSecret).toHaveBeenCalledTimes(2);
    expect(toast).toHaveBeenCalledTimes(1);
    expect(store.flows()[0].children.slice(3).map(c => c.parameters![0].value as unknown)).toEqual([null, null, null]);
  });
});

describe('ActionFlowStore move to script', () => {
  let store: ActionFlowStore;
  let clipboard: ActionClipboardService;
  let cloneSecret: jasmine.Spy;
  let toast: jasmine.Spy;
  let scripts: {
    scripts: ReturnType<typeof signal<Script[]>>;
    loadScripts: jasmine.Spy;
    createScript: jasmine.Spy;
    updateScript: jasmine.Spy;
  };

  const runScriptDef: ActionBlockDefinition = {
    blockType: 'action',
    type: 'action',
    label: 'Run Script',
    color: '#000',
    category: 'Scripts',
    integrationId: 'app.macro-deck.scripts',
    actionId: 'run-script',
    role: 'run-script',
    parameters: [{ name: 'scriptId', type: 'dynamic-choice', label: 'Script' }],
  };

  function makeBlock(id: string, overrides: Partial<ActionBlock> = {}): ActionBlock {
    return { id, type: 'action', blockType: 'action', label: `Action ${id}`, color: '#000', ...overrides };
  }

  function makeScript(id: string, name: string, children: ActionBlock[] = []): Script {
    return {
      id,
      name,
      description: '',
      flows: [{ triggerId: 'onRun', triggerType: 'onRun', children }],
      inputs: [],
      runsOnWidget: false,
      createdAt: '',
      updatedAt: '',
    } as Script;
  }

  function root(): ActionBlock[] {
    return store.flows()[0].children;
  }

  function writtenBlocks(spy: jasmine.Spy, flowsArg: number): ActionBlock[] {
    const flows = spy.calls.mostRecent().args[flowsArg] as ActionFlow[];
    return flows.find(flow => flow.triggerType === 'onRun')!.children;
  }

  beforeEach(() => {
    cloneSecret = jasmine.createSpy('cloneSecret');
    scripts = {
      scripts: signal<Script[]>([]),
      loadScripts: jasmine.createSpy('loadScripts').and.resolveTo(),
      createScript: jasmine.createSpy('createScript'),
      updateScript: jasmine.createSpy('updateScript'),
    };
    scripts.createScript.and.callFake(async (name: string) =>
      ({ success: true, data: makeScript('new-script', name) }));
    scripts.updateScript.and.callFake(async (id: string) =>
      ({ success: true, data: scripts.scripts().find(s => s.id === id) }));

    TestBed.configureTestingModule({
      providers: [
        provideZonelessChangeDetection(),
        ActionFlowStore,
        { provide: ApiService, useValue: fakeApiService({ cloneSecret }) },
        { provide: ScriptService, useValue: scripts },
      ],
    });
    store = TestBed.inject(ActionFlowStore);
    clipboard = TestBed.inject(ActionClipboardService);
    clipboard.clear();
    toast = spyOn(TestBed.inject(ToastService), 'show');
    store.connect(() => undefined);
    store.availableBlocks.set([runScriptDef]);
    store.ownerWidgetId.set('widget-a');
    store.selectedTriggerId.set('onShortPress');
    store.flows.set([{
      triggerId: 'onShortPress',
      triggerType: 'onShortPress',
      children: [
        makeBlock('a'),
        makeBlock('if', {
          type: 'condition',
          blockType: 'ifElse',
          branches: [{ id: 'b1', kind: 'if', children: [makeBlock('nested')] }],
        }),
        makeBlock('c'),
        makeBlock('d'),
      ],
    }]);
  });

  it('creates a new script from an If/Else with everything nested in it and leaves a Run Script in its place', async () => {
    const done = await store.moveBlocksToScript(['if'], { name: '  Lights  ' });

    expect(done).toBeTrue();
    expect(scripts.createScript).toHaveBeenCalledOnceWith('Lights', undefined, jasmine.any(Array), true);
    const moved = writtenBlocks(scripts.createScript, 2);
    expect(moved.length).toBe(1);
    expect(moved[0].id).not.toBe('if');
    expect(moved[0].branches![0].children[0].label).toBe('Action nested');

    expect(root().map(b => b.label)).toEqual(['Action a', 'Run Script', 'Action c', 'Action d']);
    const runScript = root()[1];
    expect(runScript.parameters![0].value as string).toBe('new-script');
    expect(runScript.parameters![0].valueLabel).toBe('Lights');
    expect(store.isExpanded(runScript.id)).toBeTrue();
  });

  it('keeps the list order of a selection and puts the Run Script where the first selected action was', async () => {
    await store.moveBlocksToScript(['d', 'a'], { name: 'Two' });

    expect(writtenBlocks(scripts.createScript, 2).map(b => b.label)).toEqual(['Action a', 'Action d']);
    expect(root().map(b => b.label)).toEqual(['Run Script', 'Action if', 'Action c']);
  });

  it('does not make a script that runs on a widget from automation actions', async () => {
    store.ownerWidgetId.set(undefined);
    store.flowOwner.set({ kind: 'automation', automationId: 'auto-1' });

    await store.moveBlocksToScript(['a'], { name: 'From automation' });

    expect(scripts.createScript.calls.mostRecent().args[3]).toBeFalse();
  });

  it('makes the new script run on a widget only when the source script does', async () => {
    store.ownerWidgetId.set(undefined);
    for (const [scriptRunsOnWidget, blockId] of [[true, 'c'], [false, 'd']] as const) {
      store.flowOwner.set({ kind: 'script', scriptId: 'source' });
      store.scriptRunsOnWidget.set(scriptRunsOnWidget);

      expect(await store.moveBlocksToScript([blockId], { name: 'From script' })).toBeTrue();

      expect(scripts.createScript.calls.mostRecent().args[3])
        .withContext(`scriptRunsOnWidget=${scriptRunsOnWidget}`)
        .toBe(scriptRunsOnWidget);
    }
  });

  it('appends to an existing script after its own actions, reading it fresh from the host', async () => {
    scripts.loadScripts.and.callFake(async () => {
      scripts.scripts.set([makeScript('s1', 'Go live', [makeBlock('existing')])]);
    });

    await store.moveBlocksToScript(['c'], { scriptId: 's1' });

    expect(scripts.loadScripts).toHaveBeenCalled();
    expect(scripts.updateScript.calls.mostRecent().args[0]).toBe('s1');
    const flows = scripts.updateScript.calls.mostRecent().args[1].flows as ActionFlow[];
    expect(flows[0].children.map(b => b.label)).toEqual(['Action existing', 'Action c']);
    expect(root()[2].parameters![0].value as string).toBe('s1');
  });

  it('leaves the actions in place when the script cannot be written', async () => {
    scripts.createScript.and.resolveTo({ success: false, error: { code: 'X', message: 'Could not create' } });
    const before = store.flows();

    const done = await store.moveBlocksToScript(['a'], { name: 'Broken' });

    expect(done).toBeFalse();
    expect(store.flows()).toBe(before);
    expect(toast).toHaveBeenCalledWith('Could not create', { variant: 'error' });
  });

  it('writes nothing when a secret cannot be copied into the script', async () => {
    store.flows.update(flows => [{
      ...flows[0],
      children: [makeBlock('secret', { parameters: [{ name: 'token', type: 'secret', label: 'Token', value: { $secret: 's-1' } }] })],
    }]);
    cloneSecret.and.rejectWith(new Error('host unreachable'));

    const done = await store.moveBlocksToScript(['secret'], { name: 'With secret' });

    expect(done).toBeFalse();
    expect(scripts.createScript).not.toHaveBeenCalled();
    expect(root().map(b => b.id)).toEqual(['secret']);
  });

  it('tells the user and keeps this editor unchanged when it was switched to another widget meanwhile', async () => {
    scripts.createScript.and.callFake(async (name: string) => {
      store.ownerWidgetId.set('widget-b');
      return { success: true, data: makeScript('new-script', name) };
    });
    const before = store.flows();

    const done = await store.moveBlocksToScript(['a'], { name: 'Late' });

    expect(done).toBeTrue();
    expect(store.flows()).toBe(before);
    expect(toast).toHaveBeenCalledWith(TestBed.inject(LocalizationService)
      .translateKey(AppStrings.ActionBuilder.MoveToScript.MovedEditorUnchanged, { name: 'Late' }));
  });

  it('drops a pending cut of the moved actions so they cannot be pasted a second time', async () => {
    store.cutBlocks(['a']);

    await store.moveBlocksToScript(['a'], { name: 'Cut' });

    expect(clipboard.entry()).toBeNull();
  });

  it('blocks a Break whose loop is not moved with it, but not a loop that brings its Break along', () => {
    store.flows.set([{
      triggerId: 'onShortPress',
      triggerType: 'onShortPress',
      children: [makeBlock('loop', {
        type: 'loop',
        blockType: 'whileLoop',
        children: [makeBlock('if', {
          type: 'condition',
          blockType: 'ifElse',
          branches: [{ id: 'b1', kind: 'if', children: [makeBlock('break', { type: 'flow-control', blockType: 'break' })] }],
        })],
      })],
    }]);

    expect(store.moveToScriptBlocker(['if'])).toBe(AppStrings.ActionBuilder.MoveToScript.BlockedBreak);
    expect(store.moveToScriptBlocker(['loop'])).toBeNull();

    store.requestMoveToScript(['if']);
    expect(store.moveToScriptRequest()).toBeNull();
    expect(toast).toHaveBeenCalledWith(
      TestBed.inject(LocalizationService).translateKey(AppStrings.ActionBuilder.MoveToScript.BlockedBreak),
      { variant: 'error' },
    );
  });

  it('blocks the action that provides the widget state or icon, also when it is nested', () => {
    store.stateProviderBlockId.set('nested');
    expect(store.moveToScriptBlocker(['if'])).toBe(AppStrings.ActionBuilder.MoveToScript.BlockedProvider);

    store.stateProviderBlockId.set(undefined);
    store.iconProviderBlockId.set('c');
    expect(store.moveToScriptBlocker(['c'])).toBe(AppStrings.ActionBuilder.MoveToScript.BlockedProvider);
    expect(store.moveToScriptBlocker(['a'])).toBeNull();
  });

  it('warns about event values and variables that only exist where the actions are now', () => {
    store.variables.set([
      { id: 'input:count', name: 'count', scope: 'global', type: 'numeric', classification: 'user', value: '', origin: 'input' },
      { id: 'v1', name: 'mode', scope: 'automation', type: 'text', classification: 'user', value: '' },
      { id: 'v2', name: 'theme', scope: 'global', type: 'text', classification: 'user', value: '' },
    ] as Variable[]);
    store.flows.set([{
      triggerId: 'onShortPress',
      triggerType: 'onShortPress',
      children: [makeBlock('x', {
        parameters: [
          { name: 'text', type: 'string', label: 'Text', value: '{{ event.title }} {{ vars.count }} {{ vars.theme }}' },
          { name: 'other', type: 'string', label: 'Other', value: { $var: 'mode' } },
        ],
      })],
    }]);

    expect(store.moveToScriptWarnings(['x'])).toEqual({ eventValues: true, variableNames: ['count', 'mode'] });
  });

  it('leaves out the script being edited and scripts a moved Run Script starts', () => {
    store.flowOwner.set({ kind: 'script', scriptId: 'self' });
    store.flows.set([{
      triggerId: 'onRun',
      triggerType: 'onRun',
      children: [makeBlock('run', {
        integrationId: 'app.macro-deck.scripts',
        actionId: 'run-script',
        parameters: [{ name: 'scriptId', type: 'dynamic-choice', label: 'Script', value: 'other' }],
      })],
    }]);

    expect(store.moveToScriptExcludedIds(['run']).sort()).toEqual(['other', 'self']);
  });

  it('is only offered when Run Script is available', () => {
    expect(store.canMoveToScript()).toBeTrue();
    store.availableBlocks.set([]);
    expect(store.canMoveToScript()).toBeFalse();
  });
});
