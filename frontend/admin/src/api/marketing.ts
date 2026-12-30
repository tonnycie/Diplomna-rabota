import { api, svaliFayl } from './client';

/**
 * Екранът „Маркетинг → Имейли“ (решение 11): кои системни писма тръгват.
 *
 * `locked` са писмата за сигурност (`user.*`): виждат се, но не се
 * изключват — без „Нова парола“ човек няма как да си върне достъпа.
 */
export interface MarketingEmail {
  kind: string;
  name: string;
  description: string;

  /** До кого отива, с думи: „Клиента“, „Търговеца“. */
  to: string;

  /** Кога тръгва, с думи: „При преход към „Приета““. */
  trigger: string;

  enabled: boolean;
  locked: boolean;
}

export function vzemiPismata(): Promise<MarketingEmail[]> {
  return api.get<MarketingEmail[]>('/api/marketing/emails');
}

export function smeniPismo(kind: string, enabled: boolean): Promise<MarketingEmail> {
  return api.post<MarketingEmail>(`/api/marketing/emails/${kind}`, { enabled });
}

/**
 * HTML-ът на писмото с примерни данни — за iframe-а на прегледа. Тегли се с
 * авторизация (отговорът е text/html, не JSON, затова не минава през `api`).
 */
export async function vzemiPregledNaPismo(kind: string): Promise<string> {
  const fayl = await svaliFayl(`/api/marketing/emails/${kind}/preview`);

  return fayl.blob.text();
}
