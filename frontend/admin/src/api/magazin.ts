import { api } from './client';

/**
 * Търговските настройки на магазина (Етап 10).
 *
 * Свои от SEO настройките, защото читателят е друг: SEO екранът пипа шаблони
 * за търсачките, този — числа, които посетителят вижда в количката.
 */
export interface ShopSettings {
  /** Прагът за безплатна доставка, в евро. Нула изключва лентата. */
  freeShippingThreshold: number;
}

export function vzemiNastroykiNaMagazina(): Promise<ShopSettings> {
  return api.get<ShopSettings>('/api/shop/settings');
}

export function zapishiNastroykiNaMagazina(telo: ShopSettings): Promise<ShopSettings> {
  return api.put<ShopSettings>('/api/shop/settings', telo);
}
