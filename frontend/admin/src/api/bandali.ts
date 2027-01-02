import { api } from './client';

/**
 * „Често купувани заедно“ (Р218–Р220). Бъндълът е ГЛОБАЛЕН: прави се веднъж
 * в мениджъра и се закача към много продукти. Намаленията са цели проценти
 * 0–100 върху редовната цена и важат при покупка на целия бъндъл; тази част
 * само ги пази — магазинът ще ги прилага в отделна задача.
 */

/** Чернова или публикуван, без кошче (Р218): изтриването е окончателно. */
export const BANDAL_SASTOYANIYA = {
  chernova: 'Draft',
  publikuvan: 'Published',
} as const;

/** Продукт в списъчна колона: само името, за таблицата на мениджъра. */
export interface BundleProductRef {
  id: string;
  name: string;
}

export interface BundleListItem {
  id: string;
  title: string;
  status: string;
  createdAt: string;

  /** Основният процент — колоната „Намаление“. */
  primaryDiscountPercent: number;

  /** „Закачен към“ — закачанията. */
  containing: BundleProductRef[];

  /** „Бъндълът включва“ — съставът, в реда на състава. */
  includes: BundleProductRef[];
}

/** Броячите на лентата, върху цялото — филтрите не ги променят. */
export interface BundleCounts {
  all: number;
  published: number;
  draft: number;
}

export interface BundleListResult {
  items: BundleListItem[];
  total: number;
  counts: BundleCounts;
}

/** Ред от състава, както го рисуват табът и формата. */
export interface BundleItemDetail {
  productId: string;
  name: string;
  status: string;
  thumbUrl: string | null;

  /** Редовната цена (Р218): намалението се смята върху нея, не върху промо. */
  regularPrice: number | null;
  discountPercent: number;
  sortOrder: number;
}

export interface BundleDetail {
  id: string;
  title: string;
  status: string;
  primaryDiscountPercent: number;
  allowCustomize: boolean;
  defaultChecked: boolean;
  hideOutOfStock: boolean;
  createdAt: string;
  items: BundleItemDetail[];
}

export interface BundleItemInput {
  productId: string;
  discountPercent: number;
}

/** Целият бъндъл наведнъж: редът на `items` става редът на състава. */
export interface BundleInput {
  title: string;
  status: string;
  primaryDiscountPercent: number;
  allowCustomize: boolean;
  defaultChecked: boolean;
  hideOutOfStock: boolean;
  items: BundleItemInput[];
}

export interface BundleQuery {
  search?: string;
  status?: string;

  /** „title“ или „date“; празно значи датата, най-новият отгоре. */
  sort?: string;
  desc?: boolean;
  page?: number;
  pageSize?: number;
}

export function vzemiBandali(zapitvane: BundleQuery): Promise<BundleListResult> {
  const parametri = new URLSearchParams();

  if (zapitvane.search) parametri.set('search', zapitvane.search);
  if (zapitvane.status) parametri.set('status', zapitvane.status);
  if (zapitvane.sort) parametri.set('sort', zapitvane.sort);
  if (zapitvane.desc !== undefined) parametri.set('desc', String(zapitvane.desc));
  if (zapitvane.page) parametri.set('page', String(zapitvane.page));
  if (zapitvane.pageSize) parametri.set('pageSize', String(zapitvane.pageSize));

  const nizh = parametri.toString();

  return api.get<BundleListResult>(`/api/bundles${nizh ? `?${nizh}` : ''}`);
}

/**
 * Всички бъндъли наведнъж, като подробни записи — за попъпа „Добави бъндъли“
 * (И8), който ги рисува целите, със съставите. Без страници: бъндълите са
 * десетки, не хиляди.
 */
export function vzemiVsichkiBandali(): Promise<BundleDetail[]> {
  return api.get<BundleDetail[]>('/api/bundles/all');
}

export function vzemiBandal(id: string): Promise<BundleDetail> {
  return api.get<BundleDetail>(`/api/bundles/${id}`);
}

export function sazdayBandal(telo: BundleInput): Promise<BundleDetail> {
  return api.post<BundleDetail>('/api/bundles', telo);
}

export function zapishiBandal(id: string, telo: BundleInput): Promise<BundleDetail> {
  return api.put<BundleDetail>(`/api/bundles/${id}`, telo);
}

/** Окончателно (Р218): маха бъндъла и от продуктите, които го съдържат. */
export function iztriyBandal(id: string): Promise<void> {
  return api.delete<void>(`/api/bundles/${id}`);
}

// --- Табът „Често купувани“ на продукта (Р220) ------------------------------

export function vzemiBandalite(produkt: string): Promise<BundleDetail[]> {
  return api.get<BundleDetail[]>(`/api/products/${produkt}/bundles`);
}

/** Целият списък наведнъж: редът на ид-тата е редът в таба. */
export function zadaiBandalite(
  produkt: string,
  bundleIds: string[],
): Promise<BundleDetail[]> {
  return api.put<BundleDetail[]>(`/api/products/${produkt}/bundles`, { bundleIds });
}
