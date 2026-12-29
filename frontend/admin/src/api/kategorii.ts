import { api } from './client';
import type { PagedResult } from './client';

/**
 * Възел от дървото. Носи децата си: сървърът връща цялото дърво наведнъж,
 * защото категориите са десетки, а зареждане по нива прави N+1 точно там,
 * където минава всяка страница на каталога.
 */
export interface CategoryNode {
  id: string;
  parentId: string | null;
  name: string;
  slug: string;
  depth: number;
  sortOrder: number;
  isActive: boolean;
  showInMenu: boolean;
  imageMediaAssetId: string | null;
  children: CategoryNode[];
}

export interface CategoryBreadcrumb {
  id: string;
  name: string;
  slug: string;
}

/** Ред „въпрос–отговор“ от ЧЗВ блока. Редът в списъка е редът на показване. */
export interface CategoryFaqRow {
  question: string;
  answer: string;
}

export interface CategoryDetail {
  id: string;
  parentId: string | null;
  name: string;
  slug: string;
  path: string;
  depth: number;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  imageMediaAssetId: string | null;
  sortOrder: number;
  isActive: boolean;
  showInMenu: boolean;
  createdAt: string;
  updatedAt: string | null;
  breadcrumbs: CategoryBreadcrumb[];
  children: CategoryNode[];
  bottomDescription: string | null;
  faqTitle: string | null;
  bannerMediaAssetId: string | null;
  defaultSort: string | null;
  faqs: CategoryFaqRow[];
}

export interface CategoryCreate {
  parentId: string | null;
  name: string;
  slug: string | null;
  description: string | null;
  metaTitle: string | null;
  metaDescription: string | null;
  imageMediaAssetId: string | null;
  isActive: boolean;
  showInMenu: boolean;
  bottomDescription: string | null;
  faqTitle: string | null;
  bannerMediaAssetId: string | null;

  /** Ключ от `CatalogSort`; null значи стандартната на магазина. */
  defaultSort: string | null;

  /** Целият списък наведнъж; празен списък трие всички. */
  faqs: CategoryFaqRow[];
}

/**
 * Подредбите на каталога за „по подразбиране“ — същите ключове и надписи,
 * които витрината показва в падащото си меню (`CatalogSort` + CatalogService).
 */
export const PODREDBI_NA_KATALOGA: { value: string; label: string }[] = [
  { value: 'preporachani', label: 'Препоръчани' },
  { value: 'cena-nagore', label: 'Цена: от ниска към висока' },
  { value: 'cena-nadolu', label: 'Цена: от висока към ниска' },
  { value: 'nay-novi', label: 'Най-нови' },
];

/** Без родител: преместването е отделна крайна точка. */
export type CategoryUpdate = Omit<CategoryCreate, 'parentId'>;

export interface CategoryMove {
  /** null значи „направи я корен“. */
  parentId: string | null;

  /** Номерът между новите братя; празно значи „най-отзад“. */
  position?: number;
}

/** Таванът на дълбочината. Същото число като `CategoryTree.MaxDepth`. */
export const TAVAN_NA_DALBOCHINATA = 6;

/**
 * Ред от табличния изглед. `depth` е за отстъпа на името; `productCount`
 * брои уникалните продукти на категорията И поддървото ѝ, без кошчето.
 */
export interface CategoryTableRow {
  id: string;
  parentId: string | null;
  name: string;
  slug: string;
  depth: number;
  shortDescription: string | null;
  imageMediaAssetId: string | null;
  isActive: boolean;
  showInMenu: boolean;
  productCount: number;
}

/** Ключовете за подредба на таблицата — каквито ги чака сървърът. */
export const PODREDBA_KATEGORII = {
  name: 'name',
  slug: 'slug',
  count: 'count',
} as const;

export interface CategoryTableFilters {
  search: string;
  sort: string | null;
  desc: boolean;
  page: number;
  pageSize: number;
}

export function tarsiKategorii(
  filtri: CategoryTableFilters,
): Promise<PagedResult<CategoryTableRow>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.sort) {
    zapitvane.set('sort', filtri.sort);

    if (filtri.desc) {
      zapitvane.set('desc', 'true');
    }
  }

  return api.get<PagedResult<CategoryTableRow>>(`/api/categories/table?${zapitvane}`);
}

/** Петте масови действия — низовете са ключовете на сървъра. */
export type KategoriiMasovoDeystvie =
  | 'iztriy'
  | 'skriy'
  | 'pokazhi'
  | 'v-menyuto'
  | 'ot-menyuto';

/** Пропуснат ред от масово действие, с причината на български. */
export interface CategoryBulkSkipped {
  id: string;
  name: string;
  reason: string;
}

export interface CategoryBulkResult {
  succeeded: number;
  skipped: CategoryBulkSkipped[];
}

/**
 * Масово действие върху избраните редове. Винаги 200 с отчет: частичният
 * успех (ред с подкатегории или продукти при изтриване) е очакваният изход.
 */
