import { ActionBlockParameter, ComparisonOperator, EventDefinition, isEventFilterParameter } from '@macro-deck/runtime';
import type { Variable } from '@macro-deck/runtime';

const ORDERING_OPERATORS: ReadonlyArray<ComparisonOperator> = ['>', '<', '>=', '<='];
const UNIVERSAL_OPERATORS: ReadonlyArray<ComparisonOperator> =
  ['==', '!=', 'isEmpty', 'isNotEmpty', 'isAvailable', 'isNotAvailable'];
const TEXT_OPERATORS: ReadonlyArray<ComparisonOperator> = ['contains', 'startsWith'];
const TEXT_OPERATOR_TYPES: ReadonlySet<ActionBlockParameter['type']> = new Set(['string', 'autocomplete']);

export const VARIABLES_OPTIONS_SOURCE_ID = 'macrodeck.variables';
export const EVENT_VARIABLES_OPTIONS_SOURCE_ID = 'macrodeck.event-variables';
export const USER_VARIABLES_OPTIONS_SOURCE_ID = 'macrodeck.user-variables';

const VARIABLE_PICKER_SOURCE_IDS: ReadonlySet<string> =
  new Set([VARIABLES_OPTIONS_SOURCE_ID, EVENT_VARIABLES_OPTIONS_SOURCE_ID]);

export const BOOLEAN_VALUE_OPTIONS: { label: string; value: string }[] = [
  { label: 'true', value: 'true' },
  { label: 'false', value: 'false' },
];

export function refineEventConfigurationParameters(
  definition: EventDefinition | undefined,
  parameters: ActionBlockParameter[],
  variables: Variable[],
): ActionBlockParameter[] {
  if (!definition) return parameters;

  const picker = parameters.find(p => !!p.optionsSourceId && VARIABLE_PICKER_SOURCE_IDS.has(p.optionsSourceId));
  const watchedName = typeof picker?.value === 'string' ? picker.value : '';
  if (!watchedName) return parameters;

  const watched = variables.find(v => v.name === watchedName && v.origin !== 'event');
  if (!watched || watched.type === 'text' || watched.type === 'color') return parameters;

  const payloadNames = new Set(definition.payloadParameters.map(p => p.name));

  return parameters.map(param => {
    if (param === picker || !payloadNames.has(param.name) || param.type !== 'string') {
      return param;
    }

    return watched.type === 'boolean'
      ? { ...param, type: 'choice' as const, options: BOOLEAN_VALUE_OPTIONS }
      : { ...param, type: 'number' as const };
  });
}

export function supportsFilterOperator(
  definition: EventDefinition | undefined,
  param: ActionBlockParameter,
): boolean {
  if (!definition || definition.deliveryKind === 'scheduled') return false;
  return isEventFilterParameter(definition, param.name);
}

export function filterOperatorsFor(
  definition: EventDefinition | undefined,
  param: ActionBlockParameter,
): ReadonlyArray<ComparisonOperator> {
  if (!supportsFilterOperator(definition, param)) return [];
  if (param.type === 'number') return [...UNIVERSAL_OPERATORS, ...ORDERING_OPERATORS];
  if (offersTextOperators(param)) return [...UNIVERSAL_OPERATORS, ...TEXT_OPERATORS];
  return UNIVERSAL_OPERATORS;
}

function offersTextOperators(param: ActionBlockParameter): boolean {
  if (param.textFilterOperators === false) return false;
  if (TEXT_OPERATOR_TYPES.has(param.type)) return true;
  return param.type === 'dynamic-choice' && param.textFilterOperators === true;
}

export function isTextFilterOperator(op: ComparisonOperator | undefined): boolean {
  return op !== undefined && TEXT_OPERATORS.includes(op);
}
