import { api } from './client';
import type { PagedResult } from './client';

export interface BrandListItem {
  id: string;
  name: string;
  slug: string;
  logoMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  seriesCount: number;
  createdAt: string;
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
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  logoMediaAssetId: string | null;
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
