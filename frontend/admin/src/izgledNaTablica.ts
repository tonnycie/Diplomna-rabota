/**
 * Изгледът на таблица в панела: кои колони се виждат и по колко реда има на
 * страница (Р172).
 *
 * Четенето на записа, проверката на числото и сливането с подразбиранията са
 * чисти функции и файлът е без нито един import, за да се проверява
 * самостоятелно. Самото хранилище е в `hooks/useIzgled.ts`.
 */

/**
 * Границите на сървъра (`CatalogLimits.RedoveNaStranicaVPanela`): извън тях
 * отговорът е 400 и таблицата остава празна.
 */
export const NAY_MALKO_REDOVE = 1;
export const NAY_MNOGO_REDOVE = 200;

export interface TableView {
  /** Изрично да или не за всяка колона, която може да се скрие. */
  columns: Record<string, boolean>;
  pageSize: number;
}

/** Изгледът, преди служителят да е избирал. */
export function podrazbiranIzgled(
  koloni: readonly { key: string; visible: boolean }[],
  pageSize: number,
): TableView {
  return {
    columns: Object.fromEntries(koloni.map((kolona) => [kolona.key, kolona.visible])),
    pageSize,
  };
}

function eBroyRedove(stoynost: unknown): stoynost is number {
  return (
    Number.isInteger(stoynost)
    && (stoynost as number) >= NAY_MALKO_REDOVE
    && (stoynost as number) <= NAY_MNOGO_REDOVE
  );
}

/** Само цифри: `Number` приема и „1e2“, и „0x10“, а празното прави нула. */
function samoCifri(tekst: string): number | null {
  const izchisteno = tekst.trim();

  return /^\d+$/.test(izchisteno) ? Number(izchisteno) : null;
}

/** Написаното в полето като число, или `null`, ако не е цяло в границите. */
export function razchetiBroy(tekst: string): number | null {
  const chislo = samoCifri(tekst);

  return eBroyRedove(chislo) ? chislo : null;
}

/** „Редове на страница“ под таблицата в „Анализи“ (Р278). */
export const OPCII_ZA_REDOVE = [25, 50, 75, 100] as const;

/**
 * Опциите на падащото меню: 25, 50, 75, 100, а ако от трите точки е избрано
 * друго число (40), и то — на мястото си по ред. Иначе менюто би показало
 * число, което не е избраното.
 */
export function opciiZaRedove(tekusht: number): number[] {
  const opcii: number[] = [...OPCII_ZA_REDOVE];

  if (!opcii.includes(tekusht)) {
    opcii.push(tekusht);
  }

  return opcii.sort((a, b) => a - b);
}

/**
 * Написаната страница, или `null`, ако не е страница (Р174). Число след
 * последната отваря последната: „9“ при седем страници значи „накрая“.
 */
export function razchetiStranica(tekst: string, stranici: number): number | null {
  const chislo = samoCifri(tekst);

  return chislo === null || chislo < 1 ? null : Math.min(chislo, stranici);
}

function katoObekt(stoynost: unknown): Record<string, unknown> {
  return typeof stoynost === 'object' && stoynost !== null
    ? (stoynost as Record<string, unknown>)
    : {};
}

/**
 * Слива записа с подразбиранията, поле по поле.
 *
 * Обхождат се колоните на ЕКРАНА, не на записа: липсващ ключ значи
 * подразбирането, а непознат се пропуска. Така колона, добавена по-късно, се
 * появява и при служител със стар запис.
 */
export function prochetiIzgled(surov: string | null, podrazbiran: TableView): TableView {
  let zapis: Record<string, unknown>;

  try {
    zapis = katoObekt(JSON.parse(surov ?? 'null'));
  } catch {
    return podrazbiran;
  }

  const zapisani = katoObekt(zapis.columns);

  const columns = Object.fromEntries(
    Object.entries(podrazbiran.columns).map(([klyuch, vidima]) => {
      const zapisana = zapisani[klyuch];

      return [klyuch, typeof zapisana === 'boolean' ? zapisana : vidima];
    }),
  );

  return {
    columns,
    pageSize: eBroyRedove(zapis.pageSize) ? zapis.pageSize : podrazbiran.pageSize,
  };
}
