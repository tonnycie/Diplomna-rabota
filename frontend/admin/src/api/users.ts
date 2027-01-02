import type { AuditEntry } from './audit';
import { api } from './client';
import type { PagedResult } from './client';

/**
 * Адрес от книгата на клиента, както го връща `GET /api/users/{id}/addresses`
 * — същата форма като профилната зона на витрината, с фирмените данни за
 * българска фактура (Етап 9).
 */
export interface AdresNaKlient {
  id: string;
  label: string;
  recipientName: string;
  phone: string;
  country: string;
  city: string;
  postalCode: string;
  line1: string;
  line2: string | null;
  isDefaultShipping: boolean;
  isDefaultBilling: boolean;
  isCompany: boolean;
  companyName: string | null;
  companyRegistrationNumber: string | null;
  companyVatNumber: string | null;
  companyResponsiblePerson: string | null;
}

/**
 * `role` е единствено число, защото по решение Р11 всеки носи точно една
 * роля. Може да е null за профил, на който ролята е отнета — Identity го
 * допуска, затова типът го допуска.
 */
export interface UserListItem {
  id: string;
  email: string;
  /** Истинското потребителско име (решение 5) — за вход и за показване. */
  username: string;
  firstName: string | null;
  lastName: string | null;
  fullName: string;
  role: string | null;
  isActive: boolean;
  hasPassword: boolean;
  /** Null значи вграденото SVG „човече“ (решение 15). */
  avatarUrl: string | null;
  /** Броят поръчки по имейл, по правилото на Р160 (решение 4). */
  orders: number;
  createdAt: string;
  lastLoginAt: string | null;
}

export interface UserDetail extends UserListItem {
  avatarMediaFileId: string | null;
  /** Null значи „няма запис“ — профил отпреди съгласията (решение 10). */
  termsAcceptedAt: string | null;
  privacyAcceptedAt: string | null;
  newsletterSubscribed: boolean;
  activeSessions: number;
  recentActivity: AuditEntry[];
}

export interface UserFilters {
  search: string;
  /** Името на ролята, както я пази базата — вече всяка, не само трите. */
  role: string;
  /** '' за всички, иначе 'true' или 'false' — стойността идва от <select>. */
  isActive: string;
  page: number;
  pageSize: number;
}

/**
 * Състоянието на профил. Стои тук, а не във всеки екран, защото е решение,
 * не представяне: активен профил без парола значи изпратена, но неприета
 * покана — нито грешка, нито готов профил.
 */
export type SastoyanieKod = 'aktiven' | 'chaka_pokana' | 'izklyuchen';

export function sastoyanieNaProfil(red: UserListItem): SastoyanieKod {
  if (!red.isActive) {
    return 'izklyuchen';
  }

  if (!red.hasPassword) {
    return 'chaka_pokana';
  }

  return 'aktiven';
}

export const SASTOYANIE_TEKST: Record<SastoyanieKod, string> = {
  aktiven: 'Активен',
  chaka_pokana: 'Чака покана',
  izklyuchen: 'Изключен',
};

export function tarsiPotrebiteli(filtri: UserFilters): Promise<PagedResult<UserListItem>> {
  const zapitvane = new URLSearchParams({
    page: String(filtri.page),
    pageSize: String(filtri.pageSize),
  });

  // Празните филтри нарочно не се изпращат.
  const tarsene = filtri.search.trim();

  if (tarsene) {
    zapitvane.set('search', tarsene);
  }

  if (filtri.role) {
    zapitvane.set('role', filtri.role);
  }

  if (filtri.isActive) {
    zapitvane.set('isActive', filtri.isActive);
  }

  return api.get<PagedResult<UserListItem>>(`/api/users?${zapitvane}`);
}

/** Броячите „Всички (N) | роля (X)…“ над таблицата (решение 2). */
export interface UserCounts {
  total: number;
  roles: { role: string; count: number }[];
}

export function vzemiBroyachiteNaPotrebitelite(): Promise<UserCounts> {
  return api.get<UserCounts>('/api/users/counts');
}

export function vzemiPotrebitel(id: string): Promise<UserDetail> {
  return api.get<UserDetail>(`/api/users/${id}`);
}

export interface UserChange {
  firstName: string | null;
  lastName: string | null;
  role: string;
  /** Null маха снимката — връща вграденото SVG (решение 15). */
  avatarMediaFileId: string | null;
}

export function redaktirayPotrebitel(id: string, promyana: UserChange): Promise<UserDetail> {
  return api.put<UserDetail>(`/api/users/${id}`, promyana);
}

export interface NovPotrebitel {
  email: string;
  firstName: string | null;
  lastName: string | null;
  role: string;
  /** Празно значи, че сървърът го извежда от имейла (решение 5). */
  username: string | null;
}

/** Създава профил без парола и праща покана — решение Р9. */
export function sazdayPotrebitel(nov: NovPotrebitel): Promise<UserDetail> {
  return api.post<UserDetail>('/api/users', nov);
}

export function smeniAktivnost(id: string, aktiven: boolean): Promise<void> {
  return api.post<void>(`/api/users/${id}/${aktiven ? 'activate' : 'deactivate'}`);
}

export function otmeniSesiite(id: string): Promise<void> {
  return api.post<void>(`/api/users/${id}/revoke-sessions`);
}

export function izpratiPokanaOtnovo(id: string): Promise<void> {
  return api.post<void>(`/api/users/${id}/resend-invite`);
}

/**
 * Истинско изтриване (решение 6). Сървърът отказва с 409 за себе си, за
 * последния активен администратор и за профил с поръчки — екранът показва
 * причината от отговора.
 */
export function iztriyPotrebitel(id: string): Promise<void> {
  return api.delete<void>(`/api/users/${id}`);
}

/**
 * „Парола“ (решение 7): връзка за смяна по потока на забравената парола.
 * Админът никога не вижда и не задава парола (Р9).
 */
export function izpratiVrazkaZaParola(id: string): Promise<void> {
  return api.post<void>(`/api/users/${id}/send-password-reset`);
}

/** Адресната книга на профила — само за четене, с фирмените данни. */
export function vzemiAdresite(id: string): Promise<AdresNaKlient[]> {
  return api.get<AdresNaKlient[]>(`/api/users/${id}/addresses`);
}
