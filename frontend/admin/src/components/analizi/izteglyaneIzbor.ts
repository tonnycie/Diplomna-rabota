/**
 * Изборът в прозореца „Изтегляне“ — чисти функции без нито един import, за да
 * се проверяват самостоятелно: запомненият избор, обобщението под колоните,
 * видът на реда и границата на PDF по него.
 */

export const FORMATI_ZA_IZTEGLYANE = ['xlsx', 'csv', 'pdf'] as const;
export type FormatZaIzteglyane = (typeof FORMATI_ZA_IZTEGLYANE)[number];

/** Същата граница като на сървъра (`ReportPdfLimit`). */
export const MAKS_REDOVE_ZA_PDF = 5000;

export interface KolonaZaIzteglyane {
  klyuch: string;
  /** Името от таблицата. */
  ime: string;
  /** Първата колона (дата, заглавие) е винаги във файла. */
  zadalzhitelna: boolean;
}

export interface IzborZaIzteglyane {
  format: FormatZaIzteglyane;
  /** В реда на таблицата, със задължителните. */
  koloni: string[];
}

const IMENA_NA_FORMATITE: Record<FormatZaIzteglyane, string> = {
  xlsx: 'Excel',
  csv: 'CSV',
  pdf: 'PDF',
};

function eFormat(stoynost: unknown): stoynost is FormatZaIzteglyane {
  return typeof stoynost === 'string' && (FORMATI_ZA_IZTEGLYANE as readonly string[]).includes(stoynost);
}

/**
 * Изборът при отваряне. Първия път — Excel и видимите колони. Запомненото
 * важи, доколкото е разбираемо: непознат формат или колона се пренебрегват,
 * задължителната е винаги вътре, а PDF над границата става Excel.
 */
export function izborSlediVchitane(
  zapis: string | null,
  koloni: readonly KolonaZaIzteglyane[],
  vidimi: readonly string[],
  pdfZabranen: boolean,
): IzborZaIzteglyane {
  const klyuchove = koloni.map((kolona) => kolona.klyuch);
  const zadalzhitelni = koloni.filter((kolona) => kolona.zadalzhitelna).map((kolona) => kolona.klyuch);
  const podrazbirane: IzborZaIzteglyane = {
    format: 'xlsx',
    koloni: klyuchove.filter((klyuch) => vidimi.includes(klyuch) || zadalzhitelni.includes(klyuch)),
  };

  let surov: unknown;

  try {
    surov = JSON.parse(zapis ?? 'null');
  } catch {
    return podrazbirane;
  }

  if (typeof surov !== 'object' || surov === null) {
    return podrazbirane;
  }

  const obekt = surov as { format?: unknown; koloni?: unknown };
  const format = eFormat(obekt.format) && !(obekt.format === 'pdf' && pdfZabranen) ? obekt.format : 'xlsx';
  const zapisani = Array.isArray(obekt.koloni)
    ? obekt.koloni.filter((klyuch): klyuch is string => typeof klyuch === 'string' && klyuchove.includes(klyuch))
    : null;

  return {
    format,
    koloni: zapisani === null
      ? podrazbirane.koloni
      : klyuchove.filter((klyuch) => zapisani.includes(klyuch) || zadalzhitelni.includes(klyuch)),
  };
}

// --- Видът на реда (задача „Анализи → От началото“, Етап 4) -------------------

/** Един позволен вид ред във файла — данните са от `fileGroups` на сървъра. */
export interface VidRed {
  klyuch: 'hour' | 'day' | 'week' | 'month';
  /** „Час“, „Ден“, „Седмица“, „Месец“. */
  ime: string;
  broy: number;
  /** Заглавието на първата колона при този вид: „Дата“, „Седмица“… */
  parvaKolona: string;
}

/** „Ден · 731 реда“, „Месец · 1 ред“ — с правилното единствено число. */
export function tekstNaVidRed(vid: VidRed): string {
  return `${vid.ime} · ${vid.broy} ${vid.broy === 1 ? 'ред' : 'реда'}`;
}

/**
 * Видът при отваряне: подразбираният, ако е позволен, иначе първият. Без
 * видове („Продукти“) — `null`. Не се помни между отварянията (Р276): зависи
 * от периода.
 */
export function nachalenVidRed(
  vidove: readonly VidRed[] | undefined,
  podrazbiran: VidRed['klyuch'] | undefined,
): VidRed['klyuch'] | null {
  const vid = vidove?.find((nyakoy) => nyakoy.klyuch === podrazbiran) ?? vidove?.[0];

  return vid ? vid.klyuch : null;
}

/** Колко реда влизат във файла: на избрания вид, а без видове — общият брой. */
export function broyZaVida(
  vidove: readonly VidRed[] | undefined,
  klyuch: VidRed['klyuch'] | null,
  broyBezVidove: number,
): number {
  return vidove?.find((vid) => vid.klyuch === klyuch)?.broy ?? broyBezVidove;
}

/** PDF се проверява по избрания вид: над границата не се предлага. */
export function pdfZabranenZa(broy: number): boolean {
  return broy > MAKS_REDOVE_ZA_PDF;
}

/** Форматът след смяна на вида: избран PDF, който вече е над границата, става Excel. */
export function formatSledSmyanaNaVida(format: FormatZaIzteglyane, novBroy: number): FormatZaIzteglyane {
  return format === 'pdf' && pdfZabranenZa(novBroy) ? 'xlsx' : format;
}

/**
 * Защо PDF не се предлага. С избор на вид ред изходът е „по-едри редове“; в
 * „Продукти“ — по-кратък период, както досега.
 */
export function tekstZaZabranenPdf(broy: number, sVidRed: boolean): string {
  return sVidRed
    ? `PDF се прави до ${MAKS_REDOVE_ZA_PDF} реда, а тук са ${broy}. Избери Excel или по-едри редове.`
    : `PDF се прави до ${MAKS_REDOVE_ZA_PDF} реда, а тук са ${broy}. Избери Excel или по-кратък период.`;
}

/** „Excel · 30 реда · 9 колони · 1–30 дек. 2026“ — с правилното единствено число. */
export function obobshtenieNaIzbora(
  format: FormatZaIzteglyane,
  redove: number,
  koloni: number,
  periodTekst: string,
): string {
  return [
    IMENA_NA_FORMATITE[format],
    `${redove} ${redove === 1 ? 'ред' : 'реда'}`,
    `${koloni} ${koloni === 1 ? 'колона' : 'колони'}`,
    periodTekst,
  ].join(' · ');
}
