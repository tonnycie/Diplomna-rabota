import { api } from './client';
import type { PagedResult } from './client';

export interface AttributeGroupItem {
  id: string;
  name: string;
  sortOrder: number;
  attributeCount: number;
}

export interface AttributeValueItem {
  id: string;
  attributeId: string;
  name: string;
  shortLabel: string | null;
  slug: string;
  swatchHex: string | null;
  swatchHex2: string | null;
  swatchMediaAssetId: string | null;

  /** Пази се отсега, витрината не го чете — SEO употребата е бъдеща задача. */
  description: string | null;

  sortOrder: number;
  isActive: boolean;
}

export interface AttributeListItem {
  id: string;
  name: string;
  slug: string;
  inputKind: string;
  attributeGroupId: string | null;
  groupName: string | null;
  isVariantAxis: boolean;
  isFilterable: boolean;
  unit: string | null;
  valueCount: number;

  /** Първите имена от речника, отрязани сървърно на граница на цяло име. */
  valuesPreview: string | null;

  /** Има ли стойности отвъд прегледа — тогава колоната добавя „…“. */
  valuesPreviewMore: boolean;

  sortOrder: number;
  isActive: boolean;
  createdAt: string;
}

export interface AttributeDetail {
  id: string;
  name: string;
  slug: string;
  inputKind: string;
  attributeGroupId: string | null;
  groupName: string | null;
  isVariantAxis: boolean;
  isFilterable: boolean;
  helpText: string | null;
  unit: string | null;
  sortOrder: number;
  isActive: boolean;

  /** Изчислено от сървъра: носи ли този вид речник от стойности. */
  allowsValues: boolean;

  /** Изчислено от сървъра: може ли този вид да е ос на вариант. */
  canBeVariantAxis: boolean;

  createdAt: string;
  updatedAt: string | null;
  values: AttributeValueItem[];
}

export interface AttributeCreate {
  attributeGroupId: string | null;
  name: string;
  slug: string | null;
  inputKind: string;
  isVariantAxis: boolean;
  isFilterable: boolean;
  helpText: string | null;
  unit: string | null;
  isActive: boolean;
}

/** `sortOrder` празен значи „остави както е“ — иначе PUT без полето мести атрибута най-напред. */
export interface AttributeUpdate extends AttributeCreate {
  sortOrder: number | null;
}

export interface AttributeValueCreate {
  name: string;
  shortLabel: string | null;
  slug: string | null;
  swatchHex: string | null;
  swatchHex2: string | null;
  swatchMediaAssetId: string | null;
  description: string | null;
  isActive: boolean;
}

export interface AttributeValueUpdate extends AttributeValueCreate {
  sortOrder: number | null;
}

export interface VidNaVhod {
  kod: string;
  etiket: string;
  /** Носи ли речник от стойности. */
  rechnik: boolean;
  /** Може ли да е ос на вариант. */
  os: boolean;
  /** Приема ли мерна единица. */
  edinica: boolean;
}

/**
 * Видовете въвеждане, с трите правила към всеки.
 *
 * Правилата се пазят и на сървъра — `AttributeRules` е истината и той отказва
 * невалидно съчетание с 400. Таблицата тук съществува, защото формата трябва
 * да изключи отметката „ос на вариант“ в мига, в който човекът смени вида, а
 * не след обиколка до сървъра. За вече записан атрибут се гледат `allowsValues`
 * и `canBeVariantAxis` от отговора, не тази таблица.
 *
 * Нов вид в enum-а на сървъра значи нов ред тук.
 */
export const VIDOVE: VidNaVhod[] = [
  { kod: 'Select', etiket: 'Списък — един избор', rechnik: true, os: true, edinica: false },
  {
    kod: 'MultiSelect',
    etiket: 'Списък — много избори',
    rechnik: true,
    os: false,
    edinica: false,
  },
  { kod: 'Swatch', etiket: 'Мостра — цвят или снимка', rechnik: true, os: true, edinica: false },
  { kod: 'Text', etiket: 'Текст', rechnik: false, os: false, edinica: false },
  { kod: 'Number', etiket: 'Число', rechnik: false, os: false, edinica: true },
  { kod: 'Boolean', etiket: 'Да или не', rechnik: false, os: false, edinica: false },
];

export function vidSpored(kod: string): VidNaVhod | undefined {
  return VIDOVE.find((vid) => vid.kod === kod);
}

/** Името на вида за човек; непознат код се показва както е дошъл, не като празно. */
export function imeNaVid(kod: string): string {
  return vidSpored(kod)?.etiket ?? kod;
}

/**
 * Полетата, по които сървърът подрежда. Трябва да съвпадат с
 * `AttributeSortFields`: непознато поле получава 400, а не тиха подредба по
 * подразбиране.
 */
export const PODREDBA_ATRIBUTI = {
  name: 'name',
  slug: 'slug',
  kind: 'kind',
  sortOrder: 'sortOrder',
  values: 'values',
  createdAt: 'createdAt',
} as const;

export interface AttributeFilters {
  search: string;
  kind: string;
  groupId: string;
  isVariantAxis: string;
  isFilterable: string;
  isActive: string;
  sort: string | null;
  desc: boolean;
  page: number;
  pageSize: number;
}

