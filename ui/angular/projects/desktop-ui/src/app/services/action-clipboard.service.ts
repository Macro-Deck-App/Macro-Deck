import { Injectable, computed, signal } from '@angular/core';
import { ActionBlock } from '@macro-deck/runtime';

export type ActionFlowOwner =
  | { kind: 'widget'; widgetId: string }
  | { kind: 'script'; scriptId: string }
  | { kind: 'automation'; automationId: string };

export function sameActionFlowOwner(a: ActionFlowOwner | null, b: ActionFlowOwner | null): boolean {
  if (!a || !b || a.kind !== b.kind) return false;
  if (a.kind === 'widget' && b.kind === 'widget') return a.widgetId === b.widgetId;
  if (a.kind === 'script' && b.kind === 'script') return a.scriptId === b.scriptId;
  if (a.kind === 'automation' && b.kind === 'automation') return a.automationId === b.automationId;
  return false;
}

export interface ActionClipboardEntry {
  blocks: ActionBlock[];
  isCut: boolean;
  origin: { owner: ActionFlowOwner; blockIds: string[] } | null;
  pendingPasteOwner: ActionFlowOwner | null;
  pendingPasteBlockIds: string[];
}

@Injectable({ providedIn: 'root' })
export class ActionClipboardService {
  private readonly _entry = signal<ActionClipboardEntry | null>(null);

  readonly entry = this._entry.asReadonly();

  readonly hasContent = computed(() => this._entry() !== null);

  readonly cutBlockIds = computed<ReadonlySet<string>>(() => {
    const entry = this._entry();
    return new Set(entry?.isCut ? entry.origin?.blockIds ?? [] : []);
  });

  copy(blocks: readonly ActionBlock[]): void {
    if (blocks.length === 0) return;
    this._entry.set({
      blocks: structuredClone([...blocks]),
      isCut: false,
      origin: null,
      pendingPasteOwner: null,
      pendingPasteBlockIds: [],
    });
  }

  cut(blocks: readonly ActionBlock[], owner: ActionFlowOwner): void {
    if (blocks.length === 0) return;
    this._entry.set({
      blocks: structuredClone([...blocks]),
      isCut: true,
      origin: { owner, blockIds: blocks.map(block => block.id) },
      pendingPasteOwner: null,
      pendingPasteBlockIds: [],
    });
  }

  markPasted(owner: ActionFlowOwner, blockIds: string[]): void {
    this._entry.update(entry =>
      entry?.isCut ? { ...entry, pendingPasteOwner: owner, pendingPasteBlockIds: [...blockIds] } : entry,
    );
  }

  clear(): void {
    this._entry.set(null);
  }
}
