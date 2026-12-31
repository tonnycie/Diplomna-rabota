import { api, predayNaBrauzara, svaliFayl } from './client';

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
  comparison: ReportRange;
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

/** Файлът за Excel със същите филтри и подредба. */
export async function svaliAnalizaNaProduktite(zapitvane: string) {
  predayNaBrauzara(await svaliFayl(`/api/reports/products/csv?${zapitvane}`));
}