export function tarsiAtributi(filtri: AttributeFilters): Promise<PagedResult<AttributeListItem>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.kind) {
    zapitvane.set('kind', filtri.kind);
  }

  if (filtri.groupId) {
    zapitvane.set('groupId', filtri.groupId);
  }

  if (filtri.isVariantAxis) {
    zapitvane.set('isVariantAxis', filtri.isVariantAxis);
  }

  if (filtri.isFilterable) {
    zapitvane.set('isFilterable', filtri.isFilterable);
  }

  if (filtri.isActive) {
    zapitvane.set('isActive', filtri.isActive);
  }

  if (filtri.sort) {
    zapitvane.set('sort', filtri.sort);

    if (filtri.desc) {
      zapitvane.set('desc', 'true');
    }
  }

  return api.get<PagedResult<AttributeListItem>>(`/api/attributes?${zapitvane}`);
}

export function vzemiAtribut(id: string): Promise<AttributeDetail> {
  return api.get<AttributeDetail>(`/api/attributes/${id}`);
}

export function sazdayAtribut(telo: AttributeCreate): Promise<AttributeDetail> {
  return api.post<AttributeDetail>('/api/attributes', telo);
}

export function redaktirayAtribut(id: string, telo: AttributeUpdate): Promise<AttributeDetail> {
  return api.put<AttributeDetail>(`/api/attributes/${id}`, telo);
}

/** Връща колко стойности са изтрити заедно с атрибута, не 204: числото се показва на човека. */
export function iztriyAtribut(id: string): Promise<number> {
  return api.delete<number>(`/api/attributes/${id}`);
}

export function vzemiStoynostite(atributId: string): Promise<AttributeValueItem[]> {
  return api.get<AttributeValueItem[]>(`/api/attributes/${atributId}/values`);
}

export function sazdayStoynost(
  atributId: string,
  telo: AttributeValueCreate,
): Promise<AttributeValueItem> {
  return api.post<AttributeValueItem>(`/api/attributes/${atributId}/values`, telo);
}

export function redaktirayStoynost(
  id: string,
  telo: AttributeValueUpdate,
): Promise<AttributeValueItem> {
  return api.put<AttributeValueItem>(`/api/attribute-values/${id}`, telo);
}

export function iztriyStoynost(id: string): Promise<void> {
  return api.delete<void>(`/api/attribute-values/${id}`);
}

/**
 * Ред от таблицата „Конфигуриране на термини“. `productCount` брои уникалните
 * продукти през двата пътя (спецификация и ос на вариант), без кошчето.
 * Описанието идва цяло: поп-ъпът за редакция се пълни от реда.
 */
export interface AttributeValueRow {
  id: string;
  attributeId: string;
  name: string;
  shortLabel: string | null;
  slug: string;
  swatchHex: string | null;
  swatchHex2: string | null;
  swatchMediaAssetId: string | null;
  description: string | null;
  sortOrder: number;
  isActive: boolean;
  productCount: number;
}

/** Ключовете за подредба на термините — каквито ги чака сървърът. */
export const PODREDBA_TERMINI = {
  name: 'name',
  count: 'count',
} as const;

export interface TerminiFilters {
  search: string;
  sort: string | null;
  desc: boolean;
  page: number;
  pageSize: number;
}

export function tarsiTermini(
  atributId: string,
  filtri: TerminiFilters,
): Promise<PagedResult<AttributeValueRow>> {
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

  return api.get<PagedResult<AttributeValueRow>>(
    `/api/attributes/${atributId}/values/table?${zapitvane}`,
  );
}

/** Засега само изтриване — низът е ключът на сървъра, като при категориите. */
export type TerminiMasovoDeystvie = 'iztriy';

/** Пропуснат ред от масово действие, с причината на български. */
export interface AttributeValueBulkSkipped {
  id: string;
  name: string;
  reason: string;
}

export interface AttributeValueBulkResult {
  succeeded: number;
  skipped: AttributeValueBulkSkipped[];
}

/**
 * Масово действие върху избраните термини. Винаги 200 с отчет: частичният
 * успех (термин в употреба се пропуска, с причина) е очакваният изход.
 */
export function masovoTermini(
  action: TerminiMasovoDeystvie,
  ids: string[],
): Promise<AttributeValueBulkResult> {
  return api.post<AttributeValueBulkResult>('/api/attribute-values/bulk', { action, ids });
}

/** „1 термин“, иначе „N термина“ — броячът над таблицата. */
export function broyTermini(broy: number): string {
  return broy === 1 ? '1 термин' : `${broy} термина`;
}

/** Подредбата идва цяла: частичната оставя две стойности с един номер. */
export function podrediStoynostite(atributId: string, ids: string[]): Promise<void> {
  return api.post<void>(`/api/attributes/${atributId}/values/reorder`, { ids });
}

export function vzemiGrupi(): Promise<AttributeGroupItem[]> {
  return api.get<AttributeGroupItem[]>('/api/attribute-groups');
}

export function sazdayGrupa(ime: string): Promise<AttributeGroupItem> {
  return api.post<AttributeGroupItem>('/api/attribute-groups', { name: ime });
}

export function redaktirayGrupa(
  id: string,
  ime: string,
  sortOrder: number | null,
): Promise<AttributeGroupItem> {
  return api.put<AttributeGroupItem>(`/api/attribute-groups/${id}`, { name: ime, sortOrder });
}

export function podrediGrupite(ids: string[]): Promise<void> {
  return api.post<void>('/api/attribute-groups/reorder', { ids });
}

/** Връща колко атрибута са останали без група: групата се маха, атрибутите остават. */
export function iztriyGrupa(id: string): Promise<number> {
  return api.delete<number>(`/api/attribute-groups/${id}`);
}
