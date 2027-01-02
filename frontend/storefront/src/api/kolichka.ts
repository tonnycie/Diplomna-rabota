import { useQuery } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import { apiDelete, apiGet, apiPost, apiPut } from './client';
import type { Karta } from './katalog';

/**
 * Количката (Етап 10).
 *
 * Типовете са огледало на `CartDtos.cs`. Всяка операция връща ЦЕЛИЯ изглед
 * (Р102) — затова тук няма отделна заявка за брояча в хедъра: той чете същия
 * обект, който и страницата.
 */

/** Защо редът не може да се купи такъв, какъвто е. Огледало на `CartLineWarning`. */
export type PreduprezhdenieNaReda =
  | 'Nyama'
  | 'NedostatachnaNalichnost'
  | 'Izcherpan'
  | 'Nedostapen'
  | 'PromenenaCena';

export interface RedVKolichkata {
  id: string;
  productId: string;
  productVariantId: string;
  productName: string;
  productSlug: string;
  variantSku: string | null;
  variantLabel: string | null;
  imageMediaAssetId: string | null;
  imageAlt: string | null;
  quantity: number;
  unitPrice: number;
  unitPriceLeva: number;
  lineTotal: number;
  lineTotalLeva: number;
  priceAtAdd: number;
  engravingText: string | null;
  engravingPrice: number | null;
  engravingExtraDays: number;
  available: boolean;
  /** 0 и когато бройките не се следят. Колко може да се вземе, казва `maxQuantity`. */
  stock: number;
  warning: PreduprezhdenieNaReda;
  maxQuantity: number;
}

export interface LentaBezplatnaDostavka {
  show: boolean;
  reached: boolean;
  threshold: number;
  thresholdLeva: number;
  remaining: number;
  remainingLeva: number;
  progress: number;
}

export interface Kolichka {
  items: RedVKolichkata[];
  itemCount: number;
  lineCount: number;
  subtotal: number;
  subtotalLeva: number;
  hasUnavailable: boolean;
  maxEngravingExtraDays: number;
  freeShipping: LentaBezplatnaDostavka;

  /**
   * Надбавката на класа за доставка, която количката носи (Р319): най-високата сред
   * редовете. Дали се плаща, казва методът (`ShippingOption.surcharge`).
   */
  surcharge: number;
  surchargeName: string | null;
}

export interface DobavyaneVKolichkata {
  productVariantId: string;
  quantity: number;
  engravingText?: string | null;
}

export function vzemiKolichkata(): Promise<Kolichka> {
  return apiGet<Kolichka>('/api/cart');
}

export function dobaviVKolichkata(telo: DobavyaneVKolichkata): Promise<Kolichka> {
  return apiPost<Kolichka>('/api/cart/items', telo);
}

export function smeniKolichestvo(id: string, kolichestvo: number): Promise<Kolichka> {
  return apiPut<Kolichka>(`/api/cart/items/${id}`, { quantity: kolichestvo });
}

export function premahniOtKolichkata(id: string): Promise<Kolichka> {
  return apiDelete<Kolichka>(`/api/cart/items/${id}`);
}

export function izprazniKolichkata(): Promise<Kolichka> {
  return apiDelete<Kolichka>('/api/cart');
}

/**
 * „Допълни поръчката“ (Р213). Сървърът сам знае чия е количката, а продуктите в нея са в
 * ключа, за да се пита пак, щом те се сменят: само с името махнат ред би оставил старите
 * предложения.
 */
export function usePredlozheniya(produkti: string[]) {
  return useQuery({
    queryKey: ['cart', 'suggestions', produkti],
    queryFn: () => apiGet<Karta[]>('/api/cart/suggestions'),
    enabled: produkti.length > 0,
  });
}

/** Празната количка, за първото рендиране преди отговора. */
export const PRAZNA_KOLICHKA: Kolichka = {
  items: [],
  itemCount: 0,
  lineCount: 0,
  subtotal: 0,
  subtotalLeva: 0,
  hasUnavailable: false,
  maxEngravingExtraDays: 0,
  freeShipping: {
    show: false,
    reached: false,
    threshold: 0,
    thresholdLeva: 0,
    remaining: 0,
    remainingLeva: 0,
    progress: 0,
  },
  surcharge: 0,
  surchargeName: null,
};

/**
 * Текстът на предупреждението. Един превод на едно място: същият ред се
 * показва и в количката, и в мини количката.
 */
export function tekstNaPreduprezhdenie(red: RedVKolichkata): string | null {
  switch (red.warning) {
    case 'Nedostapen':
      return 'Този продукт вече не се предлага. Премахни го, за да продължиш.';
    case 'Izcherpan':
      return 'Изчерпан е. Премахни го, за да продължиш.';
    case 'NedostatachnaNalichnost':
      return red.maxQuantity === 1
        ? 'Остава само 1 брой. Намали количеството.'
        : `Остават само ${red.maxQuantity} броя. Намали количеството.`;
    case 'PromenenaCena':
      return `Цената се промени от ${evro(red.priceAtAdd)} на ${evro(red.unitPrice)}.`;
    default:
      return null;
  }
}

/**
 * Количката може ли да продължи към плащане. Недостъпен или изчерпан ред я
 * спира: поръчка за нещо, което магазинът е спрял, не бива да тръгне. Твърде
 * голямото количество — също, защото то се поправя с един клик.
 */
export function mozheDaProdalzhi(kolichka: Kolichka): boolean {
  return (
    kolichka.items.length > 0 &&
    kolichka.items.every((red) => red.warning !== 'Nedostapen' && red.warning !== 'Izcherpan') &&
    kolichka.items.every((red) => red.warning !== 'NedostatachnaNalichnost')
  );
}

