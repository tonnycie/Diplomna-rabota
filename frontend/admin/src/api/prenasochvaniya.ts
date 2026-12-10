import { api } from './client';
import type { PagedResult } from './client';

export interface Prenasochvane {
  id: string;
  fromPath: string;
  toPath: string;
  statusCode: number;
  reason: string;

  /** Ръчно въведен ред. Автоматичните се връщат при следваща смяна на slug. */
  manual: boolean;

  createdAt: string;
}

export interface PrenasochvaneNovo {
  fromPath: string;
  toPath: string;
  statusCode: number | null;
}

export interface PrenasochvaniyaFiltri {
  search: string;

  /** Празно значи всички; „true“ само ръчните, „false“ само автоматичните. */
  manual: string;

  page: number;
  pageSize: number;
}

/**
 * Защо е записан редът. Причините идват от `UrlRedirect` на сървъра —
 * преводът е за екрана, непозната причина се показва както е дошла.
 */
export const PRICHINI: Record<string, string> = {
  manual: 'ръчно',
  'category.slug_changed': 'смяна на адрес на категория',
  'brand.slug_changed': 'смяна на адрес на марка',
  'series.slug_changed': 'смяна на адрес на серия',
  'tag.slug_changed': 'смяна на адрес на таг',
  'product.slug_changed': 'смяна на адрес на продукт',
};

export function prichinaPaleno(reason: string): string {
  return PRICHINI[reason] ?? reason;
}

export function tarsiPrenasochvaniya(
  filtri: PrenasochvaniyaFiltri,
): Promise<PagedResult<Prenasochvane>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.manual) {
    zapitvane.set('manual', filtri.manual);
  }

  return api.get<PagedResult<Prenasochvane>>(`/api/redirects?${zapitvane}`);
}

export function sazdayPrenasochvane(telo: PrenasochvaneNovo): Promise<Prenasochvane> {
  return api.post<Prenasochvane>('/api/redirects', telo);
}

export function iztriyPrenasochvane(id: string): Promise<void> {
  return api.delete<void>(`/api/redirects/${id}`);
}
