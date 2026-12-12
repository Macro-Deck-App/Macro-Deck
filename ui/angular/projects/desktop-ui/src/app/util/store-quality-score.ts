import { AppStrings, StoreQualityClassification, StoreQualityScoreBody } from '@macro-deck/runtime';
import { LocalizationService } from '@shared';
import { formatStoreCount } from './store-rating-format';

export type StoreQualityTone = 'success' | 'info' | 'warning' | 'danger';

export interface StoreQualityScoreDisplay {
  readonly text: string;
  readonly label: string;
  readonly tone: StoreQualityTone;
  readonly summary: string;
  readonly explanation: string;
}

let nextDescriptionId = 0;

export function storeQualityDescriptionId(): string {
  nextDescriptionId++;
  return `store-quality-explanation-${nextDescriptionId}`;
}

const classifications: Record<StoreQualityClassification, { key: string; tone: StoreQualityTone }> = {
  Excellent: { key: AppStrings.Store.QualityScore.Classification.Excellent, tone: 'success' },
  Good: { key: AppStrings.Store.QualityScore.Classification.Good, tone: 'info' },
  Fair: { key: AppStrings.Store.QualityScore.Classification.Fair, tone: 'warning' },
  Poor: { key: AppStrings.Store.QualityScore.Classification.Poor, tone: 'danger' },
};

export function storeQualityScoreDisplay(score: StoreQualityScoreBody | undefined,
  localization: LocalizationService): StoreQualityScoreDisplay | null {
  const band = score ? classifications[score.classification] : undefined;
  if (!score || !band) {
    return null;
  }
  const text = formatStoreCount(score.score, localization.culture());
  const classification = localization.translateKey(band.key);
  return {
    text,
    label: localization.translateKey(AppStrings.Store.QualityScore.Badge, { score: text, classification }),
    tone: band.tone,
    summary: localization.translateKey(AppStrings.Store.QualityScore.Summary, { score: text, classification }),
    explanation: localization.translateKey(AppStrings.Store.QualityScore.Explanation),
  };
}
