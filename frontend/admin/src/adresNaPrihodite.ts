/**
 * Изборът в „Анализи → Приходи“ живее в адреса, по образеца на „Продукти“:
 * общата част (`adresNaSpravkite.ts`) плюс показателят, подредбата и
 * посоката: `/analizi/prihodi?period=custom&ot=2021-12-01&do=2021-12-30&pokazatel=net`.
 *
 * Непозната стойност се чете като подразбирането; подразбиранията не се пишат.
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

export const ANALIZI_PRIHODI = '/analizi/prihodi';

/** Седемте карти — показателят на графиката. */
export const POKAZATELI_NA_PRIHODITE = ['gross', 'returns', 'coupons', 'net', 'vat', 'shipping', 'total'] as const;
export type PokazatelNaPrihodite = (typeof POKAZATELI_NA_PRIHODITE)[number];

/** Колоните, по които се подрежда: датата и осемте числа. */
export const PODREDBI_NA_PRIHODITE = ['date', 'orders', ...POKAZATELI_NA_PRIHODITE] as const;
export type PodredbaNaPrihodite = (typeof PODREDBI_NA_PRIHODITE)[number];

export interface PrihodiAdres extends ObshtAdres {
  pokazatel: PokazatelNaPrihodite;
  podredba: PodredbaNaPrihodite;
  posoka: 'asc' | 'desc';
}

export const PODRAZBIRANE_NA_PRIHODITE: PrihodiAdres = {
  ...OBSHTO_PODRAZBIRANE,
  pokazatel: 'gross',
  podredba: 'date',
  posoka: 'desc',
};

export function prochetiPrihodite(parametri: URLSearchParams): PrihodiAdres {
  return {
    ...prochetiObshtoto(parametri),
    pokazatel: edinOt(parametri.get('pokazatel'), POKAZATELI_NA_PRIHODITE, PODRAZBIRANE_NA_PRIHODITE.pokazatel),
    podredba: edinOt(parametri.get('podredba'), PODREDBI_NA_PRIHODITE, PODRAZBIRANE_NA_PRIHODITE.podredba),
    posoka: parametri.get('posoka') === 'asc' ? 'asc' : 'desc',
  };
}

export function napishiPrihodite(adres: PrihodiAdres): string {
  const parametri = new URLSearchParams();

  napishiPerioda(adres, parametri);

  if (adres.pokazatel !== PODRAZBIRANE_NA_PRIHODITE.pokazatel) {
    parametri.set('pokazatel', adres.pokazatel);
  }

  napishiGrafikata(adres, parametri);

  if (adres.podredba !== PODRAZBIRANE_NA_PRIHODITE.podredba) {
    parametri.set('podredba', adres.podredba);
  }

  if (adres.posoka !== PODRAZBIRANE_NA_PRIHODITE.posoka) {
    parametri.set('posoka', adres.posoka);
  }

  napishiStranicata(adres, parametri);

  return sPat(ANALIZI_PRIHODI, parametri);
}

/** Параметрите към сървъра: периодът, сравнението и групирането. Подредбата е в браузъра. */
export function prihodiZaSarvara(adres: PrihodiAdres): string {
  const parametri = new URLSearchParams();

  periodZaSarvara(adres, parametri);
  grupaZaSarvara(adres, parametri);

  return parametri.toString();
}
