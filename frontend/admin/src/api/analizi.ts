import { api } from './client';

/**
 * „Анализи → Продукти“ (задача „Анализи“). Всички числа идват готови от
 * сървъра: браузърът не събира нищо, защото картата, графиката, таблицата и
 * файлът трябва да дават едно и също число до стотинка.
 */

export interface ReportRange {
  from: string;
  to: string;
}

/** `trend`: `up` / `down` / `flat` / `new` / `none` (TrendKind). */
export interface ReportCard {
  value: number;
  previous: number;
  trend: 'up' | 'down' | 'flat' | 'new' | 'none';
  percent: number | null;
}

export interface ReportPoint {
  start: string;
  end: string;
  /** 0–23 по българско време; само при групиране по час. */
  hour: number | null;
  items: number;
  net: number;
  orders: number;
}

export interface ProductSeries {
  productId: string;
  name: string;
  items: number;
  net: number;
  orders: number;
  points: ReportPoint[];
}

export interface ProductReportSummary {
  today: string;
  period: ReportRange;
  /** `null` при „От началото“: сравнение няма, `comparisonPoints` е празен. */
  comparison: ReportRange | null;
  group: 'hour' | 'day' | 'week' | 'month';
  allowedGroups: ('hour' | 'day' | 'week' | 'month')[];
  cards: { items: ReportCard; net: ReportCard; orders: ReportCard };
  points: ReportPoint[];
  comparisonPoints: ReportPoint[];
  productSeries: ProductSeries[];
}

export interface ReportCategory {
  id: string;
  /** Имената от корена до категорията. */
  path: string[];
}

export interface ProductReportRow {
  productId: string | null;
  name: string;
  sku: string | null;
  imageMediaAssetId: string | null;
  /** `false`: продуктът е изтрит; името и кодът са от последната поръчка. */
  exists: boolean;
  inTrash: boolean;
  items: number;
  net: number;
  orders: number;
  categories: ReportCategory[];
  variations: number;
  stock: number;
  tracksStock: boolean;
}

export interface ProductReportTotals {
  products: number;
  items: number;
  net: number;
  /** Различни поръчки — може да е по-малко от сбора по редовете. */
  orders: number;
}

export interface ProductReportPage {
  items: ProductReportRow[];
  total: number;
  page: number;
  pageSize: number;
  totals: ProductReportTotals;
}

export function obobshtenieNaProduktite(zapitvane: string) {
  return api.get<ProductReportSummary>(`/api/reports/products/summary?${zapitvane}`);
}

export function tablicaNaProduktite(zapitvane: string) {
  return api.get<ProductReportPage>(`/api/reports/products?${zapitvane}`);
}

// --- „Анализи → Приходи“ (задача „Анализи → Приходи“) ------------------------

/** Една кофа — и точка на графиката, и ред на таблицата. Всички суми идват готови. */
export interface RevenuePoint {
  start: string;
  end: string;
  /** 0–23 по българско време; само при групиране по час. */
  hour: number | null;
  orders: number;
  gross: number;
  returns: number;
  coupons: number;
  net: number;
  vat: number;
  shipping: number;
  total: number;
}

/** Сборът за периода — сборният ред; `rows` е броят кофи. */
export interface RevenueTotals {
  rows: number;
  orders: number;
  gross: number;
  returns: number;
  coupons: number;
  net: number;
  vat: number;
  shipping: number;
  total: number;
}

/** Позволен вид ред за файла и колко реда ще има — прозорецът не смята. */
export interface ReportFileGroup {
  group: 'hour' | 'day' | 'week' | 'month';
  rows: number;
}

export interface RevenueReportSummary {
  today: string;
  period: ReportRange;
  /** `null` при „От началото“: сравнение няма, `comparisonPoints` е празен. */
  comparison: ReportRange | null;
  group: 'hour' | 'day' | 'week' | 'month';
  allowedGroups: ('hour' | 'day' | 'week' | 'month')[];
  cards: {
    gross: ReportCard;
    returns: ReportCard;
    coupons: ReportCard;
    net: ReportCard;
    vat: ReportCard;
    shipping: ReportCard;
    total: ReportCard;
  };
  /** Таблицата е същите точки: отделна заявка за нея няма. */
  points: RevenuePoint[];
  comparisonPoints: RevenuePoint[];
  totals: RevenueTotals;
  /** Видовете ред за файла с броя им; не следват графиката (Р276). */
  fileGroups: ReportFileGroup[];
}

/** Картите, графиката и таблицата наведнъж. */
export function obobshtenieNaPrihodite(zapitvane: string) {
  return api.get<RevenueReportSummary>(`/api/reports/revenue?${zapitvane}`);
}

