import type { ShippingOption } from '../../api/dostavka';
import type { KartovOfis, Kurier } from './kartaNaKuriera';

/**
 * Състоянието на формата за поръчка.
 *
 * Всичко е низ, дори когато сървърът иска число или `null`: полето за въвеждане
 * връща низ, а превръщането става на едно място, при изпращане. Полуготовата
 * стойност („08“ в телефона) няма смислено число зад себе си.
 */
export interface Formata {
  email: string;
  phone: string;
  customerName: string;

  shippingCode: string;
  courierOfficeId: string | null;
  officeLabel: string;

  /** Избраният обект е автомат — тогава наложеният платеж не върви (Р241). */
  officeIsAutomat: boolean;

  /** Избраният куриер — чия карта е отворена (Р315). */
  kurier: Kurier | null;

  /** Офисът, избран от картата на куриера: стойности, не ид (Р316). */
  ofisOtKartata: KartovOfis | null;

  city: string;
  street: string;
  postalCode: string;
  note: string;

  paymentCode: string;

  wantsInvoice: boolean;
  companyName: string;
  vatNumber: string;
  companyDetails: string;

  acceptedTerms: boolean;
}

export type Pole = keyof Formata;

export type Greshki = Partial<Record<Pole, string>>;

export const PRAZNA: Formata = {
  email: '',
  phone: '',
  customerName: '',
  shippingCode: '',
  courierOfficeId: null,
  officeLabel: '',
  officeIsAutomat: false,
  kurier: null,
  ofisOtKartata: null,
  city: '',
  street: '',
  postalCode: '',
  note: '',
  paymentCode: '',
  wantsInvoice: false,
  companyName: '',
  vatNumber: '',
  companyDetails: '',
  acceptedTerms: false,
};

/**
 * Редът на полетата в обобщението на грешките.
 *
 * Не е азбучен и не е случаен: това е редът, в който полетата стоят на екрана.
 * Обобщение, подредено другояче, праща човека нагоре-надолу (Р135).
 */
export const REDAT: Pole[] = [
  'email',
  'phone',
  'customerName',
  'shippingCode',
  'courierOfficeId',
  'city',
  'street',
  'paymentCode',
  'companyName',
  'vatNumber',
  'acceptedTerms',
];

/** Човешките имена на полетата — за обобщението с връзките най-горе. */
export const IMENA: Record<Pole, string> = {
  email: 'Имейл',
  phone: 'Телефон',
  customerName: 'Име и фамилия',
  shippingCode: 'Начин на доставка',
  courierOfficeId: 'Офис или автомат',
  officeLabel: 'Офис',
  officeIsAutomat: 'Офис',
  kurier: 'Куриер',
  ofisOtKartata: 'Офис или автомат',
  city: 'Град',
  street: 'Улица',
  postalCode: 'Пощенски код',
  note: 'Бележка',
  paymentCode: 'Начин на плащане',
  wantsInvoice: 'Фактура',
  companyName: 'Фирма',
  vatNumber: 'ЕИК или ДДС номер',
  companyDetails: 'Данни за фактура',
  acceptedTerms: 'Общи условия',
};

/**
 * Прилича ли на имейл.
 *
 * Нарочно хлабаво, както на сървъра: един маймунски знак, нещо преди него,
 * точка след него. Строгата проверка по RFC отхвърля валидни адреси, а
 * единственият истински тест е писмото, което тръгва.
 */
export function lichiNaImeyl(stoynost: string): boolean {
  const podryazan = stoynost.trim();
  const maymuna = podryazan.indexOf('@');

  if (maymuna <= 0 || maymuna !== podryazan.lastIndexOf('@')) {
    return false;
  }

  const sled = podryazan.slice(maymuna + 1);

  return sled.includes('.') && !sled.startsWith('.') && !sled.endsWith('.');
}

/**
 * Прилича ли на телефон: поне осем цифри, каквито и да са разделителите.
 *
 * Не се проверява български формат: клиент от чужбина с адрес в България е
 * рядък, но не невъзможен, а форма, която го отхвърля, го отхвърля окончателно.
 */
