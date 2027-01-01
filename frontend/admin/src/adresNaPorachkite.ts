/**
 * Изборът в „Анализи → Поръчки“ живее в адреса, по образеца на „Продукти“:
 * общата част (`adresNaSpravkite.ts`) плюс показателят, „Показване“,
 * подредбата и посоката:
 * `/analizi/porachki?period=custom&ot=2024-12-01&do=2024-12-30&pokazvane=new`.
 *
 * Непозната стойност се чете като подразбирането; подразбиранията не се пишат.
 */

import { napishiSIzbor, zaSarvaraSIzbor } from './adresNaIzbora';
import type { AdresSPodredba } from './adresNaIzbora';
import { OBSHTO_PODRAZBIRANE, edinOt, prochetiObshtoto } from './adresNaSpravkite';

export const ANALIZI_PORACHKI = '/analizi/porachki';

/** Четирите карти — показателят на графиката. */
export const POKAZATELI_NA_PORACHKITE = ['orders', 'net', 'averageNet', 'averageItems'] as const;
export type PokazatelNaPorachkite = (typeof POKAZATELI_NA_PORACHKITE)[number];

export const PODREDBI_NA_PORACHKITE = ['date', 'items', 'net'] as const;
export type PodredbaNaPorachkite = (typeof PODREDBI_NA_PORACHKITE)[number];

/** „Показване“ — кодовете на сървъра (`show`). */
export const POKAZVANIYA = ['all', 'coupon', 'new', 'returning', 'regular'] as const;
export type Pokazvane = (typeof POKAZVANIYA)[number];

export interface PorachkiAdres extends AdresSPodredba<PokazatelNaPorachkite, PodredbaNaPorachkite> {
  pokazvane: Pokazvane;
}

export const PODRAZBIRANE_NA_PORACHKITE: PorachkiAdres = {
  ...OBSHTO_PODRAZBIRANE,
  pokazatel: 'orders',
  pokazvane: 'all',
  podredba: 'date',
  posoka: 'desc',
};

export function prochetiPorachkite(parametri: URLSearchParams): PorachkiAdres {
  return {
    ...prochetiObshtoto(parametri),
    pokazatel: edinOt(parametri.get('pokazatel'), POKAZATELI_NA_PORACHKITE, PODRAZBIRANE_NA_PORACHKITE.pokazatel),
    pokazvane: edinOt(parametri.get('pokazvane'), POKAZVANIYA, PODRAZBIRANE_NA_PORACHKITE.pokazvane),
    podredba: edinOt(parametri.get('podredba'), PODREDBI_NA_PORACHKITE, PODRAZBIRANE_NA_PORACHKITE.podredba),
    posoka: parametri.get('posoka') === 'asc' ? 'asc' : 'desc',
  };
}

/** Редът на параметрите е общият (`napishiSIzbor`); своето на „Поръчки“ е „Показване“. */
export function napishiPorachkite(adres: PorachkiAdres): string {
  return napishiSIzbor(
    { pat: ANALIZI_PORACHKI, podrazbirane: PODRAZBIRANE_NA_PORACHKITE },
    adres,
    (parametri) => {
      if (adres.pokazvane !== PODRAZBIRANE_NA_PORACHKITE.pokazvane) {
        parametri.set('pokazvane', adres.pokazvane);
      }
    },
  );
}

/** Параметрите към сървъра; групирането, подредбата и страницата — само където се приемат. */
export function porachkiZaSarvara(
  adres: PorachkiAdres,
  dopalnitelno: { grupa?: boolean; podredba?: boolean; stranica?: number; pageSize?: number } = {},
): string {
  return zaSarvaraSIzbor(
    adres,
    (parametri) => {
      if (adres.pokazvane !== 'all') {
        parametri.set('show', adres.pokazvane);
      }
    },
    dopalnitelno,
  );
}