// --- „Анализи → Поръчки, Вариации, Категории, Кодове“ (задача „Анализи → четири справки“) ---

/** Общото на отговорите `…/summary`: периодите и групирането. */
interface ObobshtenieNaSpravka {
  today: string;
  period: ReportRange;
  /** `null` при „От началото“: сравнение няма, `comparisonPoints` е празен. */
  comparison: ReportRange | null;
  group: 'hour' | 'day' | 'week' | 'month';
  allowedGroups: ('hour' | 'day' | 'week' | 'month')[];
}

/** Една кофа на „Поръчки“: средните са на самата кофа — сборът ѝ, делен на поръчките ѝ. */
export interface OrderReportPoint {
  start: string;
  end: string;
  hour: number | null;
  orders: number;
  items: number;
  net: number;
  averageNet: number;
  averageItems: number;
}

export interface OrderReportSummary extends ObobshtenieNaSpravka {
  cards: { orders: ReportCard; net: ReportCard; averageNet: ReportCard; averageItems: ReportCard };
  points: OrderReportPoint[];
  comparisonPoints: OrderReportPoint[];
}

/** `New`, `Returning` или `Regular` — типът КЪМ ДЕНЯ НА ПОРЪЧКАТА. */
export type CustomerType = 'New' | 'Returning' | 'Regular';

/** Поръчка — без име, имейл и телефон на клиента (решение 9). */
export interface OrderReportRow {
  orderId: string;
  date: string;
  number: string;
  customerType: CustomerType;
  /** Имената от поръчката, един продукт с два надписа — един запис (2.6). */
  products: { name: string; quantity: number }[];
  items: number;
  couponCode: string | null;
  net: number;
}

export interface OrderReportTotals {
  orders: number;
  customers: number;
  products: number;
  items: number;
  coupons: number;
  net: number;
}

export interface OrderReportPage {
  items: OrderReportRow[];
  total: number;
  page: number;
  pageSize: number;
  totals: OrderReportTotals;
}

export function obobshtenieNaPorachkite(zapitvane: string) {
  return api.get<OrderReportSummary>(`/api/reports/orders/summary?${zapitvane}`);
}

export function tablicaNaPorachkite(zapitvane: string) {
  return api.get<OrderReportPage>(`/api/reports/orders?${zapitvane}`);
}

/** Линия при „Сравнение“ в „Вариации“ и „Категории“. */
export interface ReportSeries {
  key: string;
  name: string;
  items: number;
  net: number;
  orders: number;
  points: ReportPoint[];
}

export interface VariationReportSummary extends ObobshtenieNaSpravka {
  cards: { items: ReportCard; net: ReportCard; orders: ReportCard };
  points: ReportPoint[];
  comparisonPoints: ReportPoint[];
  series: ReportSeries[];
  /** Името на продукта от `modelOf` — за чипчето. */
  model: string | null;
}

export interface VariationReportRow {
  productId: string;
  name: string;
  sku: string | null;
  imageMediaAssetId: string | null;
  inTrash: boolean;
  items: number;
  net: number;
  orders: number;
  /** Колко други членове има групата, без кошчето. */
  siblings: number;
  stockState: 'InStock' | 'Low' | 'OutOfStock';
  stock: number;
  tracksStock: boolean;
}

export interface VariationReportPage {
  items: VariationReportRow[];
  total: number;
  page: number;
  pageSize: number;
  totals: { variations: number; items: number; net: number; orders: number };
}

export function obobshtenieNaVariaciite(zapitvane: string) {
  return api.get<VariationReportSummary>(`/api/reports/variations/summary?${zapitvane}`);
}

export function tablicaNaVariaciite(zapitvane: string) {
  return api.get<VariationReportPage>(`/api/reports/variations?${zapitvane}`);
}

export interface CategoryReportSummary extends ObobshtenieNaSpravka {
  /** За ОБЕДИНЕНИЕТО на показаните категории — всяка продажба веднъж. */
  cards: { items: ReportCard; net: ReportCard; orders: ReportCard };
  points: ReportPoint[];
  comparisonPoints: ReportPoint[];
  series: ReportSeries[];
}

export interface CategoryReportRow {
  /** `null` за „Без категория“. */
  categoryId: string | null;
  path: string[];
  items: number;
  net: number;
  products: number;
  orders: number;
}

export interface CategoryReportPage {
  items: CategoryReportRow[];
  total: number;
  page: number;
  pageSize: number;
  /** Обединението — по-малко от сбора на редовете. */
  totals: { categories: number; items: number; net: number; products: number; orders: number };
}

export function obobshtenieNaKategoriite(zapitvane: string) {
  return api.get<CategoryReportSummary>(`/api/reports/categories/summary?${zapitvane}`);
}

