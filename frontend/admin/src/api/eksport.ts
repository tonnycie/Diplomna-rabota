/** Стандартният експорт и профилите му (задача „Експорт/импорт“, Етап 1). */

import { api, svaliFayl } from './client';
import type { SvalenFayl } from './client';

/** Колона от регистъра на сървъра: ключ, име по подразбиране, белези. */
export interface EksportKolona {
  key: string;
  name: string;
  meta: boolean;
  dynamic: boolean;
}

/** Колона, както профилът я пази: ключ, име във файла, включена ли е. */
export interface IzbranaKolona {
  key: string;
  fileName: string;
  included: boolean;
}

export interface EksportFiltri {
  categoryIds?: string[] | null;
  kinds?: string[] | null;

  /** „published“, „all“ или конкретен статус. Празно = всичко без кошчето. */
  status?: string | null;
  includeOutOfStock?: boolean;
}

export interface EksportProfil {
  id: string;
  name: string;
  template: string;
  format: string;
  columns: IzbranaKolona[];
  filters: EksportFiltri;
  includeMeta: boolean;
  createdAt: string;
  updatedAt: string | null;
}

export interface EksportZayavka {
  profileId?: string;
  template?: string;
  format?: string;
  columns?: IzbranaKolona[];
  filters?: EksportFiltri;
  includeMeta?: boolean;
}

export const SHABLONI = [
  { kod: 'Nash', etiket: 'Наш формат' },
  { kod: 'WooCommerce', etiket: 'WooCommerce CSV' },
] as const;

export const FORMATI = [
  { kod: 'ExcelBg', etiket: 'CSV за Excel (;)' },
  { kod: 'StandardCsv', etiket: 'CSV стандартен (,)' },
  { kod: 'Tsv', etiket: 'TSV (за Google)' },
  { kod: 'Xlsx', etiket: 'Excel (XLSX)' },
] as const;

export function vzemiKoloni(template: string): Promise<EksportKolona[]> {
  return api.get<EksportKolona[]>(
    `/api/products/export/columns?template=${encodeURIComponent(template)}`,
  );
}

export function vzemiProfili(): Promise<EksportProfil[]> {
  return api.get<EksportProfil[]>('/api/export-profiles');
}

export interface ProfilZaZapis {
  name: string;
  template: string;
  format: string;
  columns: IzbranaKolona[];
  filters: EksportFiltri;
  includeMeta: boolean;
}

export function sazdayProfil(telo: ProfilZaZapis): Promise<EksportProfil> {
  return api.post<EksportProfil>('/api/export-profiles', telo);
}

export function redaktirayProfil(id: string, telo: ProfilZaZapis): Promise<EksportProfil> {
  return api.put<EksportProfil>(`/api/export-profiles/${id}`, telo);
}

export function iztriyProfil(id: string): Promise<void> {
  return api.delete<void>(`/api/export-profiles/${id}`);
}

/** Генерира файла и го връща за сваляне, с броячите от заглавките. */
export function generirayEksport(telo: EksportZayavka): Promise<SvalenFayl> {
  return svaliFayl('/api/products/export', telo);
}
