import { api } from './client';

/** Видовете движения, както ги пази книгата. */
export const VIDOVE_DVIZHENIYA = {
  porachka: 'Order',
  otkaz: 'Cancel',
  vrashtane: 'Return',
  korekciya: 'Adjustment',
  otpisvane: 'Writeoff',
  nachalna: 'Initial',
  poluchena: 'Receipt',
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
  [VIDOVE_DVIZHENIYA.nachalna]: 'начална наличност',
  [VIDOVE_DVIZHENIYA.poluchena]: 'получена стока',
};

/** „−3“ и „+10“: с истински минус, не с тире. */
export function sasZnak(quantity: number): string {
  return quantity > 0 ? `+${quantity}` : `−${Math.abs(quantity)}`;
}

export interface StockRow {
  productVariantId: string;
  productId: string;
  productName: string;
  productSlug: string;
  variantLabel: string | null;
  sku: string | null;

  /** За продажба. 0, когато бройките не се следят. */
  stock: number;
  lowStockThreshold: number | null;
  isActive: boolean;

  /** Под прага си е. */
  podPraga: boolean;

  izcherpan: boolean;

  /** Колко дълбоко е под прага — сървърът го смята, за да подрежда еднакво. */
  speshnost: number;

  /** Запазени в поръчки, които още не са изпратени. `null` без следене (Р205). */
  reserved: number | null;

  /** За продажба плюс запазените. `null` без следене. */
  onShelf: number | null;

  trackStock: boolean;
  stockStatus: string;

  /** Доставната цена за брой без ДДС (Р327); `null` — няма. „Склад“ е с политика `Orders`. */
  costPrice: number | null;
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

  /** Само при получена стока (Р209). За брой, в евро, без ДДС. */
  unitCost: number | null;
  supplierName: string | null;
}

export interface Supplier {
  id: string;
  name: string;
}

export interface StockReceipt {
  quantity: number;
  unitCost: number | null;
  supplierId: string | null;
  newSupplierName: string | null;
  note: string | null;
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

  /** Само вариантите без доставна цена — за попълването в таблицата. */
  withoutCost?: boolean;
  page?: number;
  pageSize?: number;
}

export function vzemiSklada(filtri: StockFilters): Promise<StockPage> {
  const parametri = new URLSearchParams();

  if (filtri.q) parametri.set('q', filtri.q);
  if (filtri.lowStock) parametri.set('lowStock', 'true');
  if (filtri.outOfStock) parametri.set('outOfStock', 'true');
  if (filtri.withoutCost) parametri.set('withoutCost', 'true');

  parametri.set('page', String(filtri.page ?? 1));
  parametri.set('pageSize', String(filtri.pageSize ?? 50));

  return api.get<StockPage>(`/api/stock?${parametri.toString()}`);
}

/** Доставната цена на варианта (Р327) — политика `Orders`. */
export interface StockCost {
  productVariantId: string;
  costPrice: number | null;
}

export function vzemiDostavnaCena(variant: string): Promise<StockCost> {
  return api.get<StockCost>(`/api/stock/${variant}/cost`);
}

/** Празното (`null`) я чисти. Записва веднага, без „Обновяване“ — като „Получена стока“. */
export function zapishiDostavnaCena(variant: string, costPrice: number | null): Promise<StockCost> {
  return api.put<StockCost>(`/api/stock/${variant}/cost`, { costPrice });
}

/** Подсказката до доставната цена и до платеното на куриера. */
export const PODSKAZKA_BEZ_DDS =
  'Без ДДС. Ако фирмата не е регистрирана по ДДС, пиши цената с ДДС: толкова ти струва.';

/**
 * Доставната цена от полето: празното е `null`, нечетимото — `undefined`; над 0 и до
 * 1 000 000, с до две цифри — както на сървъра.
 */
export function dostavnaCenaOtPole(tekst: string): number | null | undefined {
  const izchisteno = tekst.replace(/\s/g, '').replace('€', '');

  if (izchisteno === '') {
    return null;
  }

  if (!/^\d{1,7}([.,]\d{1,2})?$/.test(izchisteno)) {
    return undefined;
  }

  const cena = Number(izchisteno.replace(',', '.'));

  return cena > 0 && cena <= 1_000_000 ? cena : undefined;
}

export const TEKST_DOSTAVNA_CENA = 'Доставната цена е над 0 и до 1 000 000 €, с до две цифри след запетаята.';

export function vzemiDvizheniya(variant: string): Promise<StockMovementRow[]> {
  return api.get<StockMovementRow[]>(`/api/stock/${variant}/movements`);
}

/**
 * Подава се ПРЕБРОЕНОТО на рафта, не промяната и не числото за продажба (Р205).
 * `seenOnShelf` е рафтът, който е стоял на екрана: ако вече е друг, сървърът отказва.
 */
export function korigiray(
  variant: string,
  newStock: number,
  reason: string,
  seenOnShelf: number | null,
) {
  return api.post<StockRow>(`/api/stock/${variant}/adjust`, { newStock, reason, seenOnShelf });
}

/** Получена стока: бройките се добавят (Р209). */
export function poluchi(variant: string, dostavka: StockReceipt) {
  return api.post<StockRow>(`/api/stock/${variant}/receive`, dostavka);
}

export function vzemiDostavchicite(): Promise<Supplier[]> {
  return api.get<Supplier[]>('/api/suppliers');
}

export function otpishi(variant: string, quantity: number, reason: string) {
  return api.post<StockRow>(`/api/stock/${variant}/write-off`, { quantity, reason });
}

export function vzemiPodPraga(): Promise<LowStockRow[]> {
  return api.get<LowStockRow[]>('/api/stock/low');
}
