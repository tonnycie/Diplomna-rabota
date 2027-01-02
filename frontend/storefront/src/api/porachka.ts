import { apiGet, apiPost } from './client';

/**
 * Поръчката — създаване, купон, четене (Етап 12).
 *
 * Типовете следват `OrderDtos.cs`. Сметките не се правят тук: екранът показва
 * числата, които сървърът върна, и нито едно свое. Това е правилото, заради
 * което на checkout-а „не се появява нито едно ново число“ (решение 7 и 11 на
 * макета) — ако фронтендът смята, рано или късно ще смята различно.
 */

export interface CreateOrderRequest {
  /**
   * Ключ за идемпотентност (Р137). Съставя се ВЕДНЪЖ при отваряне на екрана и
   * се праща при всеки опит: блокираният бутон не спира презареждане, двойно
   * щракване по бавна мрежа или натиснат „назад“.
   */
  idempotencyKey: string;

  email: string;
  phone: string;
  customerName: string;

  shippingCode: string;
  courierOfficeId: string | null;
  city: string | null;
  street: string | null;
  postalCode: string | null;
  note: string | null;

  paymentCode: string;
  couponCode: string | null;

  wantsInvoice: boolean;
  companyName: string | null;
  vatNumber: string | null;
  companyDetails: string | null;

  acceptedTerms: boolean;

  /**
   * Сумата, която клиентът ВИЖДА на екрана. Сървърът я сверява и отказва при
   * разминаване (Р96): поръчка, минала тихо по стара цена, е най-скъпият
   * възможен дефект.
   */
  expectedTotal: number;

  /**
   * Офисът, избран от картата на куриера (Р316) — стойности, не ид; тогава
   * `courierOfficeId` е празно. И двете наведнъж сървърът отказва.
   */
  carrierOffice: {
    carrier: string;
    code: string;
    name: string;
    isAutomat: boolean;
    city: string;
    address: string;
  } | null;
}

export interface OrderCreated {
  id: string;
  number: string;

  /** Токенът за четене без вход (Р141). Пази се за адреса на „Готово“. */
  token: string;

  status: string;
  paymentState: string;
  total: number;
  paymentMessage: string | null;
}

export interface OrderItemView {
  id: string;
  productId: string | null;
  productVariantId: string | null;
  productName: string;
  productSlug: string | null;
  variantLabel: string | null;
  sku: string | null;
  imageMediaAssetId: string | null;
  quantity: number;
  unitPrice: number;
  unitPriceLeva: number;
  lineTotal: number;
  lineTotalLeva: number;
  engravingText: string | null;
}

export interface OrderView {
  id: string;
  number: string;
  status: string;
  paymentState: string;
  createdAt: string;

  email: string;
  phone: string;
  customerName: string;

  shippingCode: string;
  shippingName: string;
  carrier: string | null;
  officeLabel: string | null;
  city: string | null;
  street: string | null;
  postalCode: string | null;
  note: string | null;

  deliveryFrom: string;
  deliveryTo: string;

  paymentCode: string;
  paymentName: string;

  subtotal: number;
  subtotalLeva: number;
  discount: number;
  shippingCost: number;
  total: number;
  totalLeva: number;
  netAmount: number;
  taxAmount: number;
  vatRate: number;

  couponCode: string | null;
  wantsInvoice: boolean;
  companyName: string | null;
  vatNumber: string | null;
  companyDetails: string | null;

  items: OrderItemView[];
}

export interface OrderSummary {
  id: string;
  number: string;
  status: string;
  paymentState: string;
  createdAt: string;
  total: number;
  totalLeva: number;
  itemCount: number;
  shippingName: string;
}

/**
 * Какво казва сървърът за въведения код.
 *
 * `thresholdLost` е отделно поле, а не текст в `message`: екранът го показва
 * различно — предупреждение до сумата, не грешка до полето (Р132, критерий
 * 11). Отстъпката ВАЖИ, просто доставката вече не е безплатна.
 */
export interface CouponPreview {
  applies: boolean;
  code: string;
  discount: number;
  discountLeva: number;
  subtotal: number;
  shippingCost: number;
  total: number;
  totalLeva: number;
  thresholdLost: boolean;
  errorCode: string;
  message: string;

