import { UiNode } from '../ui-framework/ui-node.interface';
import { nodeRaw } from '../ui-framework/node-properties.util';
import { UiComponentProperties } from './component-properties';
import { UiComponentEasings, UiComponents } from './ui-component-types';

export interface UiValueTransition {
  durationMs: number;
  curve: string;
}

export const MAX_VALUE_TRANSITION_MS = 10000;

export const VALUE_EASED_CLASS = 'widget-value-eased';

const CURVES: { [easing: string]: string } = {
  [UiComponentEasings.Linear]: 'cubic-bezier(0, 0, 1, 1)',
  [UiComponentEasings.EaseIn]: 'cubic-bezier(0.42, 0, 1, 1)',
  [UiComponentEasings.EaseOut]: 'cubic-bezier(0, 0, 0.58, 1)',
  [UiComponentEasings.EaseInOut]: 'cubic-bezier(0.42, 0, 0.58, 1)',
};

const TRANSITIONED_TYPES: readonly string[] = [UiComponents.Transform, UiComponents.Modifier, UiComponents.Text];

export function valueTransitionOf(node: UiNode | null | undefined): UiValueTransition | null {
  if (node === null || node === undefined || TRANSITIONED_TYPES.indexOf(node.type) < 0) return null;
  const raw = nodeRaw(node, UiComponentProperties.Transition);
  if (raw === null || typeof raw !== 'object' || Array.isArray(raw)) return null;

  const duration = (raw as { duration?: unknown }).duration;
  if (typeof duration !== 'number' || !isFinite(duration) || duration <= 0) return null;

  const easing = (raw as { easing?: unknown }).easing;
  const curve = typeof easing === 'string' && Object.prototype.hasOwnProperty.call(CURVES, easing)
    ? CURVES[easing]
    : CURVES[UiComponentEasings.Linear];
  return { durationMs: Math.min(Math.max(1, Math.round(duration)), MAX_VALUE_TRANSITION_MS), curve };
}

export function transitionCss(transition: UiValueTransition | null, properties: readonly string[]): string | null {
  if (transition === null) return null;
  return properties.map(property => `${property} ${transition.durationMs}ms ${transition.curve}`).join(', ');
}

export function prefersReducedMotion(): boolean {
  return typeof window !== 'undefined' && typeof window.matchMedia === 'function'
    && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
}
