import { api, predayNaBrauzara, svaliFayl } from './client';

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

  /** Адресът на доставката — за колоните „Фактуриране“ и „Доставка до“. */
  city: string | null;
  street: string | null;
  postalCode: string | null;
  officeLabel: string | null;

  /** Броят поръчки на същия имейл, без „Отказана“ и без кошчето (Р234). */
  customerOrdersCount: number;

  /** В кошчето ли е (Р232). */
  trashed: boolean;
}

/**
 * Категорията на купувача (Р234). Английските кодове идват от
 * `CustomerCategory` в домейна; екранът ги превежда тук.
 */
export const KATEGORII_NA_KUPUVACHA: Record<string, string> = {
  New: 'нов',
  Returning: 'връщащ се',
  Regular: 'редовен',
};

/** „редовен · 7“ — колоната „Купувал“. Праговете са на сървъра: 1 / 2–4 / ≥5. */
export function kupuval(broy: number): string {
  const kategoriya = broy <= 1 ? 'New' : broy <= 4 ? 'Returning' : 'Regular';

  return `${KATEGORII_NA_KUPUVACHA[kategoriya]} · ${broy}`;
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

  /** Надбавката на класа, вътре в доставката (Р319); нула без клас и при безплатна. */
  shippingSurcharge: number;
  shippingClassName: string | null;

  /** Платеното на куриера без ДДС (Р325); детайлът е с политика `Orders` (Р330). */
  courierCost: number | null;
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

  /** ТОЧЕН имейл — филтърът „Клиент“ (хваща и гости). */
  email?: string;

  /** Истина показва САМО кошчето (Р232); иначе то е скрито отвсякъде. */
  trashed?: boolean;

  from?: string;
  to?: string;

  /** `createdAt` (подразбиране) или `total` — подредбата е на сървъра. */
  sort?: string | null;
  desc?: boolean;

  page?: number;
  pageSize?: number;
}

export function vzemiPorachki(filtri: OrderFilters): Promise<OrderPage> {
  const parametri = new URLSearchParams();

  if (filtri.q) parametri.set('q', filtri.q);
  if (filtri.status) parametri.set('status', filtri.status);
  if (filtri.paymentState) parametri.set('paymentState', filtri.paymentState);
  if (filtri.shippingCode) parametri.set('shippingCode', filtri.shippingCode);
  if (filtri.email) parametri.set('email', filtri.email);
  if (filtri.trashed) parametri.set('trashed', 'true');
  if (filtri.from) parametri.set('from', filtri.from);
  if (filtri.to) parametri.set('to', filtri.to);

  if (filtri.sort) {
    parametri.set('sort', filtri.sort);
    parametri.set('desc', String(filtri.desc ?? false));
  }

  parametri.set('page', String(filtri.page ?? 1));
  parametri.set('pageSize', String(filtri.pageSize ?? 50));

  return api.get<OrderPage>(`/api/orders/admin?${parametri.toString()}`);
}

/**
 * Броячите на табовете. `all` е всичко БЕЗ кошчето, както при продуктите:
 * „Всички (300)“ трябва да отваря точно триста реда.
 */
export interface OrderCounts {
  all: number;
  new: number;
  accepted: number;
  shipped: number;
  delivered: number;
  cancelled: number;
  returned: number;
  trashed: number;
}

export function vzemiBroyachiPorachki(): Promise<OrderCounts> {
  return api.get<OrderCounts>('/api/orders/admin/counts');
}

/** Ред от попъпа „Клиент“: DISTINCT по имейл от самите поръчки (хваща гости). */
export interface OrderCustomerRow {
  name: string;
  email: string;

  /** По правилото на „Купувал“: без „Отказана“, без кошчето. */
  orders: number;
}

export function tarsiKlienti(q: string): Promise<OrderCustomerRow[]> {
  return api.get<OrderCustomerRow[]>(
    `/api/orders/admin/customers?q=${encodeURIComponent(q)}`,
  );
}

// --- Масовите действия (Етап 2) ------------------------------------------------

export interface BulkOrderSkipped {
  id: string;
  number: string;

  /** Човешката причина — изписва се в отчета „Пропуснати: …“. */
  reason: string;
}

/** Частичният успех е очакван изход, не грешка. */
export interface BulkOrderResult {
  succeeded: string[];
  skipped: BulkOrderSkipped[];
}

export function masovoVKoshcheto(ids: string[]): Promise<BulkOrderResult> {
  return api.post<BulkOrderResult>('/api/orders/admin/bulk/trash', { ids });
}

export function masovoOtKoshcheto(ids: string[]): Promise<BulkOrderResult> {
  return api.post<BulkOrderResult>('/api/orders/admin/bulk/restore', { ids });
}

export function masovoSastoyanie(
  ids: string[],
  status: string,
  note?: string | null,
): Promise<BulkOrderResult> {
  return api.post<BulkOrderResult>('/api/orders/admin/bulk/status', {
    ids,
    status,
    note: note ?? null,
  });
}

/**
 * Товарителницата (Р235): тегли се С АВТОРИЗАЦИЯ като blob и се предава на
 * браузъра — гол `<a href>` към API-то няма как да носи токена.
 */
export async function svaliTovaritelnica(id: string): Promise<void> {
  predayNaBrauzara(await svaliFayl(`/api/orders/admin/${id}/waybill`));
}

/** „1 поръчка“, иначе „N поръчки“ — броячът над таблицата. */
export function broyPorachki(broy: number): string {
  return broy === 1 ? '1 поръчка' : `${broy} поръчки`;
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

/** Платеното на куриера — върната пратка струва повече; празното го чисти. */
export function zadayKurier(id: string, courierCost: number | null) {
  return api.post<OrderDetail>(`/api/orders/admin/${id}/courier-cost`, { courierCost });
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
