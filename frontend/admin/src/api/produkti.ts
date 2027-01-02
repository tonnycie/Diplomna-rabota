import { evro } from '@shared/pari';

import type { CenaZaZapis } from '../cenaVPole';
import { api } from './client';
import type { PagedResult } from './client';

/**
 * Ред от таблицата с продукти. Носи и пресметнатото за вариантите — цена
 * „от–до“, обща наличност, под прага ли е — защото таблицата показва точно
 * него, а не продукта сам.
 */
export interface ProductListItem {
  id: string;
  name: string;
  slug: string;
  kind: string;
  status: string;
  categoryId: string;
  categoryName: string;
  brandId: string;
  brandName: string;
  seriesName: string | null;
  mainImageMediaAssetId: string | null;
  variantCount: number;
  minPrice: number | null;
  maxPrice: number | null;
  totalStock: number;
  belowThreshold: boolean;
  createdAt: string;

  /** Празно значи, че магазинът ползва SEO шаблона. */
  metaTitle: string | null;
  metaDescription: string | null;

  /** Номерът на първия вариант с номер; `skuCount` е броят на всички такива. */
  firstSku: string | null;
  skuCount: number;

  /** Всички закачени тагове, и изключените. */
  tagNames: string[];

  /** Поредният номер. На екрана е „ID“; ключът и адресите са с `id` (Р177). */
  number: number;

  /** `false`: бройките не се следят и `totalStock` не значи нищо (Р207). */
  tracksStock: boolean;
}

/** Една липса за публикуване: полето и обяснението. */
export interface ProductPublishGap {
  field: string;
  message: string;
}

/**
 * Една цена за целия продукт (Р201, Р204). Датите са по български ден, за полетата;
 * моментите са за оставащото време (Р202).
 */
export interface ProductPricing {
  price: number;
  salePrice: number | null;
  saleFrom: string | null;
  saleTo: string | null;
  saleStartsAt: string | null;
  saleEndsAt: string | null;

  /** Вариантите сега са с различни цени и записът ще ги изравни. */
  priceVaries: boolean;
}

/**
 * „Инвентар“ на продукт с един вариант (Р205–Р210). Без следене трите числа са `null`:
 * старото не значи нищо.
 */
export interface ProductInventory {
  variantId: string;
  sku: string | null;
  gtin: string | null;
  mpn: string | null;
  trackStock: boolean;
  onShelf: number | null;
  reserved: number | null;
  forSale: number | null;
  lowStockThreshold: number | null;

  /** `InStock` или `OutOfStock`; решава само без следене. */
  stockStatus: string;
  expectedOn: string | null;
}

/** Каквото се праща. Непипаното количество е `null`, а не записаното число. */
export type ProductInventoryUpdate = Omit<
  ProductInventory,
  'variantId' | 'reserved' | 'forSale'
> & {
  /** Рафтът, който е стоял на екрана, когато човекът е започнал да го сменя. */
  seenOnShelf: number | null;
  reason: string | null;
};

/** „Доставка“ на продукт с един вариант (Р214). `null` в поле значи „не е мерено“. */
export interface ProductShipping {
  variantId: string;
  weightGrams: number | null;
  lengthCm: number | null;
  widthCm: number | null;
  heightCm: number | null;

  /**
   * Класът за доставка (Р318). Сървърът пропуска празния, затова липсващото и `null` са
   * едно — „без клас“.
   */
  shippingClassId?: string | null;
}

/** Тук `null` в поле значи „изчисти го“, а празният клас — „без клас“. */
export type ProductShippingUpdate = Omit<ProductShipping, 'variantId' | 'shippingClassId'> & {
  shippingClassId: string | null;
};

/** Кутията „Наличност“. При няколко варианта числата са сборът на активните. */
export interface ProductStockSummary {
  tracked: boolean;
  state: 'InStock' | 'Low' | 'OutOfStock';
  variantCount: number;
  forSale: number | null;
  reserved: number | null;
  onShelf: number | null;
  soldLast30Days: number;
  expectedOn: string | null;
}