export function lichiNaTelefon(stoynost: string): boolean {
  return (stoynost.match(/\d/g) ?? []).length >= 8;
}

/**
 * Проверка на цялата форма.
 *
 * ПОВТАРЯ `CheckoutValidation` на сървъра — нарочно. Сървърът е истината (той
 * отказва поръчката), клиентът е удобството (той не чака мрежата). Опитът да
 * се сведе до едно място или праща всяко натискане на клавиш до сървъра, или
 * оставя човека да разбере за празното поле чак след натискането.
 *
 * `metod` идва отвън, защото „иска ли офис“ е свойство на метода в базата, не
 * предположение по кода му.
 */
export function proveri(formata: Formata, metod: ShippingOption | null): Greshki {
  const greshki: Greshki = {};

  if (formata.email.trim() === '') {
    greshki.email = 'Въведи имейл — там отива потвърждението.';
  } else if (!lichiNaImeyl(formata.email)) {
    greshki.email = 'Това не прилича на имейл. Липсва „@“ или нещо след него.';
  }

  if (formata.phone.trim() === '') {
    greshki.phone = 'Въведи телефон — куриерът се обажда преди доставка.';
  } else if (!lichiNaTelefon(formata.phone)) {
    greshki.phone = 'Телефонът изглежда непълен.';
  }

  if (formata.customerName.trim() === '') {
    greshki.customerName = 'Въведи име и фамилия на получателя.';
  }

  if (formata.shippingCode === '') {
    greshki.shippingCode = 'Избери начин на доставка.';
  }

  // От картата или от списъка — и двете са избор (Р316).
  if (metod?.requiresOffice === true && formata.courierOfficeId === null && formata.ofisOtKartata === null) {
    greshki.courierOfficeId = metod.code === 'locker'
      ? 'Избери автомат за този начин на доставка.'
      : 'Избери офис за този начин на доставка.';
  }

  // Градът се иска и при двата вида: до адрес — за адреса, до офис — защото
  // офисът се търси по град.
  if (metod !== null && !metod.requiresOffice) {
    if (formata.city.trim() === '') {
      greshki.city = 'Въведи град.';
    }

    if (formata.street.trim() === '') {
      greshki.street = 'Въведи улица, номер и — ако има — вход и етаж.';
    }
  }

  if (formata.paymentCode === '') {
    greshki.paymentCode = 'Избери начин на плащане.';
  }

  if (formata.wantsInvoice) {
    if (formata.companyName.trim() === '') {
      greshki.companyName = 'Въведи име на фирмата.';
    }

    if (formata.vatNumber.trim() === '') {
      greshki.vatNumber = 'Въведи ЕИК или ДДС номер.';
    }
  }

  if (!formata.acceptedTerms) {
    greshki.acceptedTerms = 'Приеми общите условия, за да продължиш.';
  }

  return greshki;
}

/**
 * Проверка на ЕДНО поле — при напускането му (Р135).
 *
 * Минава през цялата проверка и взима само своята грешка. По-дълго е от
 * нужното, но е едно правило: отделна проверка за полето се разминава с
 * общата при първата промяна.
 */
export function proveriPole(
  pole: Pole,
  formata: Formata,
  metod: ShippingOption | null,
): string | null {
  return proveri(formata, metod)[pole] ?? null;
}

/**
 * Може ли плащането да върви с избраната доставка (Р117).
 *
 * Несъвместимото не се крие, а се показва изключено с причина: изчезнал
 * вариант оставя човека да се чуди дали не е сбъркал нещо.
 */
export function vazmozhnoLiE(
  nesavmestimi: readonly string[],
  shippingCode: string,
  kodNaPlashtaneto?: string,
  kamAvtomat = false,
): boolean {
  // Автоматът не приема пари, какъвто и да е кодът на метода (Р241): собствен
  // метод с офис може да предложи и автомат. Сървърът го проверява пак.
  if (kamAvtomat && kodNaPlashtaneto === 'cod') {
    return false;
  }

  return !nesavmestimi.includes(shippingCode);
}
