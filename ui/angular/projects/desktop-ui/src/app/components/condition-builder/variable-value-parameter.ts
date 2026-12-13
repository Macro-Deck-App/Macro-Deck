import { isVariableReference, soleVariableToken } from '@macro-deck/runtime';
import type { ActionBlockParameter, LocalizedText, ParameterValue, Variable } from '@macro-deck/runtime';

export type VariableValueParameter = Omit<ActionBlockParameter, 'value'>;
export type VariableValueLabelResolver = (label: LocalizedText | undefined) => string;

export const VARIABLE_VALUE_PARAMETER_NAME = 'value';

export function variableValueParameter(
  variable: Variable | undefined,
  resolveLabel: VariableValueLabelResolver,
): VariableValueParameter | undefined {
  if (!variable) return undefined;

  const options = variable.valueOptions ?? [];
  if (options.length > 0) {
    return {
      name: VARIABLE_VALUE_PARAMETER_NAME,
      type: 'choice',
      label: '',
      searchable: true,
      options: options.map(o => ({ value: o.value, label: resolveLabel(o.label) || o.value })),
    };
  }

  if (variable.hasDynamicValueOptions) {
    return {
      name: VARIABLE_VALUE_PARAMETER_NAME,
      type: 'autocomplete',
      label: '',
      dynamicOptions: true,
    };
  }

  return undefined;
}

export function referencedVariableName(value: ParameterValue | undefined): string | null {
  if (isVariableReference(value)) return value.$var;
  if (typeof value !== 'string') return null;
  const token = soleVariableToken(value);
  return token?.kind === 'variable' ? token.name : null;
}

export class VariableValueParameterCache {
  private readonly entries = new WeakMap<Variable, { stamp: string; parameter: VariableValueParameter | undefined }>();

  get(
    variable: Variable | undefined,
    stamp: string,
    resolveLabel: VariableValueLabelResolver,
  ): VariableValueParameter | undefined {
    if (!variable) return undefined;
    const cached = this.entries.get(variable);
    if (cached && cached.stamp === stamp) return cached.parameter;
    const parameter = variableValueParameter(variable, resolveLabel);
    this.entries.set(variable, { stamp, parameter });
    return parameter;
  }
}
