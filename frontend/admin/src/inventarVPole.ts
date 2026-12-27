/** „Инвентар“ в полета и обратно. Чисти функции, само с един импорт на тип. */
import type { ProductInventory, ProductInventoryUpdate } from './api/produkti';

/** Деветте полета, както стоят във формата. Имената са тези от сървъра. */
export interface InventarVPoleta {
  sku: string;
  gtin: string;
  mpn: string;
  trackStock: boolean;
  onShelf: string;
  reason: string;
  lowStockThreshold: string;
  stockStatus: string;
  expectedOn: string;
}

export const V_NALICHNOST = 'InStock';
export const IZCHERPAN = 'OutOfStock';

/** `null` е нов продукт или продукт с няколко варианта: няма какво да се покаже. */
export function inventarOtZapisa(zapis: ProductInventory | null): InventarVPoleta {
  return {
    sku: zapis?.sku ?? '',
    gtin: zapis?.gtin ?? '',
    mpn: zapis?.mpn ?? '',
    trackStock: zapis?.trackStock ?? true,
    onShelf: zapis?.onShelf?.toString() ?? '',
    reason: '',
    lowStockThreshold: zapis?.lowStockThreshold?.toString() ?? '',
    stockStatus: zapis?.stockStatus ?? IZCHERPAN,
    expectedOn: zapis?.expectedOn ?? '',
  };
}

/**
 * Празното е `null`, а нечетимото е `undefined`, както при цената. `Number()` сам би
 * приел „1e3“ и „3.0“ за бройки.
 */
export function otCyalo(tekst: string): number | null | undefined {
  const izchisteno = tekst.replace(/\s/g, '');

  if (izchisteno === '') {
    return null;
  }

  return /^\d{1,9}$/.test(izchisteno) ? Number(izchisteno) : undefined;
}

export function kolichestvotoESmeneno(
  osnova: InventarVPoleta,
  stoynosti: InventarVPoleta,
): boolean {
  return stoynosti.trackStock && stoynosti.onShelf !== osnova.onShelf;
}

export function inventaratESmenen(osnova: InventarVPoleta, stoynosti: InventarVPoleta): boolean {
  return (
    [
      'sku',
      'gtin',
      'mpn',
      'trackStock',
      'onShelf',
      'reason',
      'lowStockThreshold',
      'stockStatus',
      'expectedOn',
    ] as const
  ).some((pole) => stoynosti[pole] !== osnova[pole]);
}

/**
 * Какво сменя отметката „Следи количеството“.
 *
 * Скритите полета се връщат, каквито са записани: иначе поле, което не се вижда, държи
 * страницата „променена“. Статусът при махане започва от „Изчерпан“, за да не тръгне
 * продажба без броене от само себе си (И3); ако следене и преди не е имало, остава
 * записаният.
 */
export function smeniSledeneto(
  osnova: InventarVPoleta,
  trackStock: boolean,
): Partial<InventarVPoleta> {
  return {
    trackStock,
    onShelf: osnova.onShelf,
    reason: '',
    lowStockThreshold: osnova.lowStockThreshold,
    stockStatus: osnova.trackStock && !trackStock ? IZCHERPAN : osnova.stockStatus,
  };
}

/**
 * Инвентарът за записа, или `null`, когато не е пипан (Р208): страница, отворена от
 * сутринта, иначе би върнала старите числа.
 *
 * Непипаното количество също е `null`. `vidyano` е рафтът от мига, в който човекът е
 * започнал да пише: сървърът отказва, ако междувременно е станал друг (Р205).
 */
export function inventarZaZapis(
  osnova: InventarVPoleta,
  stoynosti: InventarVPoleta,
  vidyano: number | null,
): ProductInventoryUpdate | null {
  if (!inventaratESmenen(osnova, stoynosti)) {
    return null;
  }

  const smeneno = kolichestvotoESmeneno(osnova, stoynosti);

  // Включеното сега следене няма какво да сверява и не иска причина.
  const prebroyavane = smeneno && osnova.trackStock;

  return {
    sku: stoynosti.sku || null,
    gtin: stoynosti.gtin || null,
    mpn: stoynosti.mpn || null,
    trackStock: stoynosti.trackStock,
    onShelf: smeneno ? (otCyalo(stoynosti.onShelf) ?? null) : null,
    seenOnShelf: prebroyavane ? vidyano : null,
    reason: prebroyavane ? stoynosti.reason || null : null,
    lowStockThreshold: otCyalo(stoynosti.lowStockThreshold) ?? null,
    stockStatus: stoynosti.stockStatus,
    expectedOn: stoynosti.expectedOn || null,
  };
}