  /** ДДС в `total`, от сървъра — браузърът не смята данък (Р112). */
  vatAmount: number;
}

export function sazdayPorachka(zayavka: CreateOrderRequest): Promise<OrderCreated> {
  return apiPost<OrderCreated>('/api/orders', zayavka);
}

export function proveriKupon(kod: string, shippingCode: string): Promise<CouponPreview> {
  return apiPost<CouponPreview>('/api/orders/coupon', { code: kod, shippingCode });
}

export function vzemiPorachka(nomer: string, token?: string | null): Promise<OrderView> {
  const opashka = token ? `?token=${encodeURIComponent(token)}` : '';

  return apiGet<OrderView>(`/api/orders/${encodeURIComponent(nomer)}${opashka}`);
}

export function vzemiMoitePorachki(): Promise<OrderSummary[]> {
  return apiGet<OrderSummary[]>('/api/account/orders');
}

/**
 * Отмяна от клиента (Етап 13, Р147).
 *
 * Прозорецът се мери по СЪСТОЯНИЕТО, не по часовник, и правилото живее на
 * сървъра. Витрината само крие бутона, когато няма смисъл — а когато сървърът
 * откаже, показва неговото съобщение.
 */
export function otkazhiPorachka(nomer: string): Promise<void> {
  return apiPost<void>(`/api/account/orders/${encodeURIComponent(nomer)}/cancel`, {});
}

/**
 * Адресът на фактурата.
 *
 * Връща адрес, а не съдържание: документът се отваря в нов раздел и се печата
 * оттам. Токенът е нужен само на гост — влезлият клиент се разпознава по
 * профила си (Р141).
 */
export function adresNaFakturata(nomer: string, token?: string | null): string {
  const opashka = token ? `?token=${encodeURIComponent(token)}` : '';

  return `/api/orders/${encodeURIComponent(nomer)}/faktura${opashka}`;
}

/**
 * Ключ за идемпотентност: `crypto.randomUUID` там, където го има, иначе
 * време плюс случайно число.
 *
 * Запасният вариант не е от свръхпредпазливост: `randomUUID` го няма в
 * контекст без HTTPS, а разработката върви по http://localhost. Без него
 * екранът би гърмял точно там, където се пробва.
 */
export function novKlyuch(): string {
  if (typeof crypto !== 'undefined' && typeof crypto.randomUUID === 'function') {
    return crypto.randomUUID();
  }

  return `${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 12)}`;
}

/**
 * Човешкият текст за кодовете на грешки от сървъра.
 *
 * Тук, а не в екрана: същите кодове идват и при проверка на купон, и при
 * поръчване (Р134), а едно съобщение, написано на две места, се разминава.
 */
export const GRESHKI: Record<string, string> = {
  'order.cart_empty': 'Количката е празна.',
  'order.out_of_stock': 'Някой от артикулите вече не е наличен в избраното количество.',
  'order.price_changed': 'Сумата се промени. Провери поръчката и опитай пак.',
  'order.payment_declined': 'Плащането не мина. Опитай с друга карта или избери друг начин.',
  'checkout.office_required': 'Избери офис за този начин на доставка.',
  'checkout.office_mismatch': 'Избраният офис не върви с този начин на доставка. Избери друг.',
  'checkout.shipping_not_found':
    'Избраният начин на доставка вече не е наличен. Избрахме първия възможен — провери и опитай пак.',
  'checkout.payment_not_found':
    'Избраният начин на плащане вече не е наличен. Избрахме първия възможен — провери и опитай пак.',
  'checkout.address_required': 'Въведи град и улица за доставка до адрес.',
  'checkout.terms_required': 'Приеми общите условия, за да продължиш.',
  'checkout.incompatible_payment': 'Този начин на плащане не върви с избраната доставка.',
  'coupon.not_found': 'Няма такъв код.',
  'coupon.expired': 'Срокът на кода е изтекъл.',
  'coupon.below_minimum': 'Поръчката е под минимума за този код.',
  'coupon.limit_reached': 'Кодът е изчерпан.',
  'coupon.not_applicable': 'Кодът не важи за нищо в количката.',
  'coupon.already_used': 'Вече си ползвал този код.',
};

export function kazhiGreshka(kod: string | undefined, zapasen: string): string {
  return (kod && GRESHKI[kod]) ?? zapasen;
}
