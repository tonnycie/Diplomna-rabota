import { api } from './client';

/** Стойността на варианта по една ос: за бутона в селектора. */
export interface VariantAxisValue {
  attributeId: string;
  attributeName: string;
  attributeValueId: string;
  valueName: string;
  shortLabel: string | null;
  swatchHex: string | null;
  swatchHex2: string | null;
}

export interface VariantItem {
  id: string;
  productId: string;
  sku: string | null;

  /**
   * Подписът на съчетанието по оси. Празен значи вариант без оси — продукт,
   * който се продава като един артикул (Р40).
   */
  axisKey: string;

  price: number;
  salePrice: number | null;
  saleStartsAt: string | null;
  saleEndsAt: string | null;
  stock: number;
  lowStockThreshold: number | null;
  productImageId: string | null;
  packSize: number | null;
  isActive: boolean;
  sortOrder: number;
  axes: VariantAxisValue[];
}

export interface VariantPriceHistoryItem {
  changedAt: string;
  price: number;
  salePrice: number | null;
  changedByUserId: string | null;

  /** Записаният период. Празен е и при ред отпреди Р203. */
  saleStartsAt: string | null;
  saleEndsAt: string | null;
}

export interface VariantAxisInput {
  attributeId: string;
  attributeValueId: string;
}

export interface VariantCreate {
  sku: string | null;
  price: number;
  salePrice: number | null;
  saleStartsAt: string | null;
  saleEndsAt: string | null;
  stock: number;
  lowStockThreshold: number | null;
  productImageId: string | null;
  packSize: number | null;
  isActive: boolean;
  axes: VariantAxisInput[] | null;
}

/** `sortOrder` празен значи „остави както е“. */
export type VariantUpdate = VariantCreate & { sortOrder?: number | null };

export interface VariantAxisSelection {
  attributeId: string;
  valueIds: string[];
}

export interface VariantGenerate {
  axes: VariantAxisSelection[];
  price: number | null;
  stock: number | null;

  /** Основа за артикулните номера: „PSP“ дава „PSP-1“, „PSP-2“. */
  skuPrefix: string | null;
}

/**
 * Отговорът на матрицата. Числата са част от договора: без тях редакторът
 * натиска бутона, вижда девет реда вместо дванайсет и не знае защо.
 */
export interface VariantGenerateResult {
  created: number;
  skipped: number;
  removedEmpty: number;
  variants: VariantItem[];
}

/** Таванът на един пуск на матрицата. Същото число като `MaxNaedno`. */
export const TAVAN_NA_MATRICATA = 48;

/** Най-много оси на вариант. Същото число като `VariantAxisKey.MaxAxes`. */
export const TAVAN_NA_OSITE = 4;

export function vzemiVariantite(produkt: string): Promise<VariantItem[]> {
  return api.get<VariantItem[]>(`/api/products/${produkt}/variants`);
}

export function sazdayVariant(produkt: string, telo: VariantCreate): Promise<VariantItem> {
  return api.post<VariantItem>(`/api/products/${produkt}/variants`, telo);
}

export function generirayMatrica(
  produkt: string,
  telo: VariantGenerate,
): Promise<VariantGenerateResult> {
  return api.post<VariantGenerateResult>(`/api/products/${produkt}/variants/generate`, telo);
}

/** Цялата подредба наведнъж: частична оставя два варианта с един номер. */
export function podredivariantite(produkt: string, ids: string[]): Promise<void> {
  return api.post<void>(`/api/products/${produkt}/variants/reorder`, { ids });
}

export function redaktirayVariant(id: string, telo: VariantUpdate): Promise<VariantItem> {
  return api.put<VariantItem>(`/api/variants/${id}`, telo);
}

export function iztriyVariant(id: string): Promise<void> {
  return api.delete<void>(`/api/variants/${id}`);
}

export function vzemiIstoriyataNaCenata(id: string): Promise<VariantPriceHistoryItem[]> {
  return api.get<VariantPriceHistoryItem[]>(`/api/variants/${id}/price-history`);
}

/**
 * Името на варианта за човек: стойностите по оси, разделени със средно тире.
 * Вариант без оси получава артикулния си номер, а без него — „основен“.
 */
export function imeNaVariant(variant: VariantItem): string {
  if (variant.axes.length > 0) {
    return variant.axes.map((os) => os.shortLabel ?? os.valueName).join(' · ');
  }

  return variant.sku ?? 'основен';
}

/**
 * Промоцията важи ли сега. Периодът е незадължителен от двете страни:
 * промоционална цена без период важи, докато я махнат.
 */
export function promociyataVazhiSega(variant: VariantItem, sega = new Date()): boolean {
  if (variant.salePrice === null) {
    return false;
  }

  if (variant.saleStartsAt && new Date(variant.saleStartsAt) > sega) {
    return false;
  }

  if (variant.saleEndsAt && new Date(variant.saleEndsAt) < sega) {
    return false;
  }

  return true;
}
