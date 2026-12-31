/**
 * Изборът в „Анализи → Продукти“ живее в адреса, за да издържа опресняване,
 * „Назад“ и изпращане на връзка:
 * `/analizi/produkti?period=custom&ot=2026-12-01&do=2026-12-30&produkti=a,b`.
 *
 * Непозната стойност се чете като подразбирането: сгрешена буква в адреса не
 * бива да остави страницата празна. Подразбиранията не се пишат в адреса.
 *
 * Без нито един import, за да се проверява самостоятелно (като
 * `adresNaProduktite.ts`).
 */

export const ANALIZI_PRODUKTI = '/analizi/produkti';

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
  'custom',
] as const;

export type PeriodKod = (typeof PERIODI)[number];

export const SRAVNENIYA = ['year', 'period'] as const;
export type SravnenieKod = (typeof SRAVNENIYA)[number];

export const POKAZATELI = ['items', 'net', 'orders'] as const;
export type Pokazatel = (typeof POKAZATELI)[number];

export const GRUPI = ['hour', 'day', 'week', 'month'] as const;
export type Grupa = (typeof GRUPI)[number];

export const VIDOVE = ['linii', 'stalbove'] as const;
export type VidNaGrafikata = (typeof VIDOVE)[number];

export const PODREDBI = ['items', 'net', 'orders', 'name', 'sku', 'stock'] as const;
export type Podredba = (typeof PODREDBI)[number];

export const MAKS_PRODUKTI = 5;

export interface AnaliziAdres {
  period: PeriodKod;
  /** `гггг-мм-дд`; само при `custom`. */
  ot: string;
  do: string;
  sravnenie: SravnenieKod;
  pokazatel: Pokazatel;
  /** Празно: сървърът решава по дължината на периода. */
  grupa: Grupa | '';
  vid: VidNaGrafikata;
  produkti: string[];
  tarsene: string;
  podredba: Podredba;
  posoka: 'asc' | 'desc';
  stranica: number;
}

export const PODRAZBIRANE: AnaliziAdres = {
  period: 'month',
  ot: '',
  do: '',
  sravnenie: 'year',
  pokazatel: 'items',
  grupa: '',
  vid: 'linii',
  produkti: [],
  tarsene: '',
  podredba: 'items',
  posoka: 'desc',
  stranica: 1,
};

const DATA = /^\d{4}-\d{2}-\d{2}$/;
const ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

function edinOt<T extends string>(stoynost: string | null, poznati: readonly T[], podrazbirane: T): T {
  return stoynost !== null && (poznati as readonly string[]).includes(stoynost)
    ? (stoynost as T)
    : podrazbirane;
}

export function prochetiAnalizite(parametri: URLSearchParams): AnaliziAdres {
  const period = edinOt(parametri.get('period'), PERIODI, PODRAZBIRANE.period);
  const ot = parametri.get('ot') ?? '';
  const doKoga = parametri.get('do') ?? '';
  const imaDati = DATA.test(ot) && DATA.test(doKoga);
  const stranica = Number.parseInt(parametri.get('stranica') ?? '', 10);

  const produkti = (parametri.get('produkti') ?? '')
    .split(',')
    .map((id) => id.trim())
    .filter((id) => ID.test(id))
    .filter((id, index, vsichki) => vsichki.indexOf(id) === index)
    .slice(0, MAKS_PRODUKTI);

  return {
    // „Персонален“ без две дати не е период: тогава важи подразбирането.
    period: period === 'custom' && !imaDati ? PODRAZBIRANE.period : period,
    ot: period === 'custom' && imaDati ? ot : '',
    do: period === 'custom' && imaDati ? doKoga : '',
    sravnenie: edinOt(parametri.get('sravnenie'), SRAVNENIYA, PODRAZBIRANE.sravnenie),
    pokazatel: edinOt(parametri.get('pokazatel'), POKAZATELI, PODRAZBIRANE.pokazatel),
    grupa: edinOt<Grupa | ''>(parametri.get('grupa'), GRUPI, ''),
    vid: edinOt(parametri.get('vid'), VIDOVE, PODRAZBIRANE.vid),
    produkti,
    tarsene: produkti.length > 0 ? '' : (parametri.get('tarsene') ?? '').trim().slice(0, 100),
    podredba: edinOt(parametri.get('podredba'), PODREDBI, PODRAZBIRANE.podredba),
    posoka: parametri.get('posoka') === 'asc' ? 'asc' : 'desc',
    stranica: Number.isFinite(stranica) && stranica >= 1 ? stranica : 1,
  };
}

/** Целият адрес наведнъж. Подразбиранията не се пишат. */
export function napishiAnalizite(adres: AnaliziAdres): string {
  const parametri = new URLSearchParams();

  if (adres.period !== PODRAZBIRANE.period) {
    parametri.set('period', adres.period);
  }

  if (adres.period === 'custom' && adres.ot && adres.do) {
    parametri.set('ot', adres.ot);
    parametri.set('do', adres.do);
  }

  if (adres.sravnenie !== PODRAZBIRANE.sravnenie) {
    parametri.set('sravnenie', adres.sravnenie);
  }

  if (adres.pokazatel !== PODRAZBIRANE.pokazatel) {
    parametri.set('pokazatel', adres.pokazatel);
  }

  if (adres.grupa) {
    parametri.set('grupa', adres.grupa);
  }

  if (adres.vid !== PODRAZBIRANE.vid) {
    parametri.set('vid', adres.vid);
  }

  if (adres.produkti.length > 0) {
    parametri.set('produkti', adres.produkti.join(','));
  } else if (adres.tarsene) {
    parametri.set('tarsene', adres.tarsene);
  }

  if (adres.podredba !== PODRAZBIRANE.podredba) {
    parametri.set('podredba', adres.podredba);
  }

  if (adres.posoka !== PODRAZBIRANE.posoka) {
    parametri.set('posoka', adres.posoka);
  }

  if (adres.stranica > 1) {
    parametri.set('stranica', String(adres.stranica));
  }

  const zapitvane = parametri.toString();

  return zapitvane ? `${ANALIZI_PRODUKTI}?${zapitvane}` : ANALIZI_PRODUKTI;
}

/**
 * Параметрите към сървъра — общи за трите заявки. Подредбата и страницата
 * се добавят само там, където се приемат.
 */
export function zaSarvara(
  adres: AnaliziAdres,
  dopalnitelno: { grupa?: boolean; podredba?: boolean; stranica?: number; pageSize?: number } = {},
): string {
  const parametri = new URLSearchParams();

  parametri.set('preset', adres.period);

  if (adres.period === 'custom') {
    parametri.set('from', adres.ot);
    parametri.set('to', adres.do);
  }

  parametri.set('compare', adres.sravnenie);

  for (const id of adres.produkti) {
    parametri.append('productIds', id);
  }

  if (adres.produkti.length === 0 && adres.tarsene) {
    parametri.set('q', adres.tarsene);
  }

  if (dopalnitelno.grupa && adres.grupa) {
    parametri.set('group', adres.grupa);
  }

  if (dopalnitelno.podredba) {
    parametri.set('sort', adres.podredba);
    parametri.set('desc', String(adres.posoka === 'desc'));
  }

  if (dopalnitelno.stranica !== undefined) {
    parametri.set('page', String(dopalnitelno.stranica));
  }

  if (dopalnitelno.pageSize !== undefined) {
    parametri.set('pageSize', String(dopalnitelno.pageSize));
  }

  return parametri.toString();
}
