/**
 * „Данъци“ в полета и обратно (Р324): на екрана проценти („20“, „9,5“), в базата и в
 * договора — десетична дроб (`0.20`, `0.095`). Чисти функции, без React.
 */

/** Таванът: под сто процента, до две цифри след запетаята — `decimal(6,4)` на сървъра. */
export const PROCENT_DO = 99.99;

export const TEKST_PROCENT = 'Процентът е от 0 до 99,99, с до две цифри след запетаята.';

/**
 * „9,5“ → `0.095`; празното е `null`, нечетимото — `undefined`. Смята се в стотни от
 * процента, цяло число: `9.5 / 100` в двоична дроб е `0.09500000000000001`.
 */
export function procentVDrob(tekst: string): number | null | undefined {
  const izchisteno = tekst.replace(/\s/g, '').replace('%', '');

  if (izchisteno === '') {
    return null;
  }

  const sapadenie = /^(\d{1,2})(?:[.,](\d{1,2}))?$/.exec(izchisteno);

  if (sapadenie === null) {
    return undefined;
  }

  const stotni = Number(sapadenie[1]) * 100 + Number((sapadenie[2] ?? '').padEnd(2, '0'));

  return stotni / 10_000;
}

/** `0.095` → „9,5“, `0.2` → „20“: без излишни нули, със запетая. */
export function drobVProcent(drob: number): string {
  const stotni = Math.round(drob * 10_000);
  const cyalo = Math.trunc(stotni / 100);
  const ostatak = stotni % 100;

  if (ostatak === 0) {
    return String(cyalo);
  }

  return `${cyalo},${String(ostatak).padStart(2, '0').replace(/0$/, '')}`;
}

/** Грешката до полето или `undefined`. Празното също е грешка: ставка трябва да има. */
export function greshkaNaProcenta(tekst: string): string | undefined {
  const drob = procentVDrob(tekst);

  return drob === null || drob === undefined ? TEKST_PROCENT : undefined;
}

/** Видовете на фирмата, както ги казва екранът. */
export const VIDOVE_NA_FIRMATA = [
  { kod: 'Company', ime: 'Фирма (ЕООД, ООД, АД)' },
  { kod: 'SoleTrader', ime: 'Едноличен търговец (ЕТ)' },
] as const;

/** Ставката, която екранът предлага при избор на ЕТ (решение на задачата). */
export const STAVKA_ET = 0.15;

/**
 * Редът за „Добави година“: следващата след най-новата, с последните ставки; без
 * записи — текущата година с подразбирането.
 */
export function novaGodina(
  godini: readonly { year: number; legalForm: string; profitRate: number; dividendRate: number }[],
  tekushta: number,
): { year: number; legalForm: string; profitRate: number; dividendRate: number } {
  if (godini.length === 0) {
    return { year: tekushta, legalForm: 'Company', profitRate: 0.1, dividendRate: 0.05 };
  }

  const posledna = godini.reduce((nay, red) => (red.year > nay.year ? red : nay));

  return { ...posledna, year: Math.min(2100, posledna.year + 1) };
}
