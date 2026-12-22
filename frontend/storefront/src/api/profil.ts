import { apiDelete, apiGet, apiPost, apiPut } from './client';

/**
 * Огледало на `AccountProfile`, `CustomerAddressItem` и заявките около тях
 * (Етап 9). Типовете се преписват ръчно по същата причина като в каталога:
 * генератор по OpenAPI би бил четвърти инструмент в сглобката заради десетина
 * типа.
 */

export interface Profil {
  email: string;
  firstName: string | null;
  lastName: string | null;
  phone: string | null;
  emailConfirmed: boolean;
  canResendConfirmation: boolean;
  createdAt: string;
}

export interface Adres {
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
  sortOrder: number;
  readyForShipping: boolean;
  readyForBilling: boolean;

  /**
   * Какво липсва за фактуриране, по имена на полета от `AddressFacts`.
   * Превеждат се на български в екрана, не тук: сървърът казва КОЕ липсва,
   * текстът е работа на изгледа.
   */
  missingForBilling: string[];
}

export interface AdresVhod {
  label: string;
  recipientName: string;
  phone: string;
  country: string;
  city: string;
  postalCode: string;
  line1: string;
  line2: string | null;
  isCompany: boolean;
  companyName: string | null;
  companyRegistrationNumber: string | null;
  companyVatNumber: string | null;
  companyResponsiblePerson: string | null;
}

export interface Potrebitel {
  id: string;
  email: string;
  firstName: string | null;
  lastName: string | null;
  roles: string[];
}

export interface VhodOtgovor {
  accessToken: string;
  accessTokenExpiresAt: string;
  user: Potrebitel;
}

export const vhod = (email: string, password: string) =>
  apiPost<VhodOtgovor>('/api/auth/login', { email, password });

export const registraciya = (
  email: string,
  password: string,
  firstName: string | null,
  lastName: string | null,
) => apiPost<VhodOtgovor>('/api/auth/register', { email, password, firstName, lastName });

export const izhod = () => apiPost<void>('/api/auth/logout');

export const az = () => apiGet<Potrebitel>('/api/auth/me');

export const zabravenaParola = (email: string) =>
  apiPost<void>('/api/auth/forgot-password', { email });

export const novaParola = (email: string, token: string, newPassword: string) =>
  apiPost<void>('/api/auth/reset-password', { email, token, newPassword });

export const potvardiImeyl = (email: string, token: string) =>
  apiPost<void>('/api/auth/confirm-email', { email, token });

export const izpratiPakPotvarzhdenie = () =>
  apiPost<void>('/api/auth/resend-confirmation');

export const smeniParola = (currentPassword: string, newPassword: string) =>
  apiPost<void>('/api/auth/change-password', { currentPassword, newPassword });

export const chetiProfil = () => apiGet<Profil>('/api/account/profile');

export const zapishiProfil = (
  firstName: string | null,
  lastName: string | null,
  phone: string | null,
) => apiPut<Profil>('/api/account/profile', { firstName, lastName, phone });

export const chetiAdresi = () => apiGet<Adres[]>('/api/account/addresses');

export const dobaviAdres = (vhodno: AdresVhod) =>
  apiPost<Adres>('/api/account/addresses', vhodno);

export const zapishiAdres = (id: string, vhodno: AdresVhod) =>
  apiPut<Adres>(`/api/account/addresses/${id}`, vhodno);

export const iztriyAdres = (id: string) =>
  apiDelete<void>(`/api/account/addresses/${id}`);

export const zadayPodrazbirane = (id: string, shipping: boolean, billing: boolean) =>
  apiPost<Adres[]>(`/api/account/addresses/${id}/default`, { shipping, billing });

// `chetiPorachki` живееше тук като `unknown[]`, докато поръчките ги нямаше.
// Етап 12 ѝ даде тип и дом: `vzemiMoitePorachki` в `api/porachka.ts`, при
// останалите неща за поръчки.

/** Празен адрес за нова форма — едно място, вместо по едно във всеки екран. */
export function prazenAdres(): AdresVhod {
  return {
    label: '',
    recipientName: '',
    phone: '',
    country: 'България',
    city: '',
    postalCode: '',
    line1: '',
    line2: null,
    isCompany: false,
    companyName: null,
    companyRegistrationNumber: null,
    companyVatNumber: null,
    companyResponsiblePerson: null,
  };
}

/** Адрес от сървъра, обърнат във форма за редакция. */
export function kamVhod(adres: Adres): AdresVhod {
  return {
    label: adres.label,
    recipientName: adres.recipientName,
    phone: adres.phone,
    country: adres.country,
    city: adres.city,
    postalCode: adres.postalCode,
    line1: adres.line1,
    line2: adres.line2,
    isCompany: adres.isCompany,
    companyName: adres.companyName,
    companyRegistrationNumber: adres.companyRegistrationNumber,
    companyVatNumber: adres.companyVatNumber,
    companyResponsiblePerson: adres.companyResponsiblePerson,
  };
}

/**
 * Имената на полетата от `AddressFacts`, преведени. Речникът е тук, а не в
 * екрана, защото и двата екрана за адреси (профилът и плащането в Етап 12) ще
 * показват едни и същи липси.
 */
const IMENA: Record<string, string> = {
  HasRecipient: 'получател',
  HasPhone: 'телефон',
  HasCountry: 'държава',
  HasCity: 'град',
  HasPostalCode: 'пощенски код',
  HasLine1: 'адрес',
  HasCompanyName: 'име на фирмата',
  HasRegistrationNumber: 'ЕИК',
  HasResponsiblePerson: 'отговорно лице',
};

export function lipsiNaBalgarski(lipsi: string[]): string {
  return lipsi.map((ime) => IMENA[ime] ?? ime).join(', ');
}
