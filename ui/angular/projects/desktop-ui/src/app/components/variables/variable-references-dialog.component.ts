import { ChangeDetectionStrategy, Component, OnInit, computed, inject, input, output, signal } from '@angular/core';
import {
  AppStrings, type Variable, type VariableUsage, type VariableUsageKind, type WidgetType,
} from '@macro-deck/runtime';
import { ErrorBannerComponent, LocalizationService, ModalComponent, VariableService, WidgetRegistryService } from '@shared';
import { EmptyStateComponent } from '../feedback/empty-state/empty-state.component';
import { LoadingStateComponent } from '../feedback/loading-state/loading-state.component';
import { VariableGroupHeaderComponent } from './variable-group-header.component';
import { VariableReferenceNavigator } from './variable-reference-navigator.service';
import { VariableRowComponent } from './variable-row.component';

interface ReferenceRow {
  key: string;
  primary: string;
  secondary: string | null;
  reference: VariableUsage;
  canOpen: boolean;
}

interface ReferenceGroup {
  kind: VariableUsageKind;
  heading: string;
  rows: ReferenceRow[];
}

const GROUP_ORDER: readonly VariableUsageKind[] =
  ['widget', 'folder', 'profile', 'automation', 'script', 'variable', 'appearance'];

@Component({
  selector: 'shared-variable-references-dialog',
  standalone: true,
  imports: [
    EmptyStateComponent,
    ErrorBannerComponent,
    LoadingStateComponent,
    ModalComponent,
    VariableGroupHeaderComponent,
    VariableRowComponent,
  ],
  changeDetection: ChangeDetectionStrategy.OnPush,
  templateUrl: './variable-references-dialog.component.html',
  styleUrls: ['./variable-references-dialog.component.scss'],
})
export class VariableReferencesDialogComponent implements OnInit {
  private readonly variables = inject(VariableService);
  private readonly localization = inject(LocalizationService);
  private readonly widgetTypes = inject(WidgetRegistryService);
  private readonly navigator = inject(VariableReferenceNavigator);

  readonly variable = input.required<Variable>();
  readonly closed = output<void>();
  readonly opening = output<void>();

  protected readonly state = signal<'loading' | 'failed' | 'ready'>('loading');
  private readonly references = signal<VariableUsage[]>([]);

  protected readonly heading = computed(() =>
    this.localization.translateKey(AppStrings.Variables.References.Title, { name: 'vars.' + this.variable().name }));

  protected readonly groups = computed<ReferenceGroup[]>(() => {
    const references = this.references();
    return GROUP_ORDER
      .map(kind => ({
        kind,
        heading: this.groupHeading(kind),
        rows: references
          .filter(reference => reference.kind === kind)
          .map((reference, index) => this.toRow(reference, index)),
      }))
      .filter(group => group.rows.length > 0);
  });

  protected readonly emptyLabel = computed(() => this.localization.translateKey(AppStrings.Variables.References.Empty));
  protected readonly notUsedLabel = computed(() => this.localization.translateKey(AppStrings.Variables.Manager.NotUsed));
  protected readonly failedLabel = computed(() =>
    this.localization.translateKey(AppStrings.Variables.References.LoadFailed));
  protected readonly loadingLabel = computed(() => this.localization.translateKey('macrodeck:Common.Loading'));
  protected readonly openLabel = computed(() =>
    this.localization.translateKey(AppStrings.Variables.References.OpenAction));

  async ngOnInit(): Promise<void> {
    try {
      const references = await this.variables.references(this.variable().id);
      if (references === null) {
        this.state.set('failed');
        return;
      }
      this.references.set(references);
      this.state.set('ready');
    } catch {
      this.state.set('failed');
    }
  }

  protected async open(row: ReferenceRow): Promise<void> {
    this.opening.emit();
    await this.navigator.open(row.reference);
  }

  private groupHeading(kind: VariableUsageKind): string {
    switch (kind) {
      case 'widget':
        return this.localization.translateKey(AppStrings.Variables.References.WidgetsHeading);
      case 'folder':
        return this.localization.translateKey(AppStrings.Variables.References.FoldersHeading);
      case 'profile':
        return this.localization.translateKey(AppStrings.Variables.References.ProfilesHeading);
      case 'automation':
        return this.localization.translateKey(AppStrings.Nav.Automations);
      case 'script':
        return this.localization.translateKey(AppStrings.Nav.Scripts);
      case 'variable':
        return this.localization.translateKey(AppStrings.Variables.References.TemplateVariablesHeading);
      case 'appearance':
        return this.localization.translateKey(AppStrings.Settings.Appearance.AccentHeading);
    }
  }

  private toRow(reference: VariableUsage, index: number): ReferenceRow {
    return {
      key: `${reference.kind}:${reference.id ?? index}`,
      primary: this.primaryText(reference),
      secondary: this.secondaryText(reference),
      reference,
      canOpen: this.navigator.canOpen(reference),
    };
  }

  private primaryText(reference: VariableUsage): string {
    if (reference.kind === 'appearance') {
      return this.localization.translateKey(AppStrings.Settings.Appearance.AccentLabel);
    }
    if (reference.kind !== 'widget') {
      return reference.name ?? '';
    }

    const type = this.widgetTypes.getWidgetTypeName((reference.widgetType ?? '') as WidgetType);
    return reference.name
      ? this.localization.translateKey(AppStrings.Variables.References.WidgetLabel, { type, label: reference.name })
      : type;
  }

  private secondaryText(reference: VariableUsage): string | null {
    switch (reference.kind) {
      case 'widget':
        return this.localization.translateKey(AppStrings.Variables.References.WidgetPlace, {
          profile: reference.profileName ?? '',
          folder: reference.folderName ?? '',
          column: (reference.column ?? 0) + 1,
          row: (reference.row ?? 0) + 1,
        });
      case 'folder':
        return reference.profileName ?? null;
      default:
        return null;
    }
  }
}
