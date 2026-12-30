import { api } from './client';

/**
 * Ролите с правата им (решение 8). Правата са петте политики на сървъра;
 * системните роли са заключени — нито името, нито правата им се сменят.
 */
export interface Rolya {
  id: string;
  name: string;
  description: string | null;
  isSystem: boolean;
  usersCount: number;
  policies: string[];
}

/**
 * Българските имена и по едно изречение какво отключва всяко право
 * (имената са от описанията в `Policies.cs`).
 */
export const PRAVA: { kod: string; ime: string; opisanie: string }[] = [
  {
    kod: 'policy.admin',
    ime: 'Администриране',
    opisanie: 'Потребители, роли, настройки на сайта и дневникът на действията.',
  },
  {
    kod: 'policy.catalog',
    ime: 'Каталог',
    opisanie: 'Продукти, категории, атрибути, марки и промени по файловете.',
  },
  {
    kod: 'policy.orders',
    ime: 'Поръчки',
    opisanie: 'Поръчки, склад, купони и клиенти.',
  },
  {
    kod: 'policy.content',
    ime: 'Съдържание',
    opisanie: 'Страници, блог и менюта.',
  },
  {
    kod: 'policy.staff',
    ime: 'Служител',
    opisanie: 'Влизане в панела: таблото, библиотеката с файлове и четенето на каталога.',
  },
];

export function imeNaPravo(kod: string): string {
  return PRAVA.find((pravo) => pravo.kod === kod)?.ime ?? kod;
}

export function vzemiRoli(): Promise<Rolya[]> {
  return api.get<Rolya[]>('/api/roles');
}

export interface NovaRolya {
  name: string;
  description: string | null;
  policies: string[];
}

export function sazdayRolya(nova: NovaRolya): Promise<Rolya> {
  return api.post<Rolya>('/api/roles', nova);
}

/** Името не се сменя — то е ключът в токените и в базата. */
export function redaktirayRolya(
  id: string,
  promyana: { description: string | null; policies: string[] },
): Promise<Rolya> {
  return api.put<Rolya>(`/api/roles/${id}`, promyana);
}

/** Само несистемна роля без потребители — иначе сървърът отказва с 409. */
export function iztriyRolya(id: string): Promise<void> {
  return api.delete<void>(`/api/roles/${id}`);
}
