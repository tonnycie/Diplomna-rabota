import { api } from './client';
import type { PagedResult } from './client';

/**
 * Ред от таблицата с марки. `depth` е за отстъпа на името (0 или 1 — марките
 * стигат до две нива); `productCount` брои уникалните продукти на марката И
 * подмарките ѝ, по двете връзки, без кошчето.
 */
export interface BrandListItem {
  id: string;
  parentId: string | null;
  name: string;
  slug: string;
  depth: number;
  shortDescription: string | null;
  logoMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  seriesCount: number;
  productCount: number;
  createdAt: string;
}

/** Ред „въпрос–отговор“ от ЧЗВ блока. Редът в списъка е редът на показване. */
export interface BrandFaqRow {
  question: string;
  answer: string;
}

export interface SeriesListItem {
  id: string;
  brandId: string;
  name: string;
  slug: string;
  imageMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  createdAt: string;
}

export interface BrandDetail {
  id: string;
  parentId: string | null;
  name: string;
  slug: string;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  logoMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  createdAt: string;
  updatedAt: string | null;
  series: SeriesListItem[];
  bottomDescription: string | null;
  faqTitle: string | null;
  bannerMediaAssetId: string | null;
  faqs: BrandFaqRow[];
}

export interface SeriesDetail {
  id: string;
  brandId: string;
  brandName: string;
  brandSlug: string;
  name: string;
  slug: string;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  imageMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  createdAt: string;
  updatedAt: string | null;
}

export interface BrandCreate {
  name: string;
  slug: string | null;

  /** Главната марка; null значи „главна“. До 2 нива — само марки без родител. */
  parentId: string | null;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  logoMediaAssetId: string | null;
  bannerMediaAssetId: string | null;
  bottomDescription: string | null;
  faqTitle: string | null;

  /** Целият списък наведнъж; празен списък трие всички. */
  faqs: BrandFaqRow[];
  isActive: boolean;
}

/** `sortOrder` празен значи „остави както е“ — иначе PUT без полето мести марката на първо място. */
export interface BrandUpdate extends BrandCreate {
  sortOrder: number | null;
}

export interface SeriesCreate {
  name: string;
  slug: string | null;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  imageMediaAssetId: string | null;
  isActive: boolean;
}

export interface SeriesUpdate extends SeriesCreate {
  sortOrder: number | null;
}

/**
 * Полетата, по които сървърът подрежда. Трябва да съвпадат с
 * `BrandSortFields`: непознато поле получава 400, а не тиха подредба по
 * подразбиране.
 */
export const PODREDBA_MARKI = {
  name: 'name',
  slug: 'slug',
  sortOrder: 'sortOrder',
  series: 'series',
  count: 'count',
  createdAt: 'createdAt',
} as const;

/**
 * Показва се там, където марките са падащ списък: филтърът, формата на
 * продукта и купоните. Празен списък без обяснение изглежда като магазин без
 * марки (Д14).
 */
export const MARKITE_NE_SE_ZAREDIHA = 'Марките не се заредиха. Опресни страницата.';

export interface BrandFilters {
  search: string;
  isActive: string;
  sort: string | null;
  desc: boolean;
  page: number;
  pageSize: number;
}

/**
 * Всички марки, през всички страници: таванът на сървъра е 200 на страница, а
 * лентата на продукта трябва да покаже пълния списък (Р230) — отметнат термин
 * извън списъка би изглеждал „свален“. Без филтъра `isActive`: продукт може
 * вече да носи скрита марка.
 */
export async function vzemiVsichkiMarki(): Promise<BrandListItem[]> {
  const parva = await tarsiMarki({
    search: '', isActive: '', sort: 'name', desc: false, page: 1, pageSize: 200,
  });
  const vsichki = [...parva.items];

  for (let stranica = 2; stranica <= parva.pages; stranica += 1) {
    const sledvashta = await tarsiMarki({
      search: '', isActive: '', sort: 'name', desc: false, page: stranica, pageSize: 200,
    });

    vsichki.push(...sledvashta.items);
  }

  return vsichki;
}

/**
 * Всички марки в реда на дървото (главните, подмарките под тях) — за
 * падащото „Главна марка“. Без подредба по колона: подразбирането на сървъра
 * е йерархичният ред, а той носи и depth за отстъпа.
 */
export async function vzemiMarkiZaIzbor(): Promise<BrandListItem[]> {
  const parva = await tarsiMarki({
    search: '', isActive: '', sort: null, desc: false, page: 1, pageSize: 200,
  });
  const vsichki = [...parva.items];

  for (let stranica = 2; stranica <= parva.pages; stranica += 1) {
    const sledvashta = await tarsiMarki({
      search: '', isActive: '', sort: null, desc: false, page: stranica, pageSize: 200,
    });

    vsichki.push(...sledvashta.items);
  }

  return vsichki;
}

export function tarsiMarki(filtri: BrandFilters): Promise<PagedResult<BrandListItem>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.isActive) {
    zapitvane.set('isActive', filtri.isActive);
  }

  if (filtri.sort) {
    zapitvane.set('sort', filtri.sort);

    if (filtri.desc) {
      zapitvane.set('desc', 'true');
    }
  }

  return api.get<PagedResult<BrandListItem>>(`/api/brands?${zapitvane}`);
}

/** Трите масови действия — низовете са ключовете на сървъра. */
export type MarkiMasovoDeystvie = 'iztriy' | 'skriy' | 'pokazhi';

/** Пропуснат ред от масово действие, с причината на български. */
export interface BrandBulkSkipped {
  id: string;
  name: string;
  reason: string;
}

export interface BrandBulkResult {
  succeeded: number;
  skipped: BrandBulkSkipped[];
}

/**
 * Масово действие върху избраните редове. Винаги 200 с отчет: частичният
 * успех (ред с подмарки, серии или продукти при изтриване) е очакваният изход.
 */
export function masovoMarki(
  action: MarkiMasovoDeystvie,
  ids: string[],
): Promise<BrandBulkResult> {
  return api.post<BrandBulkResult>('/api/brands/bulk', { action, ids });
}

/** „1 марка“, иначе „N марки“ — броячът над таблицата. */
export function broyMarki(broy: number): string {
  return broy === 1 ? '1 марка' : `${broy} марки`;
}

export function vzemiMarka(id: string): Promise<BrandDetail> {
  return api.get<BrandDetail>(`/api/brands/${id}`);
}

export function sazdayMarka(telo: BrandCreate): Promise<BrandDetail> {
  return api.post<BrandDetail>('/api/brands', telo);
}

export function redaktirayMarka(id: string, telo: BrandUpdate): Promise<BrandDetail> {
  return api.put<BrandDetail>(`/api/brands/${id}`, telo);
}

export function iztriyMarka(id: string): Promise<void> {
  return api.delete<void>(`/api/brands/${id}`);
}

export function vzemiSeriite(markaId: string): Promise<SeriesListItem[]> {
  return api.get<SeriesListItem[]>(`/api/brands/${markaId}/series`);
}

export function sazdaySeriya(markaId: string, telo: SeriesCreate): Promise<SeriesDetail> {
  return api.post<SeriesDetail>(`/api/brands/${markaId}/series`, telo);
}

export function vzemiSeriya(id: string): Promise<SeriesDetail> {
  return api.get<SeriesDetail>(`/api/series/${id}`);
}

export function redaktiraySeriya(id: string, telo: SeriesUpdate): Promise<SeriesDetail> {
  return api.put<SeriesDetail>(`/api/series/${id}`, telo);
}

export function iztriySeriya(id: string): Promise<void> {
  return api.delete<void>(`/api/series/${id}`);
}
