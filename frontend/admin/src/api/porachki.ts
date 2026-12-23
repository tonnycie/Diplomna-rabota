import { api } from './client';

/** Състоянието на СТОКАТА — докъде е стигнала поръчката. */
export const SASTOYANIYA = {
  nova: 'New',
  prieta: 'Accepted',
  izpratena: 'Shipped',
  dostavena: 'Delivered',
  otkazana: 'Cancelled',
  vrasteno: 'Returned',
} as const;

/** Състоянието на ПАРИТЕ — отделно поле (Р129). */
export const PLASHTANIYA = {
  chaka: 'Pending',
  plateno: 'Paid',
  priPoluchavane: 'OnDelivery',
  otkazano: 'Declined',
  vrasteno: 'Refunded',
} as const;

/**
 * Имената на български, на едно място.
 *
 * Сървърът пази английски низове (`New`, `Accepted`), защото те влизат в
 * дневника и в отчетите; екранът ги показва на български. Речникът живее тук,
 * а не в компонента, за да казват списъкът и детайлът едно и също.
 */
export const IMENA_NA_SASTOYANIYA: Record<string, string> = {
  [SASTOYANIYA.nova]: 'Нова',
  [SASTOYANIYA.prieta]: 'Приета',
  [SASTOYANIYA.izpratena]: 'Изпратена',
  [SASTOYANIYA.dostavena]: 'Доставена',
  [SASTOYANIYA.otkazana]: 'Отказана',
  [SASTOYANIYA.vrasteno]: 'Върната',
};

export const IMENA_NA_PLASHTANIYA: Record<string, string> = {
  [PLASHTANIYA.chaka]: 'Чака плащане',
  [PLASHTANIYA.plateno]: 'Платена',
  [PLASHTANIYA.priPoluchavane]: 'При получаване',
  [PLASHTANIYA.otkazano]: 'Отказано',
  [PLASHTANIYA.vrasteno]: 'Върнати пари',
};

/**
 * Цветът на знака до състоянието.
 *
 * Състоянието е цветен знак, не дума в сиво: търговец, който гледа трийсет
 * реда, намира спешните по цвят, а чете само тях.
 */
export const CVYAT_NA_SASTOYANIE: Record<string, 'nova' | 'raboti' | 'gotova' | 'spryana'> = {
  [SASTOYANIYA.nova]: 'nova',
  [SASTOYANIYA.prieta]: 'raboti',
  [SASTOYANIYA.izpratena]: 'raboti',
  [SASTOYANIYA.dostavena]: 'gotova',
  [SASTOYANIYA.otkazana]: 'spryana',
  [SASTOYANIYA.vrasteno]: 'spryana',
};

export interface OrderRow {
  id: string;
  number: string;
  createdAt: string;
  customerName: string;
  email: string;
  phone: string;
  status: string;
  paymentState: string;
  shippingName: string;
  paymentName: string;
  total: number;

  /** Броят РЕДОВЕ, не бройките — колоната е „позиции“. */
  items: number;

  trackingNumber: string | null;
}

export interface OrderPage {
  items: OrderRow[];
  total: number;
  page: number;
  pageSize: number;
}

export interface OrderItemRow {
  id: string;
  productVariantId: string | null;
  productName: string;
  variantLabel: string | null;
  sku: string | null;
  productSlug: string | null;
  quantity: number;
  unitPrice: number;
  lineTotal: number;
  engravingText: string | null;
  engravingPrice: number | null;
}

export interface OrderSumi {
  subtotal: number;
  discount: number;
  shippingCost: number;
  total: number;
  netAmount: number;
  taxAmount: number;
  vatRate: number;
  couponCode: string | null;
}

export interface OrderKlient {
  userId: string | null;
  customerName: string;
  email: string;
  phone: string;
  wantsInvoice: boolean;
  companyName: string | null;
  vatNumber: string | null;
  companyDetails: string | null;
}

export interface OrderDostavka {
  shippingCode: string;
  shippingName: string;
  carrier: string | null;
  officeLabel: string | null;
  city: string | null;
  street: string | null;
  postalCode: string | null;
  note: string | null;
  deliveryFrom: string;
  deliveryTo: string;
  trackingNumber: string | null;

