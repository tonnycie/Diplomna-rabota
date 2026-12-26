/**
 * Търсеното и състоянието на „Продукти“ в адреса (Р175):
 * `/produkti?tarsene=parker&sastoyanie=Published`.
 *
 * Така изборът остава при „Назад“ и при опресняване, а връзката може да се
 * прати на колега. Четенето и писането са чисти функции и файлът е без нито
 * един import, за да се проверява самостоятелно.
 */

export const SPISAKAT = '/produkti';

export interface ProductsAddress {
  search: string;
  /** Един от познатите кодове или празно: без филтър по състояние. */
  status: string;
}

/**
 * Непознато състояние се чете като празно: сървърът отговаря на него с 400 и
 * таблицата би стояла празна заради сгрешена буква в адреса.
 */
export function prochetiAdresa(
  parametri: URLSearchParams,
  poznati: readonly string[],
): ProductsAddress {
  const status = parametri.get('sastoyanie') ?? '';

  return {
    search: (parametri.get('tarsene') ?? '').trim(),
    status: poznati.includes(status) ? status : '',
  };
}

/** Целият адрес наведнъж: двете стойности се сменят с една навигация. */
export function napishiAdresa({ search, status }: ProductsAddress): string {
  const parametri = new URLSearchParams();

  if (search) {
    parametri.set('tarsene', search);
  }

  if (status) {
    parametri.set('sastoyanie', status);
  }

  const zapitvane = parametri.toString();

  return zapitvane ? `${SPISAKAT}?${zapitvane}` : SPISAKAT;
}

/** Носи го връзката към продукт, за да се върне „Отказ“ в същия списък. */
export interface ProductLinkState {
  list: string;
}

/**
 * Списъкът, от който е отворен продуктът. Без `state` — отворен по адрес или
 * от друг екран — е целият списък.
 */
export function spisakOt(state: unknown): string {
  const list = (state as Partial<ProductLinkState> | null)?.list;

  return typeof list === 'string' && list.startsWith(SPISAKAT) ? list : SPISAKAT;
}
