import { api } from './client';

/** Процент или сума (Р131). */
export const VIDOVE = {
  procent: 'Percent',
  suma: 'Amount',
} as const;

/** Върху какво важи купонът. */
export const OBHVATI = {
  vsichko: 'All',
  kategoriya: 'Category',
  marka: 'Brand',
} as const;

export interface Coupon {
  id: string;
  code: string;
  name: string | null;

  /** `Percent` или `Amount`. */
  kind: string;

  /**
   * Дроб при процент (0,15 за петнайсет процента), евро при сума.
   *
   * Същата конвенция като ставката на ДДС (Р110), по същата причина: „15“
   * вместо „0,15“ подарява петнайсет пъти цената.
   */
  value: number;

  /** Праг; нула значи „няма праг“. */
  minimumSubtotal: number;

  validFrom: string | null;

  /** До кога, ВКЛЮЧИТЕЛНО: купон „до 31 декември“ важи целия ден. */
  validTo: string | null;

  /** Таван общо; нула значи „без таван“. */
  maxRedemptions: number;

  /** Таван на клиент; нула значи „без таван“. */
  maxPerCustomer: number;

  scope: string;
  scopeId: string | null;

  /** Името на категорията или марката — за да не показва екранът ид. */
  scopeName: string | null;

  isActive: boolean;

  /** Колко пъти е ползван. Чете се от употребите, не е поле (Р133). */
  redemptions: number;
}

export type CouponInput = Omit<Coupon, 'id' | 'scopeName' | 'redemptions'>;

export function vzemiKuponi(): Promise<Coupon[]> {
  return api.get<Coupon[]>('/api/coupons');
}

export function sazdayKupon(telo: CouponInput): Promise<Coupon> {
  return api.post<Coupon>('/api/coupons', telo);
}

export function zapishiKupon(id: string, telo: CouponInput): Promise<Coupon> {
  return api.put<Coupon>(`/api/coupons/${id}`, telo);
}

export function iztriyKupon(id: string): Promise<void> {
  return api.delete<void>(`/api/coupons/${id}`);
}

/**
 * „15%“ или „10,00 €“ — стойността, както търговецът я чете.
 *
 * Процентът се ПОКАЗВА като проценти, макар да се пази като дроб: дробта е
 * вярната форма за сметките, процентът — за очите.
 */
export function opishiStoynost(kupon: Coupon): string {
  return kupon.kind === VIDOVE.procent
    ? `${Math.round(kupon.value * 100)}%`
    : `${kupon.value.toFixed(2).replace('.', ',')} €`;
}

/**
 * Защо купонът не важи ДНЕС — или празно, ако важи.
 *
 * Отделно от `isActive`: изключен купон и изтекъл купон изглеждат еднакво в
 * списъка, но се поправят различно.
 */
export function zashtoNeVazhi(kupon: Coupon): string {
  if (!kupon.isActive) {
    return 'изключен';
  }

  const dnes = new Date();

  if (kupon.validFrom !== null && new Date(kupon.validFrom) > dnes) {
    return 'още не е започнал';
  }

  if (kupon.validTo !== null) {
    const kray = new Date(kupon.validTo);
    kray.setHours(23, 59, 59, 999);

    if (kray < dnes) {
      return 'изтекъл';
    }
  }

  if (kupon.maxRedemptions > 0 && kupon.redemptions >= kupon.maxRedemptions) {
    return 'изчерпан';
  }

  return '';
}
