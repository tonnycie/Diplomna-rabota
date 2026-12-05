import type { AuditEntry } from './audit';
import { api } from './client';
import type { PagedResult } from './client';

/**
 * `role` е единствено число, защото по решение Р11 всеки носи точно една от
 * трите роли. Може да е null за профил, на който ролята е отнета — Identity
 * го допуска, затова типът го допуска.
 */
export interface UserListItem {
  id: string;
  email: string;
  firstName: string | null;
  lastName: string | null;
  fullName: string;
  role: string | null;
  isActive: boolean;
  hasPassword: boolean;
  createdAt: string;
  lastLoginAt: string | null;
}

export interface UserDetail extends UserListItem {
  activeSessions: number;
  recentActivity: AuditEntry[];
}

export interface UserFilters {
  search: string;
  /** Българското име на ролята, както я пази Identity. */
  role: string;
  /** '' за всички, иначе 'true' или 'false' — стойността идва от <select>. */
  isActive: string;
  page: number;
  pageSize: number;
}

/**
 * Състоянието на профил. Стои тук, а не във всеки екран, защото е решение,
 * не представяне: активен профил без парола значи изпратена, но неприета
 * покана — нито грешка, нито готов профил. Таблицата го показва с цвят,
 * детайлът с бадж; кодът е един и същ.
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

  // Празните филтри нарочно не се изпращат: `?role=` би стигнало до
  // валидатора като подадена, но непозната роля.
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

export function vzemiPotrebitel(id: string): Promise<UserDetail> {
  return api.get<UserDetail>(`/api/users/${id}`);
}

export interface UserChange {
  firstName: string | null;
  lastName: string | null;
  role: string;
}

export function redaktirayPotrebitel(id: string, promyana: UserChange): Promise<UserDetail> {
  return api.put<UserDetail>(`/api/users/${id}`, promyana);
}

export interface NovPotrebitel extends UserChange {
  email: string;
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
