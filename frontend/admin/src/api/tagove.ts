import { api } from './client';
import type { PagedResult } from './client';

/**
 * Видовете таг. Стойностите са имената на `TagKind` на сървъра — низ, не
 * число, за да се чете и в базата, и в дневника.
 */
export const VIDOVE_TAG = {
  Occasion: 'повод',
  Recipient: 'получател',
  Profession: 'професия',
  Free: 'свободен',
} as const;

export type VidTag = keyof typeof VIDOVE_TAG;

export const VIDOVE_SPISAK = Object.keys(VIDOVE_TAG) as VidTag[];

export interface TagListItem {
  id: string;
  kind: string;
  name: string;
  slug: string;
  imageMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  createdAt: string;
}

export interface TagDetail {
  id: string;
  kind: string;
  name: string;
  slug: string;

  /** Публичният адрес, или null за свободните етикети: те нямат страница. */
  url: string | null;

  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  imageMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  createdAt: string;
  updatedAt: string | null;
}

export interface TagCreate {
  kind: string;
  name: string;
  slug: string | null;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  imageMediaAssetId: string | null;
  isActive: boolean;
}

export interface TagUpdate extends TagCreate {
  sortOrder: number | null;
}

export const PODREDBA_TAGOVE = {
  name: 'name',
  slug: 'slug',
  kind: 'kind',
  sortOrder: 'sortOrder',
  createdAt: 'createdAt',
} as const;

export interface TagFilters {
  search: string;
  kind: string;
  isActive: string;
  sort: string | null;
  desc: boolean;
  page: number;
  pageSize: number;
}

/**
 * Всички тагове, през всички страници — по същата причина като
 * `vzemiVsichkiMarki`: таванът е 200 на страница, а списъкът в лентата трябва
 * да е пълен. Без филтри по вид и активност (Р230).
 */
export async function vzemiVsichkiTagove(): Promise<TagListItem[]> {
  const parva = await tarsiTagove({
    search: '', kind: '', isActive: '', sort: 'name', desc: false, page: 1, pageSize: 200,
  });
  const vsichki = [...parva.items];

  for (let stranica = 2; stranica <= parva.pages; stranica += 1) {
    const sledvashta = await tarsiTagove({
      search: '', kind: '', isActive: '', sort: 'name', desc: false, page: stranica, pageSize: 200,
    });

    vsichki.push(...sledvashta.items);
  }

  return vsichki;
}

export function tarsiTagove(filtri: TagFilters): Promise<PagedResult<TagListItem>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.kind) {
    zapitvane.set('kind', filtri.kind);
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

  return api.get<PagedResult<TagListItem>>(`/api/tags?${zapitvane}`);
}

export function vzemiTag(id: string): Promise<TagDetail> {
  return api.get<TagDetail>(`/api/tags/${id}`);
}

export function sazdayTag(telo: TagCreate): Promise<TagDetail> {
  return api.post<TagDetail>('/api/tags', telo);
}

export function redaktirayTag(id: string, telo: TagUpdate): Promise<TagDetail> {
  return api.put<TagDetail>(`/api/tags/${id}`, telo);
}

export function iztriyTag(id: string): Promise<void> {
  return api.delete<void>(`/api/tags/${id}`);
}

/** Името на вида за човек. Непознат вид се показва както е дошъл. */
export function vidPaleno(kind: string): string {
  return kind in VIDOVE_TAG ? VIDOVE_TAG[kind as VidTag] : kind;
}
