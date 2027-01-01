/**
 * Изборът в „Анализи → Категории“ живее в адреса: `kategorii` (до пет), иначе
 * `tarsene` — по собственото име на категорията.
 */

import { OBSHTO_PODRAZBIRANE } from './adresNaSpravkite';
import { ID, napishiSIzbor, prochetiSIzbor, zaSarvaraSIzbor } from './adresNaIzbora';
import type { AdresSIzbor, OpisanieNaAdresa } from './adresNaIzbora';

export const ANALIZI_KATEGORII = '/analizi/kategorii';

export const POKAZATELI_NA_KATEGORIITE = ['items', 'net', 'orders'] as const;
export type PokazatelNaKategoriite = (typeof POKAZATELI_NA_KATEGORIITE)[number];

export const PODREDBI_NA_KATEGORIITE = ['items', 'net', 'products', 'orders', 'name'] as const;
export type PodredbaNaKategoriite = (typeof PODREDBI_NA_KATEGORIITE)[number];

export type KategoriiAdres = AdresSIzbor<PokazatelNaKategoriite, PodredbaNaKategoriite>;

const OPISANIE: OpisanieNaAdresa<PokazatelNaKategoriite, PodredbaNaKategoriite> = {
  pat: ANALIZI_KATEGORII,
  parametarZaIzbora: 'kategorii',
  veren: (klyuch) => ID.test(klyuch),
  pokazateli: POKAZATELI_NA_KATEGORIITE,
  podredbi: PODREDBI_NA_KATEGORIITE,
  podrazbirane: { pokazatel: 'items', podredba: 'items' },
};

export const PODRAZBIRANE_NA_KATEGORIITE: KategoriiAdres = {
  ...OBSHTO_PODRAZBIRANE,
  pokazatel: 'items',
  izbrani: [],
  tarsene: '',
  podredba: 'items',
  posoka: 'desc',
};

export function prochetiKategoriite(parametri: URLSearchParams): KategoriiAdres {
  return prochetiSIzbor(OPISANIE, parametri);
}

export function napishiKategoriite(adres: KategoriiAdres): string {
  return napishiSIzbor(OPISANIE, adres, (parametri) => {
    if (adres.izbrani.length > 0) {
      parametri.set('kategorii', adres.izbrani.join(','));
    } else if (adres.tarsene) {
      parametri.set('tarsene', adres.tarsene);
    }
  });
}

export function kategoriiZaSarvara(
  adres: KategoriiAdres,
  dopalnitelno: Parameters<typeof zaSarvaraSIzbor>[2] = {},
): string {
  return zaSarvaraSIzbor(adres, (parametri) => {
    for (const id of adres.izbrani) {
      parametri.append('categoryIds', id);
    }

    if (adres.izbrani.length === 0 && adres.tarsene) {
      parametri.set('q', adres.tarsene);
    }
  }, dopalnitelno);
}
