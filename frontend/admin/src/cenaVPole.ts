/** Цената в текстово поле и обратно. Чисти функции, без нито един import. */

/** Нулата е продукт без въведена цена (чернова), затова полето е празно. */
export function kamPole(cena: number | null): string {
  return cena ? cena.toFixed(2) : '';
}

/**
 * Празното е `null`, а нечетимото е `undefined`: първото е решение на човека,
 * второто се казва до полето и не се праща. `Number()` сам би приел „1e5“ и
 * „0x10“ за цена.
 */
export function otPole(tekst: string): number | null | undefined {
  const izchisteno = tekst.replace(/\s/g, '');

  if (izchisteno === '') {
    return null;
  }

  return /^\d{1,9}([.,]\d{1,2})?$/.test(izchisteno)
    ? Number(izchisteno.replace(',', '.'))
    : undefined;
}

/** Четирите полета, както стоят във формата. Имената са тези от сървъра. */
export interface CeniVPoleta {
  price: string;
  salePrice: string;
  saleFrom: string;
  saleTo: string;
}

export interface CenaZaZapis {
  price: number | null;
  salePrice: number | null;
  saleFrom: string | null;
  saleTo: string | null;
}

export function cenataESmenena(osnova: CeniVPoleta, stoynosti: CeniVPoleta): boolean {
  return (['price', 'salePrice', 'saleFrom', 'saleTo'] as const).some(
    (pole) => stoynosti[pole] !== osnova[pole],
  );
}

/**
 * Цената за записа, или `null`, когато не е пипана: инак страница, отворена от
 * сутринта, би върнала старата цена (Р201).
 *
 * Изчистена промоционална цена маха и записания период. Ако датите са пипани,
 * минават, каквито са, и сървърът казва, че им липсва цена.
 */
export function cenaZaZapis(osnova: CeniVPoleta, stoynosti: CeniVPoleta): CenaZaZapis | null {
  if (!cenataESmenena(osnova, stoynosti)) {
    return null;
  }

  const salePrice = otPole(stoynosti.salePrice) ?? null;
  const datiteSaPipani =
    stoynosti.saleFrom !== osnova.saleFrom || stoynosti.saleTo !== osnova.saleTo;
  const sPeriod = salePrice !== null || datiteSaPipani;

  return {
    price: otPole(stoynosti.price) ?? null,
    salePrice,
    saleFrom: sPeriod ? stoynosti.saleFrom || null : null,
    saleTo: sPeriod ? stoynosti.saleTo || null : null,
  };
}
