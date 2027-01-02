import { api } from './client';

/** „Данъци“ (Р321–Р324). Ставките са десетични дроби; екранът ги пише в проценти. */
export interface TaxSettings {
  vat: { registered: boolean; rate: number };
  years: TaxYear[];

  /** „От 1 000,00 € печалба“ по правилата на текущата година — сметнато на сървъра. */
  example: { year: number; profit: number; profitTax: number; dividendTax: number; left: number };
}

export interface TaxYear {
  year: number;
  legalForm: string;
  profitRate: number;
  dividendRate: number;

  /** Годината няма свой запис: ставките са от по-ранна година или подразбирането. */
  isDefault: boolean;
}

export function vzemiDanatsi(): Promise<TaxSettings> {
  return api.get<TaxSettings>('/api/tax/settings');
}

/** `rate: null` не пипа записаната ставка. */
export function zapishiDds(telo: { registered: boolean; rate: number | null }): Promise<TaxSettings> {
  return api.put<TaxSettings>('/api/tax/vat', telo);
}

export function zapishiGodina(
  godina: number,
  telo: { legalForm: string; profitRate: number; dividendRate: number },
): Promise<TaxSettings> {
  return api.put<TaxSettings>(`/api/tax/years/${godina}`, telo);
}

export function iztriyGodina(godina: number): Promise<TaxSettings> {
  return api.delete<TaxSettings>(`/api/tax/years/${godina}`);
}
