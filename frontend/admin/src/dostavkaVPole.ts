/** „Доставка“ в полета и обратно (Р214, Р318). Чисти функции. */
import { evro } from '@shared/pari';

import type { ShippingClass } from './api/magazin';
import type { ProductShipping, ProductShippingUpdate } from './api/produkti';
import { otCyalo } from './inventarVPole';

/** Полетата, както стоят във формата. Имената са тези от сървъра. */
export interface DostavkaVPoleta {
  weightGrams: string;
  lengthCm: string;
  widthCm: string;
  heightCm: string;

  /** Ид-то на класа за доставка; празно — „Няма клас на доставка“. */
  shippingClassId: string;
}

export const RAZMERI = ['lengthCm', 'widthCm', 'heightCm'] as const;

// Класът е тук, а не отделно: смяна само на него трябва да включи „Обновяване“
// и да тръгне със записа, иначе менюто изглежда, че приема избора, а не го пази.
const POLETA = ['weightGrams', ...RAZMERI, 'shippingClassId'] as const;

// Същите граници и текстове като на сървъра (`ProductUpdateRequestValidator`).
const TEGLO_DO = 999_999;
const RAZMER_DO = 999.9;
const GRESHNO_TEGLO = 'Теглото е в грамове, цяло число от 1 до 999 999.';
const GRESHEN_RAZMER =
  'Размерът е в сантиметри, от 0,1 до 999,9, с до един знак след запетаята.';

/** `null` е нов продукт или продукт с няколко варианта: няма какво да се покаже. */
export function dostavkaOtZapisa(zapis: ProductShipping | null): DostavkaVPoleta {
  return {
    weightGrams: zapis?.weightGrams?.toString() ?? '',
    lengthCm: zapis?.lengthCm?.toString() ?? '',
    widthCm: zapis?.widthCm?.toString() ?? '',
    heightCm: zapis?.heightCm?.toString() ?? '',
    shippingClassId: zapis?.shippingClassId ?? '',
  };
}

/** Редът в менюто на продукта: „Чупливо · +1,50 €“, а с нула — „Стандартно · без надбавка“. */
export function etiketNaKlasa(klas: Pick<ShippingClass, 'name' | 'surcharge'>): string {
  return klas.surcharge > 0
    ? `${klas.name} · +${evro(klas.surcharge)}`
    : `${klas.name} · без надбавка`;
}

/** Празното е `null`, а нечетимото е `undefined`, както при цената и бройките. */
export function otTeglo(tekst: string): number | null | undefined {
  const gramove = otCyalo(tekst);

  return typeof gramove === 'number' && (gramove < 1 || gramove > TEGLO_DO)
    ? undefined
    : gramove;
}

/** Приема и запетая, и точка. Вторият знак е отказ, а не закръгляне. */
export function otRazmer(tekst: string): number | null | undefined {
  const izchisteno = tekst.replace(/\s/g, '');

  if (izchisteno === '') {
    return null;
  }

  if (!/^\d{1,9}([.,]\d)?$/.test(izchisteno)) {
    return undefined;
  }

  const santimetri = Number(izchisteno.replace(',', '.'));

  return santimetri > 0 && santimetri <= RAZMER_DO ? santimetri : undefined;
}

/** Грешките по поле, преди заявката: нечетимото би стигнало до сървъра като празно. */
export function greshkiVDostavkata(stoynosti: DostavkaVPoleta): Record<string, string> {
  const greshki: Record<string, string> = {};

  if (otTeglo(stoynosti.weightGrams) === undefined) {
    greshki['weightGrams'] = GRESHNO_TEGLO;
  }

  for (const pole of RAZMERI) {
    if (otRazmer(stoynosti[pole]) === undefined) {
      greshki[pole] = GRESHEN_RAZMER;
    }
  }

  return greshki;
}

/**
 * Доставката за записа, или `null`, когато не е пипана (Р214): страница, отворена от
 * сутринта, иначе би върнала старите числа.
 *
 * Пипано ли е едно поле, тръгват и четирите: `null` вътре значи „изчисти го“.
 */
export function dostavkaZaZapis(
  osnova: DostavkaVPoleta,
  stoynosti: DostavkaVPoleta,
): ProductShippingUpdate | null {
  if (POLETA.every((pole) => stoynosti[pole] === osnova[pole])) {
    return null;
  }

  return {
    weightGrams: otTeglo(stoynosti.weightGrams) ?? null,
    lengthCm: otRazmer(stoynosti.lengthCm) ?? null,
    widthCm: otRazmer(stoynosti.widthCm) ?? null,
    heightCm: otRazmer(stoynosti.heightCm) ?? null,
    shippingClassId: stoynosti.shippingClassId || null,
  };
}