  /** Сглобена от шаблона в настройките; празна, когато шаблон няма (Р154). */
  trackingUrl: string | null;

  shippedAt: string | null;
  deliveredAt: string | null;
  cancelledAt: string | null;
  cancelReason: string | null;
  returnedAt: string | null;
}

export interface OrderPlashtane {
  paymentCode: string;
  paymentName: string;
  paymentState: string;
  paymentReference: string | null;
}

export interface OrderStatusEntry {
  id: string;
  fromStatus: string;
  toStatus: string;
  userEmail: string | null;
  note: string | null;
  createdAt: string;
}

export interface OrderNoteRow {
  id: string;
  text: string;
  userEmail: string | null;
  createdAt: string;
}

export interface OrderStockEntry {
  id: string;
  kind: string;
  quantity: number;
  stockAfter: number;
  productName: string | null;
  variantLabel: string | null;
  sku: string | null;
  createdAt: string;
}

export interface OrderDetail {
  red: OrderRow;
  redove: OrderItemRow[];
  sumi: OrderSumi;
  klient: OrderKlient;
  dostavka: OrderDostavka;
  plashtane: OrderPlashtane;
  istoriya: OrderStatusEntry[];
  belezhki: OrderNoteRow[];
  dvizheniya: OrderStockEntry[];

  /**
   * Накъде може да тръгне поръчката ОТ СЕГАШНОТО си състояние.
   *
   * Бутоните се рисуват от този списък, а не от свой препис на таблицата:
   * препис, който се разминава със сървъра, значи бутон, който връща грешка.
   */
  vazmozhni: string[];

  invoiceNumber: string | null;
}

export interface OrderFilters {
  q?: string;
  status?: string;
  paymentState?: string;
  shippingCode?: string;
  from?: string;
  to?: string;
  page?: number;
  pageSize?: number;
}

export function vzemiPorachki(filtri: OrderFilters): Promise<OrderPage> {
  const parametri = new URLSearchParams();

  if (filtri.q) parametri.set('q', filtri.q);
  if (filtri.status) parametri.set('status', filtri.status);
  if (filtri.paymentState) parametri.set('paymentState', filtri.paymentState);
  if (filtri.shippingCode) parametri.set('shippingCode', filtri.shippingCode);
  if (filtri.from) parametri.set('from', filtri.from);
  if (filtri.to) parametri.set('to', filtri.to);

  parametri.set('page', String(filtri.page ?? 1));
  parametri.set('pageSize', String(filtri.pageSize ?? 50));

  return api.get<OrderPage>(`/api/orders/admin?${parametri.toString()}`);
}

export function vzemiPorachka(id: string): Promise<OrderDetail> {
  return api.get<OrderDetail>(`/api/orders/admin/${id}`);
}

export function smeniSastoyanie(id: string, status: string, note?: string | null) {
  return api.post<OrderDetail>(`/api/orders/admin/${id}/status`, { status, note: note ?? null });
}

export function smeniPlashtane(id: string, paymentState: string, note?: string | null) {
  return api.post<OrderDetail>(`/api/orders/admin/${id}/payment-status`, {
    paymentState,
    note: note ?? null,
  });
}

export function zadayTovaritelnica(
  id: string,
  trackingNumber: string | null,
  carrier?: string | null,
) {
  return api.post<OrderDetail>(`/api/orders/admin/${id}/tracking`, {
    trackingNumber,
    carrier: carrier ?? null,
  });
}

export function dobaviBelezhka(id: string, text: string) {
  return api.post<OrderDetail>(`/api/orders/admin/${id}/notes`, { text });
}

/** „38,59 €“ — както търговецът я чете. */
export function pari(suma: number): string {
  return `${suma.toFixed(2).replace('.', ',')} €`;
}

/** „23.12.2026, 17:08“ — дата и час, защото поръчките от един ден са много. */
export function kogaTochno(stoynost: string): string {
  return new Date(stoynost).toLocaleString('bg-BG', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
    hour: '2-digit',
    minute: '2-digit',
  });
}

/** „23.12.2026“ — само денят, за обещаните срокове. */
export function samoDenyat(stoynost: string): string {
  return new Date(stoynost).toLocaleDateString('bg-BG', {
    day: '2-digit',
    month: '2-digit',
    year: 'numeric',
  });
}