export function tablicaNaKategoriite(zapitvane: string) {
  return api.get<CategoryReportPage>(`/api/reports/categories?${zapitvane}`);
}

export interface CouponReportPoint {
  start: string;
  end: string;
  hour: number | null;
  orders: number;
  returned: number;
  amount: number;
}

export interface CouponReportSeries {
  key: string;
  name: string;
  orders: number;
  returned: number;
  amount: number;
  points: CouponReportPoint[];
}

export interface CouponReportSummary extends ObobshtenieNaSpravka {
  cards: { orders: ReportCard; amount: ReportCard };
  points: CouponReportPoint[];
  comparisonPoints: CouponReportPoint[];
  series: CouponReportSeries[];
}

/** Без запис на купона последните пет са `null`. */
export interface CouponReportRow {
  key: string;
  code: string;
  name: string | null;
  orders: number;
  returned: number;
  amount: number;
  kind: 'Percent' | 'Amount' | null;
  value: number | null;
  validFrom: string | null;
  validTo: string | null;
  state: 'valid' | 'not_started' | 'expired' | 'disabled' | 'exhausted' | null;
}

export interface CouponReportPage {
  items: CouponReportRow[];
  total: number;
  page: number;
  pageSize: number;
  totals: { coupons: number; orders: number; returned: number; amount: number };
}

export function obobshtenieNaKodovete(zapitvane: string) {
  return api.get<CouponReportSummary>(`/api/reports/coupons/summary?${zapitvane}`);
}

export function tablicaNaKodovete(zapitvane: string) {
  return api.get<CouponReportPage>(`/api/reports/coupons?${zapitvane}`);
}

// --- „Анализи → Печалба“ (задача „Доставка с карта, данъци и печалба“, Етап 8) ---

/**
 * Една кофа на „Печалба“. Всичко е без ДДС и идва готово: печалбата на реда
 * е `net − netWithoutCost + shipping − cost − courier`, сметната на сървъра.
 */
export interface ProfitPoint {
  start: string;
  end: string;
  /** 0–23 по българско време; само при групиране по час. */
  hour: number | null;
  orders: number;
  net: number;
  /** Чистото на продадените без доставна цена: не влиза в печалбата. */
  netWithoutCost: number;
  shipping: number;
  cost: number;
  courier: number;
  profit: number;
}

export interface ProfitTotals {
  rows: number;
  orders: number;
  net: number;
  netWithoutCost: number;
  shipping: number;
  cost: number;
  courier: number;
  profit: number;
}

/** Данъците на една календарна година в периода. Ставките са дроби (`0.1`). */
export interface ProfitTaxYear {
  year: number;
  legalForm: 'Company' | 'SoleTrader';
  profit: number;
  profitRate: number;
  profitTax: number;
  dividendRate: number;
  dividendTax: number;
  /** Годината няма запис в „Данъци“: важи подразбирането. */
  isDefault: boolean;
}

export interface ProfitTaxes {
  years: ProfitTaxYear[];
  profitTax: number;
  dividendTax: number;
  left: number;
}

export interface ProfitMissing {
  lines: number;
  net: number;
  productCount: number;
  /** До 20, по име; изтрит продукт е без `productId`. */
  products: { productId: string | null; name: string }[];
  ordersWithoutCourier: number;
}

export interface ProfitReportSummary {
  today: string;
  period: ReportRange;
  /** `null` при „От началото“: сравнение няма, `comparisonPoints` е празен. */
  comparison: ReportRange | null;
  group: 'hour' | 'day' | 'week' | 'month';
  allowedGroups: ('hour' | 'day' | 'week' | 'month')[];
  fileGroups: ReportFileGroup[];
  cards: {
    net: ReportCard;
    shipping: ReportCard;
    cost: ReportCard;
    courier: ReportCard;
    profit: ReportCard;
  };
  points: ProfitPoint[];
  comparisonPoints: ProfitPoint[];
  totals: ProfitTotals;
  /** За целия избран период, без сравнението: по календарни години. */
  taxes: ProfitTaxes;
  /** „ДДС“ от „Приходи“ за периода — само за сведение. */
  vat: number;
  missing: ProfitMissing;
}

/** Картите, графиката, таблицата, сметката и липсващите данни наведнъж. */
export function obobshtenieNaPechalbata(zapitvane: string) {
  return api.get<ProfitReportSummary>(`/api/reports/profit?${zapitvane}`);
}

/** „Попълни липсващите“: колко реда и поръчки са попълнени. */
export function popalniLipsvashtite() {
  return api.post<{ lines: number; orders: number }>('/api/reports/profit/fill-missing');
}