export interface ProductDetail {
  id: string;
  name: string;
  slug: string;
  kind: string;
  status: string;
  categoryId: string;
  categoryName: string;
  brandId: string;
  brandName: string;
  productSeriesId: string | null;
  seriesName: string | null;
  shortDescription: string;
  description: string;
  metaTitle: string | null;
  metaDescription: string | null;
  manufacturerName: string;
  manufacturerAddress: string;
  euResponsibleName: string | null;
  euResponsibleAddress: string | null;
  safetyWarnings: string | null;
  engravingAllowed: boolean;
  engravingMaxChars: number | null;
  engravingPrice: number | null;
  engravingExtraDays: number | null;
  tagIds: string[];
  publishedAt: string | null;
  sortOrder: number;

  /**
   * Какво липсва, за да бъде публикуван. Идва и при чернова, и при публикуван
   * продукт, затова лентата горе казва „остават три неща“, без да пита втори
   * път.
   */
  publishGaps: ProductPublishGap[];

  createdAt: string;
  updatedAt: string | null;

  /** `null` само при продукт без нито един вариант. */
  pricing: ProductPricing | null;

  /** Часът на сървъра. Оставащото време се мери спрямо него. */
  serverNow: string;

  /** `null`, когато вариантите не са точно един (Р208). */
  inventory: ProductInventory | null;
  stockSummary: ProductStockSummary;

  /** По същото правило като `inventory` (Р214). */
  shipping: ProductShipping | null;

  /**
   * Има ли продуктът група вариации (Р223). По него менюто „Вид на
   * продукта“ избира опцията си още при зареждане, без да чака таба.
   */
  hasVariations: boolean;

  /** Кога е насрочен да излезе (Р225); само при статус „Насрочен“. */
  scheduledFor: string | null;

  /**
   * Всички категории и марки на продукта (Р229), основната включително.
   * Сървърът ги попълва винаги.
   */
  categoryIds: string[];
  brandIds: string[];
}

export interface ProductCreate {
  name: string;
  slug: string | null;
  kind: string;
  categoryId: string;
  brandId: string;
  productSeriesId: string | null;
  shortDescription: string | null;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  manufacturerName: string | null;
  manufacturerAddress: string | null;
  euResponsibleName: string | null;
  euResponsibleAddress: string | null;
  safetyWarnings: string | null;
  engravingAllowed: boolean;
  engravingMaxChars: number | null;
  engravingPrice: number | null;
  engravingExtraDays: number | null;
  tagIds: string[];

  /** Първият вариант: всеки продукт има поне един (Р40). */
  sku: string | null;
  price: number | null;
  stock: number | null;

  /** Само при дублиране: откъде се копира останалото (Р180). */
  copyFromId?: string;

  /**
   * Пълните набори (Р229). Пропуснати или `null` значат „само основната“;
   * подаденият списък трябва да съдържа основната. Незадължителни нарочно:
   * старата форма (без маршрут, Р194) не ги праща и остава валидна.
   */
  categoryIds?: string[] | null;
  brandIds?: string[] | null;
}

/** Без полетата на първия вариант. Цената се променя през `pricing`, за всички наведнъж. */
export type ProductUpdate = Omit<
  ProductCreate,
  'sku' | 'price' | 'stock' | 'copyFromId'
> & {
  sortOrder?: number | null;

  /** `null` значи „не пипай цената“ (Р201). Задължително, за да не се забрави. */
  pricing: CenaZaZapis | null;

  /** `null` значи „не пипай инвентара“ (Р208). Задължително по същата причина. */
  inventory: ProductInventoryUpdate | null;

  /** `null` значи „не пипай доставката“ (Р214). */
  shipping: ProductShippingUpdate | null;
};

/**
 * Петте типа от проучването (11.2). Типът не е украшение: матрицата 11.3
 * показва, че двайсет и двете секции на продуктовата страница се включват и
 * изключват според него, затова е поле, което се избира при въвеждането.
 */
export const VIDOVE_PRODUKTI = [
  { kod: 'Instrument', etiket: 'A · Луксозен инструмент' },
  { kod: 'InstrumentSimple', etiket: 'B · Достъпен инструмент' },
  { kod: 'Consumable', etiket: 'C · Консуматив' },
  { kod: 'GiftSet', etiket: 'D · Комплект' },
  { kod: 'Accessory', etiket: 'E · Аксесоар' },
] as const;

