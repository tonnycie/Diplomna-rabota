/**
 * Частта от адреса, която е еднаква за всички справки в „Анализи“
 * (задача „Анализи → Приходи“, Етап 1): периодът, сравнението, групирането и
 * видът на графиката, страницата.
 *
 * Всяка страница добавя своето (показател, продукти, подредба), а тези
 * функции четат и пишат общото. Пишещите са три, а не една, защото редът на
 * параметрите в адреса е договор: старите връзки към „Продукти“ трябва да
 * излизат буква по буква същите.
 *
 * Непозната стойност се чете като подразбирането: сгрешена буква в адреса не
 * бива да остави страницата празна. Подразбиранията не се пишат в адреса.
 *
 * Без нито един import, за да се проверява самостоятелно.
 */

/** Кодовете на периодите — същите като `ReportPreset` на сървъра. */
export const PERIODI = [
  'today',
  'yesterday',
  'week',
  'last-week',
  'month',
  'last-month',
  'quarter',
  'last-quarter',
  'year',
  'last-year',
  // „От началото“: без сравнение, но `sravnenie` остава в адреса и важи
  // отново, щом се избере друг период.
  'all',
  'custom',
] as const;

export type PeriodKod = (typeof PERIODI)[number];

export const SRAVNENIYA = ['year', 'period'] as const;
export type SravnenieKod = (typeof SRAVNENIYA)[number];

export const GRUPI = ['hour', 'day', 'week', 'month'] as const;
export type Grupa = (typeof GRUPI)[number];

export const VIDOVE = ['linii', 'stalbove'] as const;
export type VidNaGrafikata = (typeof VIDOVE)[number];

export interface ObshtAdres {
  period: PeriodKod;
  /** `гггг-мм-дд`; само при `custom`. */
  ot: string;
  do: string;
  sravnenie: SravnenieKod;
  /** Празно: сървърът решава по дължината на периода. */
  grupa: Grupa | '';
  vid: VidNaGrafikata;
  stranica: number;
}

export const OBSHTO_PODRAZBIRANE: ObshtAdres = {
  period: 'month',
  ot: '',
  do: '',
  sravnenie: 'year',
  grupa: '',
  vid: 'linii',
  stranica: 1,
};

const DATA = /^\d{4}-\d{2}-\d{2}$/;

export function edinOt<T extends string>(stoynost: string | null, poznati: readonly T[], podrazbirane: T): T {
  return stoynost !== null && (poznati as readonly string[]).includes(stoynost)
    ? (stoynost as T)
    : podrazbirane;
}

export function prochetiObshtoto(parametri: URLSearchParams): ObshtAdres {
  const period = edinOt(parametri.get('period'), PERIODI, OBSHTO_PODRAZBIRANE.period);
  const ot = parametri.get('ot') ?? '';
  const doKoga = parametri.get('do') ?? '';
  const imaDati = DATA.test(ot) && DATA.test(doKoga);
  const stranica = Number.parseInt(parametri.get('stranica') ?? '', 10);

  return {
    // „Персонален“ без две дати не е период: тогава важи подразбирането.
    period: period === 'custom' && !imaDati ? OBSHTO_PODRAZBIRANE.period : period,
    ot: period === 'custom' && imaDati ? ot : '',
    do: period === 'custom' && imaDati ? doKoga : '',
    sravnenie: edinOt(parametri.get('sravnenie'), SRAVNENIYA, OBSHTO_PODRAZBIRANE.sravnenie),
    grupa: edinOt<Grupa | ''>(parametri.get('grupa'), GRUPI, ''),
    vid: edinOt(parametri.get('vid'), VIDOVE, OBSHTO_PODRAZBIRANE.vid),
    stranica: Number.isFinite(stranica) && stranica >= 1 ? stranica : 1,
  };
}

/** Периодът и сравнението: първите параметри в адреса. */
export function napishiPerioda(adres: ObshtAdres, parametri: URLSearchParams): void {
  if (adres.period !== OBSHTO_PODRAZBIRANE.period) {
    parametri.set('period', adres.period);
  }

  if (adres.period === 'custom' && adres.ot && adres.do) {
    parametri.set('ot', adres.ot);
    parametri.set('do', adres.do);
  }

  if (adres.sravnenie !== OBSHTO_PODRAZBIRANE.sravnenie) {
    parametri.set('sravnenie', adres.sravnenie);
  }
}

/** Групирането и видът на графиката. */
export function napishiGrafikata(adres: ObshtAdres, parametri: URLSearchParams): void {
  if (adres.grupa) {
    parametri.set('grupa', adres.grupa);
  }

  if (adres.vid !== OBSHTO_PODRAZBIRANE.vid) {
    parametri.set('vid', adres.vid);
  }
}

/** Страницата: последният параметър. */
export function napishiStranicata(adres: ObshtAdres, parametri: URLSearchParams): void {
  if (adres.stranica > 1) {
    parametri.set('stranica', String(adres.stranica));
  }
}

/** Пътят и заявката заедно; без заявка — само пътят. */
export function sPat(pat: string, parametri: URLSearchParams): string {
  const zapitvane = parametri.toString();

  return zapitvane ? `${pat}?${zapitvane}` : pat;
}

/** Периодът към сървъра: `preset`, а при `custom` и двете дати, после `compare`. */
export function periodZaSarvara(adres: ObshtAdres, parametri: URLSearchParams): void {
  parametri.set('preset', adres.period);

  if (adres.period === 'custom') {
    parametri.set('from', adres.ot);
    parametri.set('to', adres.do);
  }

  parametri.set('compare', adres.sravnenie);
}

/** Поисканото групиране към сървъра, ако има такова. */
export function grupaZaSarvara(adres: ObshtAdres, parametri: URLSearchParams): void {
  if (adres.grupa) {
    parametri.set('group', adres.grupa);
  }
}
