import { ChangeDetectionStrategy, Component, Input, OnInit, ViewChild, computed, inject, signal } from '@angular/core';
import { FormsModule } from '@angular/forms';

import { AppStrings } from '@macro-deck/runtime';
import { ButtonComponent, ButtonGroupComponent, InputComponent, ModalComponent, TranslatePipe, dismissModal } from '@shared';
import { ScriptService } from '../../../services/script.service';
import { ActionFlowStore, MoveToScriptTarget } from '../services/action-flow.store';
import { normalizeScriptName, similarScripts } from './similar-scripts.util';

@Component({
  selector: 'app-move-to-script-dialog',
  standalone: true,
  imports: [FormsModule, ButtonComponent, ButtonGroupComponent, InputComponent, ModalComponent, TranslatePipe],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './move-to-script-dialog.component.html',
  styleUrls: ['./move-to-script-dialog.component.scss'],
})
export class MoveToScriptDialogComponent implements OnInit {
  @Input({ required: true }) blockIds: string[] = [];

  protected readonly store = inject(ActionFlowStore);
  protected readonly scripts = inject(ScriptService);
  protected readonly strings = AppStrings.ActionBuilder.MoveToScript;

  @ViewChild(ModalComponent) private modal?: ModalComponent;

  protected readonly name = signal('');
  protected readonly selectedId = signal<string | null>(null);
  protected readonly busy = signal(false);
  private readonly excluded = signal<ReadonlySet<string>>(new Set());

  protected readonly warnings = computed(() => this.store.moveToScriptWarnings(this.blockIds));
  protected readonly notOnWidget = computed(() => {
    const selected = this.selectedId();
    if (!selected || !this.store.hasOwnerWidget()) return false;
    return this.scripts.scripts().find(script => script.id === selected)?.runsOnWidget === false;
  });
  protected readonly hasWarnings = computed(() =>
    this.warnings().eventValues || this.warnings().variableNames.length > 0 || this.notOnWidget());

  protected readonly matches = computed(() => similarScripts(
    this.scripts.scripts().filter(script => !this.excluded().has(script.id)),
    this.name(),
  ));

  protected readonly canSubmit = computed(() =>
    !this.busy() && (this.selectedId() !== null || this.name().trim().length > 0));

  ngOnInit(): void {
    this.excluded.set(new Set(this.store.moveToScriptExcludedIds(this.blockIds)));
    void this.scripts.loadScripts();
  }

  protected onNameChange(value: string | number): void {
    this.name.set(String(value));
    this.selectedId.set(null);
  }

  protected select(scriptId: string): void {
    this.selectedId.set(this.selectedId() === scriptId ? null : scriptId);
  }

  protected isSameName(scriptName: string): boolean {
    const typed = normalizeScriptName(this.name());
    return typed.length > 0 && normalizeScriptName(scriptName) === typed;
  }

  protected async submit(): Promise<void> {
    if (!this.canSubmit()) return;
    const selected = this.selectedId();
    const target: MoveToScriptTarget = selected ? { scriptId: selected } : { name: this.name().trim() };

    this.busy.set(true);
    const done = await this.store.moveBlocksToScript(this.blockIds, target);
    this.busy.set(false);
    if (done) dismissModal(this.modal, () => this.store.closeMoveToScript());
  }

  protected cancel(): void {
    dismissModal(this.modal, () => this.store.closeMoveToScript());
  }
}