export const SASTOYANIYA_PRODUKTI = [
  { kod: 'Draft', etiket: 'Чернова' },
  { kod: 'Published', etiket: 'Публикуван' },
  { kod: 'Hidden', etiket: 'Скрит' },
  { kod: 'Discontinued', etiket: 'Изчерпан' },

  // Двете от Р224. За магазина се държат като чернова; в списъка са си
  // свои редове и свой филтър, по образеца на „Скрити“.
  { kod: 'PendingReview', etiket: 'Очакващ преглед' },
  { kod: 'Scheduled', etiket: 'Насрочен' },
] as const;

export function imeNaVidProdukt(kod: string): string {
  return VIDOVE_PRODUKTI.find((vid) => vid.kod === kod)?.etiket ?? kod;
}

/** Кратък етикет за таблицата: буквата стига, цялото име не се чете в колона. */
export function bukvaNaVid(kod: string): string {
  const nameren = VIDOVE_PRODUKTI.findIndex((vid) => vid.kod === kod);

  return nameren < 0 ? '?' : ('ABCDE'[nameren] ?? '?');
}

/**
 * Кошчето (Р173) не е в списъка горе: той пълни менюто „Състояние“, а до
 * кошчето се стига само от реда със състоянията (Р175).
 */
export const V_KOSHCHETO = 'Trashed';

export function imeNaSastoyanie(kod: string): string {
  return kod === V_KOSHCHETO
    ? 'В кошчето'
    : (SASTOYANIYA_PRODUKTI.find((edno) => edno.kod === kod)?.etiket ?? kod);
}

export const PO_SHABLON = 'По шаблон';

/** Кое от двете SEO полета е писано на ръка. Празното идва от шаблона. */
export function imeNaSeoSastoyanie(red: ProductListItem): string {
  if (red.metaTitle && red.metaDescription) {
    return 'Попълнено';
  }

  if (red.metaTitle) {
    return 'Само заглавие';
  }

  return red.metaDescription ? 'Само описание' : PO_SHABLON;
}

/**
 * Полетата, по които сървърът подрежда. Същите низове като
 * `ProductSortFields` — непознато поле получава 400, не тиха подредба по
 * подразбиране.
 */
export const PODREDBA_PRODUKTI = {
  name: 'name',
  slug: 'slug',
  price: 'price',
  stock: 'stock',
  status: 'status',
  sortOrder: 'sortOrder',
  createdAt: 'createdAt',
} as const;

export interface ProductFilters {
  search: string;
  categoryId: string;
  includeSubcategories: boolean;
  brandId: string;
  tagId: string;
  kind: string;
  status: string;
  lowStock: string;
  sort: string | null;
  desc: boolean;
  page: number;
  pageSize: number;
  /** Само продуктите в група вариации (Р221) — попъпът на „Анализи → Вариации“. */
  hasVariations?: boolean;
}

export function tarsiProdukti(filtri: ProductFilters): Promise<PagedResult<ProductListItem>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.categoryId) {
    zapitvane.set('categoryId', filtri.categoryId);

    // Изпраща се само с избрана категория: без нея полето не значи нищо, а
    // празен параметър в адреса обърква четенето на мрежовия дневник.
    if (filtri.includeSubcategories) {
      zapitvane.set('includeSubcategories', 'true');
    }
  }

  if (filtri.brandId) {
    zapitvane.set('brandId', filtri.brandId);
  }

  if (filtri.tagId) {
    zapitvane.set('tagId', filtri.tagId);
  }

  if (filtri.kind) {
    zapitvane.set('kind', filtri.kind);
  }

  if (filtri.status) {
    zapitvane.set('status', filtri.status);
  }

  if (filtri.lowStock) {
    zapitvane.set('lowStock', filtri.lowStock);
  }

  if (filtri.hasVariations) {
    zapitvane.set('hasVariations', 'true');
  }

  if (filtri.sort) {
    zapitvane.set('sort', filtri.sort);
    zapitvane.set('desc', String(filtri.desc));
  }

  return api.get<PagedResult<ProductListItem>>(`/api/products?${zapitvane}`);
}

