import { useQuery } from '@tanstack/react-query';
import { apiGet } from './client';

/* Формата на отговора е формата на `CatalogListPage` от сървъра. Пренесена
   едно към едно: поле, което витрината си измисля, е поле, което сървърът
   няма да напълни. */

export interface Mostra {
  attributeValueId: string;
  name: string;
  swatchHex: string | null;
  swatchHex2: string | null;
  swatchMediaAssetId: string | null;
  inStock: boolean;
}

export interface Svoystvo {
  label: string;
  value: string;
}

export interface Karta {
  id: string;
  name: string;
  slug: string;
  url: string;
  kind: string;
  brandName: string;
  seriesName: string | null;
  imageMediaAssetId: string | null;
  imageAlt: string | null;
  hoverImageMediaAssetId: string | null;
  minPrice: number | null;
  maxPrice: number | null;
  minPriceBgn: number | null;
  maxPriceBgn: number | null;
  isPriceRange: boolean;
  inStock: boolean;
  swatches: Mostra[];
  moreSwatches: number;
  specs: Svoystvo[];
}

export interface Troha {
  name: string;
  url: string;
}

export interface Plochka {
  name: string;
  slug: string;
  url: string;
  imageMediaAssetId: string | null;
  productCount: number;
}

export interface Opciya {
  value: string;
  label: string;
  shortLabel: string | null;
  swatchHex: string | null;
  swatchHex2: string | null;
  swatchMediaAssetId: string | null;
  count: number;
  enabled: boolean;
  selected: boolean;
}

export interface Faset {
  key: string;
  label: string;
  helpText: string | null;
  kind: string;
  isPromoted: boolean;
  isCollapsed: boolean;
  options: Opciya[];
}

export interface Chip {
  key: string;
  value: string;
  facetLabel: string;
  label: string;
}

export interface Podredba {
  value: string;
  label: string;
  selected: boolean;
}

export interface KatalogStranica {
  title: string;
  intro: string | null;
  belowContent: string | null;
  path: string;
  categoryId: string | null;

  /** Логото на марката, когато обхватът е марка; иначе null. */
  logoMediaAssetId: string | null;
  breadcrumbs: Troha[];
  subcategories: Plochka[];
  siblings: Plochka[];
  facets: Faset[];
  applied: Chip[];
  sorts: Podredba[];
  sort: string;
  items: Karta[];
  total: number;
  page: number;
  pageSize: number;
  pages: number;
  suggestions: Karta[];
}

export interface Nachalna {
  newProducts: Karta[];
  categories: Plochka[];
  brands: Plochka[];
}

/**
 * Страница от каталога — категория или резултати от търсене.
 *
 * Адресът на API-то се строи от адреса на СТРАНИЦАТА: същите параметри, същия
 * ред. Така сървърно рендираната страница и React-ът питат за едно и също
 * (Р67), а кешът на react-query се ключова по адреса, не по разбор на
 * параметри.
 */
export function useKatalog(path: string, search: string) {
  const adres = adresNaApi(path, search);

  return useQuery({
    queryKey: ['catalog', adres],
    queryFn: () => apiGet<KatalogStranica>(adres),
    enabled: adres !== null,

    // Филтрирането е основното действие на страницата: старият списък остава
    // видим, докато идва новият, вместо решетката да мигне празна.
    placeholderData: (predishno) => predishno,
  });
}

export function useNachalna() {
  return useQuery({
    queryKey: ['catalog', 'home'],
    queryFn: () => apiGet<Nachalna>('/api/catalog/home'),
    staleTime: 60_000,
  });
}

/**
 * `/kategoriya/pisalki?cvyat=cheren` → `/api/catalog/category/pisalki?...`
 *
 * Четирите обхвата (Р83) водят до четири различни адреса на API-то, но до
 * ЕДИН изглед: решетката, филтрите и подредбата са същите. Преводът е тук, а
 * не в страницата, защото страницата не бива да знае по какво е филтрирано.
 *
 * Отрязъците се кодират поотделно: `encodeURIComponent` на целия път би
 * превърнал наклонената черта между марка и серия в `%2F`.
 */
export function adresNaApi(path: string, search: string): string {
  const otryazaci = path.split('/').filter((parche) => parche !== '');
  const kodirani = otryazaci.slice(1).map(encodeURIComponent).join('/');

  if (path.startsWith('/kategoriya/')) {
    return `/api/catalog/category/${kodirani}${search}`;
  }

  // `/marka/parker` и `/marka/parker/sonnet` — един и същ префикс, два
  // различни обхвата. Броят на отрязъците решава кой.
  if (path.startsWith('/marka/')) {
    return `/api/catalog/brand/${kodirani}${search}`;
  }

  if (path.startsWith('/podaraci/')) {
    return `/api/catalog/tag/${kodirani}${search}`;
  }

  return `/api/catalog/search${search}`;
}

/**
 * Адресът със сменен филтър: добавя стойност, ако я няма, и я маха, ако я
 * има. Страницата пада, защото „страница 3 от друг списък“ не съществува.
 *
 * Тук е и причината адресът да е единственият източник на истината за
 * избраните филтри: ако компонентът пазеше и свое състояние, двете щяха да се
 * разминат при натискане на „Назад“.
 */
export function sObarnatFiltar(
  search: string,
  klyuch: string,
  stoynost: string,
): string {
  const parametri = new URLSearchParams(search);
  const sega = (parametri.get(klyuch) ?? '').split(',').filter((edna) => edna !== '');
  const sled = sega.includes(stoynost)
    ? sega.filter((edna) => edna !== stoynost)
    : [...sega, stoynost];

  if (sled.length === 0) {
    parametri.delete(klyuch);
  } else {
    parametri.set(klyuch, sled.join(','));
  }

  parametri.delete('page');

  return parametri.toString();
}

/** Адресът с друга подредба. Страницата пада по същата причина. */
export function sPodredba(search: string, podredba: string): string {
  const parametri = new URLSearchParams(search);

  parametri.set('sort', podredba);
  parametri.delete('page');

  return parametri.toString();
}

/** Адресът на страница N, със запазени филтри и подредба (Р62). */
export function sStranica(search: string, nomer: number): string {
  const parametri = new URLSearchParams(search);

  if (nomer <= 1) {
    parametri.delete('page');
  } else {
    parametri.set('page', String(nomer));
  }

  return parametri.toString();
}

/** Адресът без нито един филтър — „Изчисти всички“ пази само подредбата. */
export function bezFiltri(search: string): string {
  const parametri = new URLSearchParams(search);
  const podredba = parametri.get('sort');
  const chisti = new URLSearchParams();

  if (podredba !== null) {
    chisti.set('sort', podredba);
  }

  return chisti.toString();
}

/** `?` се слага само когато има какво да следва след него. */
export function sas(path: string, query: string): string {
  return query === '' ? path : `${path}?${query}`;
}
