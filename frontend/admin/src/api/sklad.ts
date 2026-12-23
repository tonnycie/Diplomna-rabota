import { api } from './client';

/** Видовете движения, както ги пази книгата. */
export const VIDOVE_DVIZHENIYA = {
  porachka: 'Order',
  otkaz: 'Cancel',
  vrashtane: 'Return',
  korekciya: 'Adjustment',
  otpisvane: 'Writeoff',
} as const;

/**
 * Имената на български, на едно място.
 *
 * Същото правило като при състоянията на поръчката: сървърът пази английски
 * низове, защото те влизат в книгата и в отчетите, а екранът ги чете на
 * български.
 */
export const IMENA_NA_DVIZHENIYA: Record<string, string> = {
  [VIDOVE_DVIZHENIYA.porachka]: 'поръчка',
  [VIDOVE_DVIZHENIYA.otkaz]: 'отказ',
  [VIDOVE_DVIZHENIYA.vrashtane]: 'връщане',
  [VIDOVE_DVIZHENIYA.korekciya]: 'корекция',
  [VIDOVE_DVIZHENIYA.otpisvane]: 'отписване',
};

export interface StockRow {
  productVariantId: string;
  productId: string;
  productName: string;
  productSlug: string;
  variantLabel: string | null;
  sku: string | null;
  stock: number;
  lowStockThreshold: number | null;
  isActive: boolean;

  /** Под прага си е. */
  podPraga: boolean;

  izcherpan: boolean;

  /** Колко дълбоко е под прага — сървърът го смята, за да подрежда еднакво. */
  speshnost: number;
}

export interface StockPage {
  items: StockRow[];
  total: number;
  page: number;
  pageSize: number;
}

export interface StockMovementRow {
  id: string;
  kind: string;

  /** Промяната СЪС ЗНАК, както е в книгата. */
  quantity: number;

  stockAfter: number;
  reason: string | null;
  orderId: string | null;
  orderNumber: string | null;
  userEmail: string | null;
  createdAt: string;
}

export interface LowStockRow {
  productName: string;
  variantLabel: string | null;
  sku: string | null;
  nalichnost: number;
  prag: number | null;
}

export interface StockFilters {
  q?: string;
  lowStock?: boolean;
  outOfStock?: boolean;
  page?: number;
  pageSize?: number;
}

export function vzemiSklada(filtri: StockFilters): Promise<StockPage> {
  const parametri = new URLSearchParams();

  if (filtri.q) parametri.set('q', filtri.q);
  if (filtri.lowStock) parametri.set('lowStock', 'true');
  if (filtri.outOfStock) parametri.set('outOfStock', 'true');

  parametri.set('page', String(filtri.page ?? 1));
  parametri.set('pageSize', String(filtri.pageSize ?? 50));

  return api.get<StockPage>(`/api/stock?${parametri.toString()}`);
}

export function vzemiDvizheniya(variant: string): Promise<StockMovementRow[]> {
  return api.get<StockMovementRow[]>(`/api/stock/${variant}/movements`);
}

/** Подава се ЖЕЛАНАТА наличност, не промяната (Р144). */
export function korigiray(variant: string, newStock: number, reason: string) {
  return api.post<StockRow>(`/api/stock/${variant}/adjust`, { newStock, reason });
}

export function otpishi(variant: string, quantity: number, reason: string) {
  return api.post<StockRow>(`/api/stock/${variant}/write-off`, { quantity, reason });
}

export function vzemiPodPraga(): Promise<LowStockRow[]> {
  return api.get<LowStockRow[]>('/api/stock/low');
}
