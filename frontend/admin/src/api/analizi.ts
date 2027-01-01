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