/**
 * `all` е всичко без кошчето:
 * `published + drafts + hidden + discontinued + pendingReview + scheduled`.
 */
export interface ProductCounts {
  all: number;
  published: number;
  drafts: number;
  hidden: number;
  discontinued: number;
  trashed: number;
  pendingReview: number;
  scheduled: number;
}

export function vzemiBroyachite(): Promise<ProductCounts> {
  return api.get<ProductCounts>('/api/products/counts');
}

/** „1 продукт“, иначе „N продукта“. */
export function broyProdukti(broy: number): string {
  return broy === 1 ? '1 продукт' : `${broy} продукта`;
}

export function vzemiProdukt(id: string): Promise<ProductDetail> {
  return api.get<ProductDetail>(`/api/products/${id}`);
}

export function sazdayProdukt(telo: ProductCreate): Promise<ProductDetail> {
  return api.post<ProductDetail>('/api/products', telo);
}

export function redaktirayProdukt(id: string, telo: ProductUpdate): Promise<ProductDetail> {
  return api.put<ProductDetail>(`/api/products/${id}`, telo);
}

/** `deleted: false` не е отказ: продуктът е отишъл при изчерпаните (Р178). */
export interface ProductDeleteResult {
  deleted: boolean;
}

/** Окончателно и само от кошчето: иначе сървърът отговаря с 409. */
export function iztriyProdukt(id: string): Promise<ProductDeleteResult> {
  return api.delete<ProductDeleteResult>(`/api/products/${id}`);
}

/**
 * Публикува. При непълен продукт сървърът отказва с 400 и `errors` по поле —
 * същата форма като грешките от валидатора, затова екранът ги показва със
 * същия код, с който оцветява полетата.
 */
export function publikuvayProdukt(id: string): Promise<ProductDetail> {
  return api.post<ProductDetail>(`/api/products/${id}/publish`);
}

export function skriyProdukt(id: string): Promise<ProductDetail> {
  return api.post<ProductDetail>(`/api/products/${id}/unpublish`);
}

/** Целите на менюто на статуса (Р224): другите състояния си имат свои пътища. */
export type StatusOtLentata = 'Draft' | 'PendingReview' | 'Published' | 'Scheduled';

/**
 * Смяната на статус от лентата (Р224, Р225). `scheduledFor` върви точно със
 * `Scheduled`. Непълният продукт получава 400 с `errors` по поле и код
 * `product.incomplete` — същата форма като при „Публикувай“.
 */
export function zadaiStatus(
  id: string,
  status: StatusOtLentata,
  scheduledFor?: string,
): Promise<ProductDetail> {
  return api.post<ProductDetail>(`/api/products/${id}/status`, {
    status,
    scheduledFor: scheduledFor ?? null,
  });
}

/** Непознатите и вече преместените са пропуснати, не грешка. */
export interface ProductTrashResult {
  moved: number;
  skipped: number;
}

/** От 1 до 200 ид-та, колкото е и най-дългата страница. Всички или нито един. */
export function premestiVKoshcheto(ids: string[]): Promise<ProductTrashResult> {
  return api.post<ProductTrashResult>('/api/products/trash', { ids });
}

/** Връща от кошчето, винаги като чернова: предишното състояние не се помни. */
export function varniOtKoshcheto(id: string): Promise<ProductDetail> {
  return api.post<ProductDetail>(`/api/products/${id}/restore`);
}

/**
 * Цената „от–до“ за таблицата, в евро (Р48). Продукт с един вариант показва
 * едно число; с няколко — обхвата, защото „от 749,00 €“ без горна граница
 * казва по-малко от „749,00 € – 899,00 €“, когато разликата е в перото.
 */
export function cenoviObhvat(red: ProductListItem): string {
  if (red.minPrice === null) {
    return '—';
  }

  if (red.maxPrice === null || red.maxPrice === red.minPrice) {
    return evro(red.minPrice);
  }

  return `${evro(red.minPrice)} – ${evro(red.maxPrice)}`;
}
