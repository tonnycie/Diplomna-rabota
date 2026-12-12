import { api } from './client';

/**
 * Видовете страница. Стойностите са имената на `SeoPageKind` на сървъра;
 * преводът е само за екрана.
 */
export const VIDOVE_STRANICA = {
  Home: 'начална',
  Category: 'категория',
  Product: 'продукт',
  Brand: 'марка',
  Series: 'серия',
  Tag: 'таг',
  Article: 'статия',
} as const;

export type VidStranica = keyof typeof VIDOVE_STRANICA;

/** Името на вида за човек. Непознат вид се показва както е дошъл. */
export function vidStranicaPaleno(kind: string): string {
  return kind in VIDOVE_STRANICA ? VIDOVE_STRANICA[kind as VidStranica] : kind;
}

export interface SeoTemplateItem {
  kind: string;
  title: string;
  description: string;

  /** Позволените променливи за този вид. Идват от сървъра, не от списък тук. */
  variables: string[];

  titleDefault: string;
  descriptionDefault: string;
}

export interface SeoSiteInfo {
  name: string;
  alternateName: string | null;
  tagline: string | null;
  canonicalOrigin: string | null;
}

export interface SeoOrganizationInfo {
  legalName: string | null;
  vatId: string | null;
  logoMediaAssetId: string | null;
  email: string | null;
  phone: string | null;
  streetAddress: string | null;
  city: string | null;
  postalCode: string | null;
  country: string | null;
  sameAs: string[];
}

export interface SeoSettings {
  templates: SeoTemplateItem[];
  site: SeoSiteInfo;
  organization: SeoOrganizationInfo;
  robotsTxt: string;
  robotsDefault: string;
  indexDrafts: boolean;
  indexFiltered: boolean;
}

export interface SeoTemplateInput {
  kind: string;
  title: string;
  description: string;
}

export interface SeoSettingsRequest {
  templates: SeoTemplateInput[];
  alternateName: string | null;
  canonicalOrigin: string | null;
  legalName: string | null;
  vatId: string | null;
  logoMediaAssetId: string | null;
  city: string | null;
  postalCode: string | null;
  country: string | null;
  sameAs: string[];
  robotsTxt: string | null;
  indexDrafts: boolean;
  indexFiltered: boolean;

  /** Отметката за „Disallow: /“. Без нея сървърът отказва записа. */
  confirmRobotsBlocksAll: boolean;
}

export interface SeoPreview {
  kind: string;
  id: string | null;
  name: string;
  path: string;
  title: string;
  description: string;
  titleFromTemplate: boolean;
  descriptionFromTemplate: boolean;
}

/**
 * Дължините, над които Google обикновено пренаписва (Р58). Казват се с
 * брояч и предупреждение, не се налагат: твърд лимит би изхвърлил работа.
 */
export const TAVAN_ZAGLAVIE = 60;
export const TAVAN_OPISANIE = 160;

/**
 * Същата проверка като на сървъра: ред „Disallow: /“ без нищо след чертата
 * изключва целия магазин. Повтаря се тук, за да се появи предупреждението,
 * докато човекът пише — отказът от сървъра идва след записа.
 */
export function zabranyavaVsichko(robots: string): boolean {
  return robots
    .split('\n')
    .map((red) => red.trim())
    .some((red) => red.toLowerCase() === 'disallow: /');
}

export function vzemiSeoNastroyki(): Promise<SeoSettings> {
  return api.get<SeoSettings>('/api/seo/settings');
}

export function zapishiSeoNastroyki(telo: SeoSettingsRequest): Promise<SeoSettings> {
  return api.put<SeoSettings>('/api/seo/settings', telo);
}

export function vzemiPregled(kind: string, id?: string | null): Promise<SeoPreview> {
  const zapitvane = new URLSearchParams({ kind });

  if (id) {
    zapitvane.set('id', id);
  }

  return api.get<SeoPreview>(`/api/seo/preview?${zapitvane}`);
}
