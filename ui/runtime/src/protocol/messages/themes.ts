import type { LocalizedText } from '../../localization/localized-text';
import type { ResultResponse } from './common';

export type ThemeVariantMode = 'dark' | 'light';

export interface ThemeColorValue {
  color: string;
  opacity: number;
}

export interface ThemeShadowLayerValue {
  x: number;
  y: number;
  blur: number;
  spread: number;
  color: ThemeColorValue;
}

export type ThemeImageFit = 'cover' | 'contain' | 'tile';

export interface ThemeImageValue {
  file: string;
  fit: ThemeImageFit;
  opacity: number;
}

export interface ThemeVariantValues {
  colors: Record<string, ThemeColorValue | undefined>;
  elevation: Record<string, ThemeShadowLayerValue[] | undefined>;
  images?: Record<string, ThemeImageValue | undefined>;
}

export interface HostTheme {
  schemaVersion: number;
  id: string;
  name: string;
  author: string;
  version?: string;
  description?: string;
  modes: ThemeVariantMode[];
  layout: Record<string, string | undefined>;
  typography: { fontFamilies: string[] };
  accent: Record<string, ThemeColorValue | undefined>;
  metrics: Record<string, number | undefined>;
  icons?: Record<string, string | undefined>;
  variants: Partial<Record<ThemeVariantMode, ThemeVariantValues>>;
}

export interface ThemeInfo {
  id: string;
  name: string;
  author: string;
  version: string;
  description: LocalizedText;
  preview?: string | null;
  previewColors: Partial<Record<ThemeVariantMode, Record<string, ThemeColorValue | undefined>>>;
  builtIn: boolean;
  // Set for a theme the Store installed. Absent from an older host.
  storePackageId?: string | null;
}

export interface GetThemesResponse {
  themes: ThemeInfo[];
}

export interface ImportThemeResponse extends ResultResponse {
  theme?: ThemeInfo | null;
  ignoredValues: string[];
  replaced: boolean;
}

export type ThemeAssetKind = 'icon' | 'image';

export interface UploadThemeAssetResponse extends ResultResponse {
  file?: string | null;
}

export type ThemesChangedEvent = Record<string, never>;

export type ThemeColorInput = string | { color: string; opacity?: number };

export interface ThemeShadowLayerInput {
  x?: number;
  y?: number;
  blur?: number;
  spread?: number;
  color: ThemeColorInput;
}

export interface ThemeImageInput {
  file: string;
  fit?: ThemeImageFit;
  opacity?: number;
}

export interface ThemeVariantInput {
  colors?: Record<string, ThemeColorInput>;
  elevation?: Record<string, ThemeShadowLayerInput[]>;
  images?: Record<string, ThemeImageInput>;
}

export interface ThemeDocument {
  schemaVersion: number;
  id: string;
  name: string;
  author?: string;
  version?: string;
  description?: string;
  preview?: string;
  extends?: string;
  modes?: ThemeVariantMode[];
  layout?: Record<string, string>;
  typography?: { fontFamilies: string[] };
  accent?: Record<string, ThemeColorInput>;
  metrics?: Record<string, number>;
  icons?: Record<string, string>;
  variants?: Partial<Record<ThemeVariantMode, ThemeVariantInput>>;
}

export interface GetThemeResponse {
  builtIn: boolean;
  storePackageId?: string | null;
  document: ThemeDocument;
  ignoredValues: string[];
  theme: HostTheme;
  fontFamily: string;
}

export interface PreviewThemeResponse extends ResultResponse {
  theme?: HostTheme | null;
  fontFamily: string;
  ignoredValues: string[];
}

export interface GetThemeTokensResponse {
  colors: string[];
  accent: string[];
  elevations: string[];
  metrics: Record<string, { minimum: number; maximum: number; wholeNumber: boolean }>;
  layout: Record<string, string[]>;
  derivedColors: Record<string, string>;
  icons: string[];
  imageSlots: string[];
  imageFits: ThemeImageFit[];
}

export type DeleteThemeResponse = ResultResponse;
