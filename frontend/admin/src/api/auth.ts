import { api } from './client';

/**
 * Публичните крайни точки на удостоверяването. Стоят отделно от `api`,
 * защото тук се вика без токен — човекът още не е влязъл, а при покана
 * профилът му дори няма парола.
 */

/**
 * Заявка за нова парола. Отговорът е 204 и за непознат имейл: ако формата
 * отговаряше различно, щеше да казва кои имейли съществуват. Затова и
 * екранът показва едно и също съобщение в двата случая.
 */
export function poiskayNovaParola(email: string): Promise<void> {
  return api.post<void>('/api/auth/forgot-password', { email });
}

/**
 * Нулиране по токен от писмото. Полето е `newPassword` — нулирането сменя
 * съществуваща парола.
 */
export function zadaiNovaParola(
  email: string,
  token: string,
  parola: string,
): Promise<void> {
  return api.post<void>('/api/auth/reset-password', {
    email,
    token,
    newPassword: parola,
  });
}

/**
 * Приемане на покана. Тук полето е `password`, а не `newPassword`: профилът
 * се създава без парола и тази е първата. Разликата е в двата различни
 * типа на сървъра и не е печатна грешка.
 */
export function priemiPokana(
  email: string,
  token: string,
  parola: string,
): Promise<void> {
  return api.post<void>('/api/auth/accept-invite', { email, token, password: parola });
}

/**
 * Смяна на парола от влязъл потребител. Другите сесии падат, текущата
 * остава — затова панелът не изхвърля човека след успех.
 */
export function smeniParola(tekushta: string, nova: string): Promise<void> {
  return api.post<void>('/api/auth/change-password', {
    currentPassword: tekushta,
    newPassword: nova,
  });
}
