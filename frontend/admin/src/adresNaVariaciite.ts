/**
 * Изборът в „Анализи → Вариации“ живее в адреса: `produkti` (до пет), иначе
 * `model` (ид на продукт — цялата му група), иначе `tarsene`.
 * `/analizi/variacii?period=custom&ot=2024-12-01&do=2024-12-30&model=<ид>`.
 */

import { OBSHTO_PODRAZBIRANE } from './adresNaSpravkite';
import { ID, napishiSIzbor, prochetiSIzbor, zaSarvaraSIzbor } from './adresNaIzbora';
import type { AdresSIzbor, OpisanieNaAdresa } from './adresNaIzbora';

export const ANALIZI_VARIACII = '/analizi/variacii';

export const POKAZATELI_NA_VARIACIITE = ['items', 'net', 'orders'] as const;
export type PokazatelNaVariaciite = (typeof POKAZATELI_NA_VARIACIITE)[number];

export const PODREDBI_NA_VARIACIITE = ['items', 'net', 'orders', 'name', 'sku', 'stock'] as const;
export type PodredbaNaVariaciite = (typeof PODREDBI_NA_VARIACIITE)[number];

export interface VariaciiAdres extends AdresSIzbor<PokazatelNaVariaciite, PodredbaNaVariaciite> {
  /** Ид на продукт: „Един модел“ — цялата му група. Само без `izbrani`. */
  model: string;
}

const OPISANIE: OpisanieNaAdresa<PokazatelNaVariaciite, PodredbaNaVariaciite> = {
  pat: ANALIZI_VARIACII,
  parametarZaIzbora: 'produkti',
  veren: (klyuch) => ID.test(klyuch),
  pokazateli: POKAZATELI_NA_VARIACIITE,
  podredbi: PODREDBI_NA_VARIACIITE,
  podrazbirane: { pokazatel: 'items', podredba: 'items' },
};

export const PODRAZBIRANE_NA_VARIACIITE: VariaciiAdres = {
  ...OBSHTO_PODRAZBIRANE,
  pokazatel: 'items',
  izbrani: [],
  tarsene: '',
  model: '',
  podredba: 'items',
  posoka: 'desc',
};

export function prochetiVariaciite(parametri: URLSearchParams): VariaciiAdres {
  const osnova = prochetiSIzbor(OPISANIE, parametri);
  const model = osnova.izbrani.length > 0 ? '' : (parametri.get('model') ?? '').trim();
  const imaModel = ID.test(model);

  return {
    ...osnova,
    model: imaModel ? model : '',
    tarsene: imaModel ? '' : osnova.tarsene,
  };
}

export function napishiVariaciite(adres: VariaciiAdres): string {
  return napishiSIzbor(OPISANIE, adres, (parametri) => {
    if (adres.izbrani.length > 0) {
      parametri.set('produkti', adres.izbrani.join(','));
    } else if (adres.model) {
      parametri.set('model', adres.model);
    } else if (adres.tarsene) {
      parametri.set('tarsene', adres.tarsene);
    }
  });
}

export function variaciiZaSarvara(
  adres: VariaciiAdres,
  dopalnitelno: Parameters<typeof zaSarvaraSIzbor>[2] = {},
): string {
  return zaSarvaraSIzbor(adres, (parametri) => {
    for (const id of adres.izbrani) {
      parametri.append('productIds', id);
    }

    if (adres.izbrani.length === 0 && adres.model) {
      parametri.set('modelOf', adres.model);
    } else if (adres.izbrani.length === 0 && adres.tarsene) {
      parametri.set('q', adres.tarsene);
    }
  }, dopalnitelno);
}
