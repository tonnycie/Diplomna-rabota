/**
 * Общото на адресите на „Вариации“, „Категории“ и „Кодове за отстъпка“
 * (задача „Анализи → четири справки“, 6): до пет избрани, търсене, показател,
 * подредба, посока — по образеца на „Продукти“. Всяка страница дава името на
 * параметъра за избора и проверката на един ключ. Записът в адреса и
 * параметрите към сървъра (показател, подредба, посока) ползва и „Поръчки“.
 *
 * Без нито един import освен общата част, за да се проверява самостоятелно.
 */

import {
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

export const MAKS_IZBRANI = 5;

export const ID = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i;

/** Показател, подредба и посока — общото на адресите на справките с таблица. */
export interface AdresSPodredba<P extends string, S extends string> extends ObshtAdres {
  pokazatel: P;
  podredba: S;
  posoka: 'asc' | 'desc';
}

export interface AdresSIzbor<P extends string, S extends string> extends AdresSPodredba<P, S> {
  /** Изрично избраните, в реда на избора. */
  izbrani: string[];
  tarsene: string;
}

export interface OpisanieNaAdresa<P extends string, S extends string> {
  pat: string;
  /** `kategorii`, `kodove`, `produkti`. */
  parametarZaIzbora: string;
  /** Проверката на един избран ключ — ид или ключ на код. */
  veren: (klyuch: string) => boolean;
  pokazateli: readonly P[];
  podredbi: readonly S[];
  podrazbirane: { pokazatel: P; podredba: S };
}

/** Списъкът от адреса: разделен със запетая, без повторения, до пет. */
export function prochetiSpisak(stoynost: string | null, veren: (klyuch: string) => boolean): string[] {
  return (stoynost ?? '')
    .split(',')
    .map((klyuch) => klyuch.trim())
    .filter((klyuch) => klyuch && veren(klyuch))
    .filter((klyuch, index, vsichki) => vsichki.indexOf(klyuch) === index)
    .slice(0, MAKS_IZBRANI);
}

export function prochetiSIzbor<P extends string, S extends string>(
  opisanie: OpisanieNaAdresa<P, S>,
  parametri: URLSearchParams,
): AdresSIzbor<P, S> {
  const izbrani = prochetiSpisak(parametri.get(opisanie.parametarZaIzbora), opisanie.veren);

  return {
    ...prochetiObshtoto(parametri),
    pokazatel: edinOt(parametri.get('pokazatel'), opisanie.pokazateli, opisanie.podrazbirane.pokazatel),
    izbrani,
    tarsene: izbrani.length > 0 ? '' : (parametri.get('tarsene') ?? '').trim().slice(0, 100),
    podredba: edinOt(parametri.get('podredba'), opisanie.podredbi, opisanie.podrazbirane.podredba),
    posoka: parametri.get('posoka') === 'asc' ? 'asc' : 'desc',
  };
}

/**
 * Редът на параметрите: периодът, показателят, графиката, своите на страницата
 * (`svoi` пише изборът и каквото още има), подредбата, посоката, страницата.
 */
export function napishiSIzbor<P extends string, S extends string>(
  opisanie: Pick<OpisanieNaAdresa<P, S>, 'pat' | 'podrazbirane'>,
  adres: AdresSPodredba<P, S>,
  svoi: (parametri: URLSearchParams) => void,
): string {
  const parametri = new URLSearchParams();

  napishiPerioda(adres, parametri);

  if (adres.pokazatel !== opisanie.podrazbirane.pokazatel) {
    parametri.set('pokazatel', adres.pokazatel);
  }

  napishiGrafikata(adres, parametri);
  svoi(parametri);

  if (adres.podredba !== opisanie.podrazbirane.podredba) {
    parametri.set('podredba', adres.podredba);
  }

  if (adres.posoka !== 'desc') {
    parametri.set('posoka', adres.posoka);
  }

  napishiStranicata(adres, parametri);

  return sPat(opisanie.pat, parametri);
}

/** Общото към сървъра: периодът, после своите, после групирането, подредбата и страницата. */
export function zaSarvaraSIzbor<P extends string, S extends string>(
  adres: AdresSPodredba<P, S>,
  svoi: (parametri: URLSearchParams) => void,
  dopalnitelno: { grupa?: boolean; podredba?: boolean; stranica?: number; pageSize?: number } = {},
): string {
  const parametri = new URLSearchParams();

  periodZaSarvara(adres, parametri);
  svoi(parametri);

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
