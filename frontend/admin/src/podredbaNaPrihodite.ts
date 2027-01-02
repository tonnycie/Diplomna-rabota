/**
 * Подредбата и страниците на таблицата „Приходи“ — в браузъра, върху вече
 * получените редове (задача „Анализи → Приходи“, Етап 5). Над година екранът е
 * по седмица или месец, затова редовете са до 366 и при 10 години, и „От
 * началото“: втора заявка за страница не трябва.
 *
 * Правилото за равенство е същото като на сървъра
 * (`RevenueReportSortFields.Podredi`): при равни числа по-новата дата е
 * първа, в двете посоки. Така файлът и екранът са в един ред.
 *
 * Пари тук не се събират: сборният ред е `totals` от сървъра.
 * Без нито един import, за да се проверява самостоятелно.
 */

export type PoleNaPrihodite =
  | 'date'
  | 'orders'
  | 'gross'
  | 'returns'
  | 'coupons'
  | 'net'
  | 'vat'
  | 'shipping'
  | 'total';

export interface RedNaPrihodite {
  start: string;
  end: string;
  hour: number | null;
  orders: number;
  gross: number;
  returns: number;
  coupons: number;
  net: number;
  vat: number;
  shipping: number;
  total: number;
}

function poData(a: RedNaPrihodite, b: RedNaPrihodite): number {
  if (a.start !== b.start) {
    return a.start < b.start ? -1 : 1;
  }

  return (a.hour ?? 0) - (b.hour ?? 0);
}

export function podrediPrihodite<T extends RedNaPrihodite>(
  redove: readonly T[],
  pole: PoleNaPrihodite,
  nizhodyashto: boolean,
): T[] {
  return [...redove].sort((a, b) => {
    if (pole === 'date') {
      return nizhodyashto ? -poData(a, b) : poData(a, b);
    }

    const chislo = a[pole] - b[pole];

    if (chislo !== 0) {
      return nizhodyashto ? -chislo : chislo;
    }

    return -poData(a, b);
  });
}

/** Редовете на една страница; страница след последната дава последната. */
export function stranicaOtRedovete<T>(redove: readonly T[], stranica: number, naStranica: number): T[] {
  const posledna = Math.max(1, Math.ceil(redove.length / naStranica));
  const tazi = Math.min(Math.max(1, stranica), posledna);

  return redove.slice((tazi - 1) * naStranica, tazi * naStranica);
}
