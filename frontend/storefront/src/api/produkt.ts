import { useQuery } from '@tanstack/react-query';
import { doNovataCena, otmestvane } from '@shared/ostavashto';

import { apiGet } from './client';
import type { Karta, Troha } from './katalog';

/**
 * Огледало на `ProductPage` от сървъра. Типовете се пишат тук на ръка, а не
 * се генерират: генераторът би вкарал стъпка в билда заради един отговор, а
 * разминаване се вижда веднага — страницата спира да се рисува.
 */

export interface Snimka {
  id: string;
  mediaAssetId: string;
  role: string | null;
  roleLabel: string | null;
  alt: string;
}

/** Трите състояния на стойност в селектора (Р76). */
export type SastoyanieNaStoynost = 'Available' | 'OutOfStock' | 'Impossible';

export interface OsStoynost {
  id: string;
  name: string;
  shortLabel: string | null;
  swatchHex: string | null;
  swatchHex2: string | null;
  swatchMediaAssetId: string | null;
  state: SastoyanieNaStoynost;
  selected: boolean;

  /**
   * Артикулният номер на варианта, към който води изборът ѝ. Идва ГОТОВ от
   * сървъра (Р75): правилото иска матрицата на вариантите, а преписано тук,
   * то би се разминало със сървърното рендиране при първото непълно
   * съчетание.
   */
  variantSku: string | null;
}

export interface Os {
  attributeId: string;
  name: string;
  slug: string;
  helpText: string | null;
  kind: string;
  values: OsStoynost[];
}

export interface Variant {
  id: string;
  sku: string | null;
  price: number;
  priceBgn: number;
  referencePrice: number | null;
  referencePriceBgn: number | null;
  discountPercent: number | null;
  /** Бройките за текста „Последни бройки“. 0 и когато не се следят (Р207). */
  stock: number;
  inStock: boolean;
  lowStock: boolean;
  imageId: string | null;
  unitPrice: number | null;
  packSize: number | null;
  axes: Record<string, string>;

  /**
   * До кога важи промоцията; `null` без промоция, без край и преди началото (Р202).
   * Още не се показва.
   */
  saleEndsAt: string | null;

  /** Колко най-много може да се вземе наведнъж (Р207). 0, когато не се продава. */
  maxQuantity: number;
}

export interface SvoystvoRed {
  label: string;
  value: string;
  isHighlight: boolean;
}

export interface SvoystvaGrupa {
  name: string;
  rows: SvoystvoRed[];
}

export interface Gravirane {
  maxChars: number | null;
  price: number | null;
  priceBgn: number | null;
  extraDays: number | null;
}

export interface PravniDanni {
  manufacturerName: string;
  manufacturerAddress: string;
  euResponsibleName: string | null;
  euResponsibleAddress: string | null;
  safetyWarnings: string | null;
}

/**
 * Една връзка от редицата „Вариации“ (Р221): член на групата, като ОТДЕЛЕН
 * продукт със своя страница. Кликът води към `url`, не сменя снимка на
 * място; миниатюрата е главната снимка на члена.
 */
export interface VariaciyaVrazka {
  productId: string;
  name: string;
  url: string;
  thumbMediaAssetId: string | null;
  selected: boolean;
}

export interface ProduktovaStranica {
  id: string;
  name: string;
  slug: string;
  url: string;
  kind: string;
  kindLabel: string;

  brandName: string;
  brandUrl: string | null;
  seriesName: string | null;
  seriesUrl: string | null;

  /**
   * Двете описания са HTML. Първото поле е видимата част, празен низ без текст;
   * `…More` е след „Прочети повече“ (Р197), `null`, когато няма какво да се крие.
   */
  shortDescription: string | null;
  shortDescriptionMore: string | null;

  /** Краткото без етикети. Ползва го разметката към Google на сървъра (Р198). */
  shortDescriptionText: string | null;

  description: string | null;
  descriptionMore: string | null;

  breadcrumbs: Troha[];
  gallery: Snimka[];
  activeImageId: string | null;

  axes: Os[];
  variant: Variant | null;
  hasVariantChoice: boolean;

  highlights: SvoystvoRed[];
  specs: SvoystvaGrupa[];

  engraving: Gravirane | null;
  legal: PravniDanni;

  compatible: Karta[];
  fitsWith: Karta[];
  alternatives: Karta[];

  sections: string[];

  minPrice: number | null;
  maxPrice: number | null;
  anyInStock: boolean;

  /** Часът на сървъра, с който е сметната цената. */
  serverNow: string;

  /** „От по-висок клас“: избраното в панела, само публикуваното (Р212). */
  upsells: Karta[];

  /**
   * Редицата „Вариации“ (Р221): публикуваните членове на групата, по общия
   * ред, включително текущият. Показва се при секция `VariantLinks`.
   */
  variations: VariaciyaVrazka[];

  /**
   * Кадрите за 360° изглед: адресите им по реда на въртене. Празен списък
   * значи „без бутон 360°“ върху главната снимка.
   */
  spinImageUrls: string[];
}

const MINUTA = 60_000;

/**
 * Страницата по адрес. Артикулният номер идва от адреса (Р75), значи и ключът
 * на кеша е адресът — натискане на „Назад“ показва предишния вариант, без
 * нова заявка.
 */
export function useProdukt(path: string, search: string) {
  const slug = path.slice('/produkt/'.length);
  const adres = `/api/catalog/product/${encodeURIComponent(slug)}${search}`;

  return useQuery({
    queryKey: ['product', adres],
    queryFn: () => apiGet<ProduktovaStranica>(adres),
    enabled: slug !== '',

    // Смяната на вариант е основното действие тук: старата страница остава
    // видима, докато идва новата, вместо галерията да мигне празна.
    placeholderData: (predishno) => predishno,

    // Щом промоцията свърши, отворената страница сама взима новата цена (Р202): иначе
    // клиентът гледа стара, докато не презареди. И на заден план: разделът може да е
    // бил скрит точно тогава. След неуспех краят вече е минал и сметката би дала
    // заявка всяка секунда, затова тогава се чака минута.
    refetchInterval: ({ state: { data, dataUpdatedAt, status } }) =>
      data !== undefined
      && (status === 'error'
        ? MINUTA
        : doNovataCena(
            data.variant?.saleEndsAt,
            otmestvane(data.serverNow, dataUpdatedAt),
            Date.now(),
          )),
    refetchIntervalInBackground: true,
  });
}

/** Показва ли се секцията. Списъкът идва готов от сървъра (матрицата 11.3). */
export function imaSekciya(stranica: ProduktovaStranica, ime: string): boolean {
  return stranica.sections.includes(ime);
}

/**
 * `/produkt/pisalka?variant=SKU`.
 *
 * Изборът на вариант живее в АДРЕСА, не в състояние на компонента — по
 * същата причина като филтрите в каталога: два източника на истината се
 * разминават при натискане на „Назад“, а и адресът трябва да се споделя и
 * да се индексира (Р75).
 */
export function sVariant(path: string, sku: string | null): string {
  if (sku === null) {
    return path;
  }

  return `${path}?variant=${encodeURIComponent(sku)}`;
}