export function masovoKategorii(
  action: KategoriiMasovoDeystvie,
  ids: string[],
): Promise<CategoryBulkResult> {
  return api.post<CategoryBulkResult>('/api/categories/bulk', { action, ids });
}

/** „1 категория“, иначе „N категории“ — броячът над таблицата. */
export function broyKategorii(broy: number): string {
  return broy === 1 ? '1 категория' : `${broy} категории`;
}

export function vzemiDarvoto(): Promise<CategoryNode[]> {
  return api.get<CategoryNode[]>('/api/categories');
}

export function vzemiKategoriya(id: string): Promise<CategoryDetail> {
  return api.get<CategoryDetail>(`/api/categories/${id}`);
}

export function sazdayKategoriya(telo: CategoryCreate): Promise<CategoryDetail> {
  return api.post<CategoryDetail>('/api/categories', telo);
}

export function redaktirayKategoriya(id: string, telo: CategoryUpdate): Promise<CategoryDetail> {
  return api.put<CategoryDetail>(`/api/categories/${id}`, telo);
}

export function premestiKategoriya(id: string, telo: CategoryMove): Promise<CategoryDetail> {
  return api.post<CategoryDetail>(`/api/categories/${id}/move`, telo);
}

/**
 * Един филтър в категорията. Връзката носи реда и свитостта, останалото идва
 * от атрибута, за да не се чете всеки атрибут поотделно.
 */
export interface CategoryAttributeItem {
  attributeId: string;
  name: string;
  slug: string;
  inputKind: string;
  helpText: string | null;
  unit: string | null;
  isVariantAxis: boolean;
  valueCount: number;
  sortOrder: number;
  isCollapsed: boolean;
  isActive: boolean;
  isFilterable: boolean;

  /** Над решетката, преди страничната лента (Р66). Различно от „свит“. */
  isPromoted: boolean;
}

/**
 * Филтрите на категорията. Когато няма свои, сървърът връща тези на
 * най-близкия предшественик и казва чии са — `inheritedFromCategoryId`.
 */
export interface CategoryAttributesResult {
  categoryId: string;
  inheritedFromCategoryId: string | null;
  inheritedFromName: string | null;
  attributes: CategoryAttributeItem[];
}

export interface CategoryAttributeBinding {
  attributeId: string;
  isCollapsed: boolean;
  isPromoted: boolean;
}

export function vzemiFiltrite(id: string): Promise<CategoryAttributesResult> {
  return api.get<CategoryAttributesResult>(`/api/categories/${id}/attributes`);
}

/** Цялата връзка наведнъж: редът в списъка става редът на филтрите. */
export function zadaiFiltrite(
  id: string,
  attributes: CategoryAttributeBinding[],
): Promise<CategoryAttributesResult> {
  return api.put<CategoryAttributesResult>(`/api/categories/${id}/attributes`, { attributes });
}

export function iztriyKategoriya(id: string): Promise<void> {
  return api.delete<void>(`/api/categories/${id}`);
}

/** Ред от сплеснатото дърво: възелът плюс пътя му от имена. */
export interface SplesnatRed {
  vazel: CategoryNode;
  roditeli: CategoryNode[];
}

/**
 * Дървото като списък, в реда, в който се вижда. Нужно е на две места:
 * обхождането с клавиатура (кой е следващият видим възел) и падащото меню
 * „Премести в…“.
 */
export function splesni(darvo: CategoryNode[], otvoreni?: Set<string>): SplesnatRed[] {
  const redove: SplesnatRed[] = [];

  function slez(vazli: CategoryNode[], roditeli: CategoryNode[]) {
    for (const vazel of vazli) {
      redove.push({ vazel, roditeli });

      // Без подадено множество се сплескват всички: падащото меню иска
      // целия избор, независимо какво е разгънато на екрана.
      if (!otvoreni || otvoreni.has(vazel.id)) {
        slez(vazel.children, [...roditeli, vazel]);
      }
    }
  }

  slez(darvo, []);

  return redove;
}

/**
 * Дали `kandidat` е в поддървото на `vazel` — включително самият той.
 *
 * Сървърът проверява същото по материализирания път и отказва с 409
 * (`category.cycle`). Тук проверката служи да НЕ СЕ ПРЕДЛАГА невъзможното:
 * възел, пуснат в собственото си поддърво, прави пръстен, а показалец, който
 * обещава пускане и после получава грешка, е по-лош от показалец „забранено“.
 */
export function vPoddarvoto(vazel: CategoryNode, kandidat: string): boolean {
  if (vazel.id === kandidat) {
    return true;
  }

  return vazel.children.some((dete) => vPoddarvoto(dete, kandidat));
}

/** Всички ид-та в дървото — за „разгъни всички“. */
export function vsichkiIdta(darvo: CategoryNode[]): string[] {
  return splesni(darvo).map((red) => red.vazel.id);
}
