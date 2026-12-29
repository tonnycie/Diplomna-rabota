/** Импортът на продукти (задача „Експорт/импорт“, Етап 2). */

import { api, uploadFile } from './client';

export interface ImportPole {
  key: string;
  label: string;
}

export interface ImportKolona {
  index: number;
  header: string;
  suggestedField: string | null;
  samples: string[];
}

export interface ImportKachen {
  runId: string;
  fileName: string;
  source: string;
  totalRows: number;
  columns: ImportKolona[];
  fields: ImportPole[];
}

export interface ImportMapvane {
  index: number;
  field: string | null;
}

export interface ImportNastroyki {
  source?: string;
  currency?: string;
  mapping?: ImportMapvane[];
}

export interface ImportPregledRed {
  rowNumber: number;
  action: string;
  name: string;
  sku: string | null;
  note: string | null;
}

export interface ImportGreshka {
  rowNumber: number;
  message: string;
  warning: boolean;
  rawRow: string;
}

export interface ImportPregled {
  totalRows: number;
  totalProducts: number;
  willCreate: number;
  willUpdate: number;
  willSkip: number;
  rowErrors: number;
  preview: ImportPregledRed[];
  errors: ImportGreshka[];
  newCategories: string[];
  newBrands: string[];
  newTags: string[];
}

export interface ImportOtchet {
  createdCategories: string[];
  createdBrands: string[];
  createdTags: string[];
  createdSeries: string[];
}

export interface ImportRun {
  id: string;
  source: string;
  fileName: string;
  status: string;
  currency: string;
  createdAt: string;
  startedAt: string | null;
  finishedAt: string | null;
  totalRows: number;
  totalProducts: number;
  created: number;
  updated: number;
  skipped: number;
  errors: number;
  imagesDownloaded: number;
  imagesFailed: number;
  processed: number;
  report: ImportOtchet | null;
}

export interface ImportRunRed {
  id: string;
  source: string;
  fileName: string;
  status: string;
  createdAt: string;
  finishedAt: string | null;
  totalProducts: number;
  created: number;
  updated: number;
  skipped: number;
  errors: number;
}

export const IZTOCHNICI = [
  { kod: 'WooCommerce', etiket: 'WooCommerce CSV' },
  { kod: 'Magento', etiket: 'Magento CSV' },
  { kod: 'Nash', etiket: 'Наш формат' },
] as const;

export function imeNaIztochnik(kod: string): string {
  return IZTOCHNICI.find((edin) => edin.kod === kod)?.etiket ?? kod;
}

/** Състоянията на пуска, на български за панела. */
const SASTOYANIYA: Record<string, string> = {
  Uploaded: 'Качен',
  Running: 'Тече',
  Done: 'Приключил',
  Failed: 'Провален',
  Cancelled: 'Спрян',
};

export function imeNaSastoyanieNaImport(kod: string): string {
  return SASTOYANIYA[kod] ?? kod;
}

export function kachiImporten(fayl: File, onProgress?: (procent: number) => void) {
  return uploadFile<ImportKachen>('/api/import/upload', fayl, { onProgress });
}

export function pregledNaImporta(runId: string, telo: ImportNastroyki): Promise<ImportPregled> {
  return api.post<ImportPregled>(`/api/import-runs/${runId}/dry-run`, telo);
}

export function pusniImporta(runId: string, telo: ImportNastroyki): Promise<ImportRun> {
  return api.post<ImportRun>(`/api/import-runs/${runId}/start`, telo);
}

export function vzemiImport(runId: string): Promise<ImportRun> {
  return api.get<ImportRun>(`/api/import-runs/${runId}`);
}

export function vzemiImportite(): Promise<ImportRunRed[]> {
  return api.get<ImportRunRed[]>('/api/import-runs');
}

export function vzemiGreshkite(runId: string): Promise<ImportGreshka[]> {
  return api.get<ImportGreshka[]>(`/api/import-runs/${runId}/errors`);
}

export function otkazhiImporta(runId: string): Promise<ImportRun> {
  return api.post<ImportRun>(`/api/import-runs/${runId}/cancel`);
}

/** Адресът на сваляемия отчет за грешките — CSV за Excel. */
export function adresNaGreshkite(runId: string): string {
  return `/api/import-runs/${runId}/errors.csv`;
}
