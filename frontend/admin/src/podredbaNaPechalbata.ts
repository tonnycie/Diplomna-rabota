/**
 * Подредбата на таблицата „Печалба“ — в браузъра, върху вече получените
 * редове, със същото правило като на сървъра (`ProfitReportSortFields.Podredi`):
 * при равни числа по-новата дата е първа, в двете посоки. Така файлът и
 * екранът са в един ред. Отрицателната печалба се подрежда като число.
 *
 * Пари тук не се събират: сборният ред е `totals` от сървъра.
 * Без нито един import, за да се проверява самостоятелно.
 */

export type PoleNaPechalbata =
  | 'date'
  | 'orders'
  | 'net'
  | 'netWithoutCost'
  | 'shipping'
  | 'cost'
  | 'courier'
  | 'profit';

export interface RedNaPechalbata {
  start: string;
  end: string;
  hour: number | null;
  orders: number;
  net: number;
  netWithoutCost: number;
  shipping: number;
  cost: number;
  courier: number;
  profit: number;
}

function poData(a: RedNaPechalbata, b: RedNaPechalbata): number {
  if (a.start !== b.start) {
    return a.start < b.start ? -1 : 1;
  }

  return (a.hour ?? 0) - (b.hour ?? 0);
}

export function podrediPechalbata<T extends RedNaPechalbata>(
  redove: readonly T[],
  pole: PoleNaPechalbata,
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
