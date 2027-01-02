/**
 * Изборът в „Анализи → Кодове за отстъпка“ живее в адреса: `kodove` (до пет
 * ключа от сървъра), иначе `tarsene` — по кода и вътрешното име.
 */

import { OBSHTO_PODRAZBIRANE } from './adresNaSpravkite';
import { napishiSIzbor, prochetiSIzbor, zaSarvaraSIzbor } from './adresNaIzbora';
import type { AdresSIzbor, OpisanieNaAdresa } from './adresNaIzbora';

export const ANALIZI_KODOVE = '/analizi/kodove';

export const POKAZATELI_NA_KODOVETE = ['orders', 'amount'] as const;
export type PokazatelNaKodovete = (typeof POKAZATELI_NA_KODOVETE)[number];

export const PODREDBI_NA_KODOVETE = ['orders', 'returned', 'amount', 'code'] as const;
export type PodredbaNaKodovete = (typeof PODREDBI_NA_KODOVETE)[number];

export type KodoveAdres = AdresSIzbor<PokazatelNaKodovete, PodredbaNaKodovete>;

/** Ключът на кода е непрозрачен: `c:<ид>` или `t:<текст>`; тук само се пази от счупен адрес. */
const KLYUCH = /^[ct]:[^,]{1,80}$/;

const OPISANIE: OpisanieNaAdresa<PokazatelNaKodovete, PodredbaNaKodovete> = {
  pat: ANALIZI_KODOVE,
  parametarZaIzbora: 'kodove',
  veren: (klyuch) => KLYUCH.test(klyuch),
  pokazateli: POKAZATELI_NA_KODOVETE,
  podredbi: PODREDBI_NA_KODOVETE,
  podrazbirane: { pokazatel: 'orders', podredba: 'orders' },
};

export const PODRAZBIRANE_NA_KODOVETE: KodoveAdres = {
  ...OBSHTO_PODRAZBIRANE,
  pokazatel: 'orders',
  izbrani: [],
  tarsene: '',
  podredba: 'orders',
  posoka: 'desc',
};

export function prochetiKodovete(parametri: URLSearchParams): KodoveAdres {
  return prochetiSIzbor(OPISANIE, parametri);
}

export function napishiKodovete(adres: KodoveAdres): string {
  return napishiSIzbor(OPISANIE, adres, (parametri) => {
    if (adres.izbrani.length > 0) {
      parametri.set('kodove', adres.izbrani.join(','));
    } else if (adres.tarsene) {
      parametri.set('tarsene', adres.tarsene);
    }
  });
}

export function kodoveZaSarvara(
  adres: KodoveAdres,
  dopalnitelno: Parameters<typeof zaSarvaraSIzbor>[2] = {},
): string {
  return zaSarvaraSIzbor(adres, (parametri) => {
    for (const klyuch of adres.izbrani) {
      parametri.append('keys', klyuch);
    }

    if (adres.izbrani.length === 0 && adres.tarsene) {
      parametri.set('q', adres.tarsene);
    }
  }, dopalnitelno);
}
