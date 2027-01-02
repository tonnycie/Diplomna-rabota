/**
 * Изборът в „Анализи → Продукти“ живее в адреса, за да издържа опресняване,
 * „Назад“ и изпращане на връзка:
 * `/analizi/produkti?period=custom&ot=2026-12-01&do=2026-12-30&produkti=a,b`.
 *
 * Общото за всички справки (период, сравнение, групиране, вид, страница) е в
 * `adresNaSpravkite.ts`; тук са показателят, продуктите, търсенето и
 * подредбата. Редът на параметрите е старият: връзките не се сменят.
 *
 * Непозната стойност се чете като подразбирането: сгрешена буква в адреса не
 * бива да остави страницата празна. Подразбиранията не се пишат в адреса.
 */

import {
  OBSHTO_PODRAZBIRANE,
  edinOt,
  grupaZaSarvara,
  napishiGrafikata,
  napishiPerioda,
  napishiStranicata,
  periodZaSarvara,
  prochetiObshtoto,
  sPat,
} from './adresNaSpravkite';
import type { ObshtAdres } from './adresNaSpravkite';

export { GRUPI, PERIODI, SRAVNENIYA, VIDOVE } from './adresNaSpravkite';
export type { Grupa, PeriodKod, SravnenieKod, VidNaGrafikata } from './adresNaSpravkite';

export const ANALIZI_PRODUKTI = '/analizi/produkti';

export const POKAZATELI = ['items', 'net', 'orders'] as const;
export type Pokazatel = (typeof POKAZATELI)[number];

export const PODREDBI = ['items', 'net', 'orders', 'name', 'sku', 'stock'] as const;
export type Podredba = (typeof PODREDBI)[number];

export const MAKS_PRODUKTI = 5;

export interface AnaliziAdres extends ObshtAdres {
  pokazatel: Pokazatel;
  produkti: string[];
  tarsene: string;
  podredba: Podredba;
  posoka: 'asc' | 'desc';
}

export const PODRAZBIRANE: AnaliziAdres = {
  ...OBSHTO_PODRAZBIRANE,
  pokazatel: 'items',
  produkti: [],
  tarsene: '',
  podredba: 'items',
  posoka: 'desc',
};

const ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

export function prochetiAnalizite(parametri: URLSearchParams): AnaliziAdres {
  const produkti = (parametri.get('produkti') ?? '')
    .split(',')
    .map((id) => id.trim())
    .filter((id) => ID.test(id))
    .filter((id, index, vsichki) => vsichki.indexOf(id) === index)
    .slice(0, MAKS_PRODUKTI);

  return {
    ...prochetiObshtoto(parametri),
    pokazatel: edinOt(parametri.get('pokazatel'), POKAZATELI, PODRAZBIRANE.pokazatel),
    produkti,
    tarsene: produkti.length > 0 ? '' : (parametri.get('tarsene') ?? '').trim().slice(0, 100),
    podredba: edinOt(parametri.get('podredba'), PODREDBI, PODRAZBIRANE.podredba),
    posoka: parametri.get('posoka') === 'asc' ? 'asc' : 'desc',
  };
}

/** Целият адрес наведнъж. Подразбиранията не се пишат. */
export function napishiAnalizite(adres: AnaliziAdres): string {
  const parametri = new URLSearchParams();

  napishiPerioda(adres, parametri);

  if (adres.pokazatel !== PODRAZBIRANE.pokazatel) {
    parametri.set('pokazatel', adres.pokazatel);
  }

  napishiGrafikata(adres, parametri);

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

  napishiStranicata(adres, parametri);

  return sPat(ANALIZI_PRODUKTI, parametri);
}

/** Филтърът на продуктите към сървъра: избраните, иначе търсенето. */
export function filtarZaSarvara(adres: AnaliziAdres, parametri: URLSearchParams): void {
  for (const id of adres.produkti) {
    parametri.append('productIds', id);
  }

  if (adres.produkti.length === 0 && adres.tarsene) {
    parametri.set('q', adres.tarsene);
  }
}

/**
 * Параметрите към сървъра — общи за заявките. Подредбата и страницата
 * се добавят само там, където се приемат.
 */
export function zaSarvara(
  adres: AnaliziAdres,
  dopalnitelno: { grupa?: boolean; podredba?: boolean; stranica?: number; pageSize?: number } = {},
): string {
  const parametri = new URLSearchParams();

  periodZaSarvara(adres, parametri);
  filtarZaSarvara(adres, parametri);

  if (dopalnitelno.grupa) {
    grupaZaSarvara(adres, parametri);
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
