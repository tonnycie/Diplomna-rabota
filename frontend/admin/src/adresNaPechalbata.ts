/**
 * Изборът в „Анализи → Печалба“ живее в адреса, по образеца на „Приходи“:
 * общата част (`adresNaSpravkite.ts`) плюс показателят, подредбата и
 * посоката: `/analizi/pechalba?period=custom&ot=2027-03-01&do=2027-03-31&pokazatel=cost`.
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

export const ANALIZI_PECHALBA = '/analizi/pechalba';

/** Петте карти — показателят на графиката. Данъкът няма карта: той е за целия период. */
export const POKAZATELI_NA_PECHALBATA = ['net', 'shipping', 'cost', 'courier', 'profit'] as const;
export type PokazatelNaPechalbata = (typeof POKAZATELI_NA_PECHALBATA)[number];

/** Колоните, по които се подрежда: датата, поръчките и шестте суми. */
export const PODREDBI_NA_PECHALBATA = [
  'date',
  'orders',
  'net',
  'netWithoutCost',
  'shipping',
  'cost',
  'courier',
  'profit',
] as const;
export type PodredbaNaPechalbata = (typeof PODREDBI_NA_PECHALBATA)[number];

export interface PechalbaAdres extends ObshtAdres {
  pokazatel: PokazatelNaPechalbata;
  podredba: PodredbaNaPechalbata;
  posoka: 'asc' | 'desc';
}

/** Печалбата преди данъци е избрана по подразбиране. */
export const PODRAZBIRANE_NA_PECHALBATA: PechalbaAdres = {
  ...OBSHTO_PODRAZBIRANE,
  pokazatel: 'profit',
  podredba: 'date',
  posoka: 'desc',
};

export function prochetiPechalbata(parametri: URLSearchParams): PechalbaAdres {
  return {
    ...prochetiObshtoto(parametri),
    pokazatel: edinOt(parametri.get('pokazatel'), POKAZATELI_NA_PECHALBATA, PODRAZBIRANE_NA_PECHALBATA.pokazatel),
    podredba: edinOt(parametri.get('podredba'), PODREDBI_NA_PECHALBATA, PODRAZBIRANE_NA_PECHALBATA.podredba),
    posoka: parametri.get('posoka') === 'asc' ? 'asc' : 'desc',
  };
}

export function napishiPechalbata(adres: PechalbaAdres): string {
  const parametri = new URLSearchParams();

  napishiPerioda(adres, parametri);

  if (adres.pokazatel !== PODRAZBIRANE_NA_PECHALBATA.pokazatel) {
    parametri.set('pokazatel', adres.pokazatel);
  }

  napishiGrafikata(adres, parametri);

  if (adres.podredba !== PODRAZBIRANE_NA_PECHALBATA.podredba) {
    parametri.set('podredba', adres.podredba);
  }

  if (adres.posoka !== PODRAZBIRANE_NA_PECHALBATA.posoka) {
    parametri.set('posoka', adres.posoka);
  }

  napishiStranicata(adres, parametri);

  return sPat(ANALIZI_PECHALBA, parametri);
}

/** Параметрите към сървъра: периодът, сравнението и групирането. Подредбата е в браузъра. */
export function pechalbaZaSarvara(adres: PechalbaAdres): string {
  const parametri = new URLSearchParams();

  periodZaSarvara(adres, parametri);
  grupaZaSarvara(adres, parametri);

  return parametri.toString();
}
