import { api } from './client';

/**
 * Търговските настройки на магазина (Етап 10, разширени в Етап 11).
 *
 * Свои от SEO настройките, защото читателят е друг: SEO екранът пипа шаблони
 * за търсачките, този — числа, които посетителят вижда в количката и на
 * плащането.
 */
export interface ShopSettings {
  /** Прагът за безплатна доставка, в евро. Нула изключва лентата. */
  freeShippingThreshold: number;

  /** Ставката на ДДС като ДЕСЕТИЧНА ДРОБ: 0,20 за двайсет процента. */
  vatRate: number;

  /** След кой час поръчката тръгва на следващия работен ден. */
  cutOffHour: number;

  bankName: string;
  bankIban: string;
  bankBic: string;
  bankHolder: string;

  /**
   * `google_product_category` за фидовете (задача „Експорт/импорт“, решение
   * 1): ЕДНА обща стойност за магазина. Празно = атрибутът не се праща.
   */
  googleProductCategory: string;
}

export function vzemiNastroykiNaMagazina(): Promise<ShopSettings> {
  return api.get<ShopSettings>('/api/shop/settings');
}

/**
 * Записът от „Магазин“ вече не праща ставката на ДДС: тя е в „Данъци“ (Р321), а
 * липсващото поле сървърът не пипа (Р250).
 */
export function zapishiNastroykiNaMagazina(telo: Omit<ShopSettings, 'vatRate'>): Promise<ShopSettings> {
  return api.put<ShopSettings>('/api/shop/settings', telo);
}

// --- Методи на доставка ---------------------------------------------------

export interface ShippingMethod {
  id: string;
  code: string;
  name: string;
  description: string | null;
  carrier: string | null;
  price: number;

  /**
   * Свой праг. **null значи „ползвай общия“**, а **0 значи „винаги
   * безплатна“** — две различни неща, и екранът ги различава.
   */
  freeOver: number | null;

  leadTimeDaysMin: number;
  leadTimeDaysMax: number;
  requiresOffice: boolean;
  isActive: boolean;
  sortOrder: number;

  /** Колко плаща магазинът на куриера за пратка, без ДДС (Р325); `null` — не е въведено. */
  courierCost: number | null;
}

export type ShippingMethodInput = Omit<ShippingMethod, 'id'>;

export function vzemiMetodiNaDostavka(): Promise<ShippingMethod[]> {
  return api.get<ShippingMethod[]>('/api/shipping/methods');
}

export function sazdayMetodNaDostavka(telo: ShippingMethodInput): Promise<ShippingMethod> {
  return api.post<ShippingMethod>('/api/shipping/methods', telo);
}

export function zapishiMetodNaDostavka(
  id: string,
  telo: ShippingMethodInput,
): Promise<ShippingMethod> {
  return api.put<ShippingMethod>(`/api/shipping/methods/${id}`, telo);
}

export function iztriyMetodNaDostavka(id: string): Promise<void> {
  return api.delete<void>(`/api/shipping/methods/${id}`);
}

// --- Класове за доставка (Р318) ---------------------------------------------

/** Клас за доставка: обща надбавка към доставката за група продукти. */
export interface ShippingClass {
  id: string;
  name: string;
  description: string | null;

  /** Надбавката в евро, с ДДС. Нулата е позволена. */
  surcharge: number;
  sortOrder: number;

  /** На колко продукта е класът — използван клас не се трие. */
  productCount: number;
}

export type ShippingClassInput = Omit<ShippingClass, 'id' | 'productCount'>;

/** Чете се и от редактора: менюто в продукта изрежда класовете. */
export function vzemiKlasove(): Promise<ShippingClass[]> {
  return api.get<ShippingClass[]>('/api/shipping/classes');
}

export function sazdayKlas(telo: ShippingClassInput): Promise<ShippingClass> {
  return api.post<ShippingClass>('/api/shipping/classes', telo);
}

export function zapishiKlas(id: string, telo: ShippingClassInput): Promise<ShippingClass> {
  return api.put<ShippingClass>(`/api/shipping/classes/${id}`, telo);
}

export function iztriyKlas(id: string): Promise<void> {
  return api.delete<void>(`/api/shipping/classes/${id}`);
}

// --- Начини на плащане ----------------------------------------------------

export interface PaymentMethod {
  id: string;
  code: string;
  name: string;
  description: string | null;
  surcharge: number;
  isActive: boolean;
  sortOrder: number;
}

export type PaymentMethodInput = Omit<PaymentMethod, 'id'>;

export function vzemiNachiniNaPlashtane(): Promise<PaymentMethod[]> {
  return api.get<PaymentMethod[]>('/api/payment/methods');
}

export function sazdayNachinNaPlashtane(telo: PaymentMethodInput): Promise<PaymentMethod> {
  return api.post<PaymentMethod>('/api/payment/methods', telo);
}

export function zapishiNachinNaPlashtane(
  id: string,
  telo: PaymentMethodInput,
): Promise<PaymentMethod> {
  return api.put<PaymentMethod>(`/api/payment/methods/${id}`, telo);
}

export function iztriyNachinNaPlashtane(id: string): Promise<void> {
  return api.delete<void>(`/api/payment/methods/${id}`);
}
