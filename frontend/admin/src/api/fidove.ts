/** Динамичните фидове (задача „Експорт/импорт“, Етап 3). */

import { api } from './client';

export interface FidFiltri {
  categoryIds?: string[] | null;
  kinds?: string[] | null;
  includeOutOfStock?: boolean;
}

export interface Fid {
  id: string;
  kind: string;
  name: string;
  format: string;
  url: string;
  intervalMinutes: number;
  recommendedIntervalMinutes: number;
  intervalWarning: string | null;
  columns: string[];
  filters: FidFiltri;
  isActive: boolean;
  lastGeneratedAt: string | null;
  lastProductCount: number;
  lastSkippedCount: number;
  lastError: string | null;
  lastFetchAt: string | null;
  createdAt: string;
}

export interface FidZaZapis {
  kind: string;
  name: string;
  format: string;
  intervalMinutes: number;
  columns?: string[];
  filters?: FidFiltri;
  isActive: boolean;
}

export interface FidGeneriran {
  products: number;
  skipped: number;
  durationMs: number;
}

export const VIDOVE_FIDOVE = [
  { kod: 'Google', etiket: 'Google Merchant / Ads' },
  { kod: 'Meta', etiket: 'Meta (Facebook/Instagram)' },
  { kod: 'TikTok', etiket: 'TikTok' },
  { kod: 'GenericXml', etiket: 'Общ XML' },
] as const;

export function imeNaVidFid(kod: string): string {
  return VIDOVE_FIDOVE.find((edin) => edin.kod === kod)?.etiket ?? kod;
}

export const FORMATI_FIDOVE = [
  { kod: 'Xml', etiket: 'XML (RSS с g:)' },
  { kod: 'Tsv', etiket: 'TSV' },
] as const;

/** Богатият избор от решение 3. */
export const INTERVALI = [
  { minuti: 30, etiket: '30 минути' },
  { minuti: 60, etiket: '1 час' },
  { minuti: 180, etiket: '3 часа' },
  { minuti: 360, etiket: '6 часа' },
  { minuti: 720, etiket: '12 часа' },
  { minuti: 1440, etiket: '24 часа' },
  { minuti: 10080, etiket: 'Седмично' },
] as const;

export function imeNaInterval(minuti: number): string {
  return INTERVALI.find((edin) => edin.minuti === minuti)?.etiket ?? `${minuti} мин`;
}

/** Незадължителните полета на фида, с имена за чекбоксовете. */
export const POLJA_NA_FIDA = [
  { kod: 'sale_price', etiket: 'Промоционална цена' },
  { kod: 'brand', etiket: 'Марка' },
  { kod: 'gtin', etiket: 'GTIN' },
  { kod: 'mpn', etiket: 'MPN' },
  { kod: 'product_type', etiket: 'Категориен път' },
  { kod: 'additional_image_link', etiket: 'Допълнителни снимки' },
  { kod: 'shipping_weight', etiket: 'Тегло за доставка' },
] as const;

export function vzemiFidove(): Promise<Fid[]> {
  return api.get<Fid[]>('/api/feeds');
}

export function sazdayFid(telo: FidZaZapis): Promise<Fid> {
  return api.post<Fid>('/api/feeds', telo);
}

export function redaktirayFid(id: string, telo: FidZaZapis): Promise<Fid> {
  return api.put<Fid>(`/api/feeds/${id}`, telo);
}

export function iztriyFid(id: string): Promise<void> {
  return api.delete<void>(`/api/feeds/${id}`);
}

export function novKlyuch(id: string): Promise<Fid> {
  return api.post<Fid>(`/api/feeds/${id}/rotate-token`);
}

export function generirayFid(id: string): Promise<FidGeneriran> {
  return api.post<FidGeneriran>(`/api/feeds/${id}/generate`);
}
