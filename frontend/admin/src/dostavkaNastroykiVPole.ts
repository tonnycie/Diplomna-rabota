/**
 * „Доставка и плащане“ и „Магазин · Доставка и данък“ в полета и обратно.
 * Чисти функции, без React: проверяват се отделно и казват същото като
 * сървъра (таблицата „Какво приема всяко поле“, Р238).
 *
 * Числата стоят като НИЗОВЕ: `<input type="number">` превръщаше изтрито поле
 * в 0 и запетаята в празно, тоест в безплатна доставка (НП1). Празното е
 * отделно състояние от нулата и се казва до полето.
 */
import { otPole } from './cenaVPole';
import { otCyalo } from './inventarVPole';
import type {
  PaymentMethod,
  PaymentMethodInput,
  ShippingClass,
  ShippingClassInput,
  ShippingMethod,
  ShippingMethodInput,
  ShopSettings,
} from './api/magazin';

/** Таваните — същите като `ShippingLimits` на сървъра. */
export const LIMITI = {
  kod: 40,
  ime: 120,
  opisanie: 300,
  prevozvach: 60,
  cena: 999.99,
  prag: 10_000,
  srok: 90,
  podredba: 9999,
  chas: 23,

  // Класът за доставка — `ShippingClassLimits` на сървъра.
  klasIme: 60,
  klasOpisanie: 200,
} as const;

/** Кодовете, по които работят правилата, доставчиците и писмата (Р244). */
export const VGRADENI_DOSTAVKA = ['office', 'address', 'locker'] as const;
export const VGRADENI_PLASHTANE = ['cod', 'bank', 'card'] as const;

/** Превозвачите, които имат офиси. Свободно написано „Speedy“ не би намерило нито един. */
export const PREVOZVACHI = ['Еконт', 'Спиди'] as const;

export const TEKST = {
  kod: 'Кодът е от латински букви, цифри и тирета, до 40 знака.',
  ime: 'Името е задължително, до 120 знака.',
  opisanie: 'Редът под името е до 300 знака.',
  prevozvach: 'Превозвачът е до 60 знака.',
  cenaLipsva: 'Въведи цена. Нула значи безплатна доставка.',
  cena: 'Цената е от 0 до 999,99 €, с до две цифри след запетаята.',
  prag: 'Прагът е от 0 до 10 000 €, с до две цифри след запетаята.',
  srok: 'Срокът е цяло число от 0 до 90 работни дни.',
  srokRazmenen: 'Най-много не може да е под най-малко.',
  podredba: 'Подредбата е цяло число от 0 до 9999.',
  podredbaPodskazka:
    'По-малкото е по-напред. Първият включен метод е избран по подразбиране за клиента.',
  posledenVklyuchen: 'Това е последният включен метод. Без него никой не може да поръча.',
  obshtPrag: 'Прагът е от 0 до 10 000 €, с до две цифри след запетаята. Нула изключва лентата.',
  chas: 'Цяло число от 0 до 23.',
  kurier: 'Платеното на куриера е от 0 до 999,99 €, с до две цифри след запетаята.',
  klasIme: 'Името е задължително, до 60 знака.',
  klasOpisanie: 'Описанието е до 200 знака.',
  nadbavkaLipsva: 'Въведи надбавка. Нула значи без надбавка.',
  nadbavka: 'Надбавката е от 0 до 999,99 €, с до две цифри след запетаята.',
} as const;

/** Кодът, какъвто го пази сървърът: без краищата и с малки букви. */
export function normaliziraiKod(kod: string): string {
  return kod.trim().toLowerCase();
}

export function kodatEVaren(kod: string): boolean {
  const normaliziran = normaliziraiKod(kod);

  return normaliziran.length <= LIMITI.kod && /^[a-z0-9][a-z0-9-]*$/.test(normaliziran);
}

/**
 * Иска ли кодът офис по природа: `office` и `locker` — да, `address` — не,
 * друг — по избор (null). Същото като `OfficeRules.IskaOfis`.
 */
export function iskaOfisPoKod(kod: string): boolean | null {
  const normaliziran = normaliziraiKod(kod);

  if (normaliziran === 'office' || normaliziran === 'locker') {
    return true;
  }

  return normaliziran === 'address' ? false : null;
}

/**
 * Число за поле, в което нулата ИМА смисъл: `0` → „0.00“, `null` → празно.
 * `kamPole` от цената го не върши — там нулата е „без цена“ и полето е празно.
 */
export function suma(stoynost: number | null): string {
  return stoynost === null ? '' : stoynost.toFixed(2);
}

// --- Метод на доставка ------------------------------------------------------

export interface MetodVPoleta {
  code: string;
  name: string;
  description: string;
  carrier: string;
  price: string;
  freeOver: string;
  leadTimeDaysMin: string;
  leadTimeDaysMax: string;
  requiresOffice: boolean;
  isActive: boolean;
  sortOrder: string;

  /** „Плащаш на куриера (€)“ — по избор (Р325). */
  courierCost: string;
}

export type GreshkiNaMetoda = Partial<Record<keyof MetodVPoleta, string>>;

/** Редът, в който полетата стоят на екрана — за фокуса при грешка. */
export const REDAT_NA_METODA: (keyof MetodVPoleta)[] = [
  'code',
  'name',
  'description',
  'price',
  'freeOver',
  'courierCost',
  'leadTimeDaysMin',
  'leadTimeDaysMax',
  'carrier',
  'sortOrder',
  'requiresOffice',
];

/** Новият метод тръгва с ПРАЗНА цена: нула е решение, не подразбиране. */
export function metodVPoleta(metod: ShippingMethod | null, podredba: number): MetodVPoleta {
  if (metod === null) {
    return {
      code: '',
      name: '',
      description: '',
      carrier: '',
      price: '',
      freeOver: '',
      leadTimeDaysMin: '1',
      leadTimeDaysMax: '1',
      requiresOffice: false,
      isActive: true,
      sortOrder: String(podredba),
      courierCost: '',
    };
  }

  return {
    code: metod.code,
    name: metod.name,
    description: metod.description ?? '',
    carrier: metod.carrier ?? '',
    price: suma(metod.price),
    freeOver: suma(metod.freeOver),
    leadTimeDaysMin: String(metod.leadTimeDaysMin),
    leadTimeDaysMax: String(metod.leadTimeDaysMax),
    requiresOffice: metod.requiresOffice,
    isActive: metod.isActive,
    sortOrder: String(metod.sortOrder),
    courierCost: suma(metod.courierCost ?? null),
  };
}

function srok(tekst: string): number | undefined {
  const dni = otCyalo(tekst);

  return dni !== null && dni !== undefined && dni <= LIMITI.srok ? dni : undefined;
}

function podredba(tekst: string): number | undefined {
  const red = otCyalo(tekst);

  return red !== null && red !== undefined && red <= LIMITI.podredba ? red : undefined;
}

export function greshkiNaMetoda(p: MetodVPoleta): GreshkiNaMetoda {
  const greshki: GreshkiNaMetoda = {};

  if (!kodatEVaren(p.code)) {
    greshki.code = TEKST.kod;
  }

  if (p.name.trim() === '' || p.name.trim().length > LIMITI.ime) {
    greshki.name = TEKST.ime;
  }

  if (p.description.trim().length > LIMITI.opisanie) {
    greshki.description = TEKST.opisanie;
  }

  if (p.carrier.trim().length > LIMITI.prevozvach) {
    greshki.carrier = TEKST.prevozvach;
  }

  const cena = otPole(p.price);

  if (cena === null) {
    greshki.price = TEKST.cenaLipsva;
  } else if (cena === undefined || cena > LIMITI.cena) {
    greshki.price = TEKST.cena;
  }

  const prag = otPole(p.freeOver);

  if (prag === undefined || (prag !== null && prag > LIMITI.prag)) {
    greshki.freeOver = TEKST.prag;
  }

  // По избор: празното е „не е въведено“; иначе като цената.
  const kurier = otPole(p.courierCost);

  if (kurier === undefined || (kurier !== null && kurier > LIMITI.cena)) {
    greshki.courierCost = TEKST.kurier;
  }

  const ot = srok(p.leadTimeDaysMin);
  const doDni = srok(p.leadTimeDaysMax);

  if (ot === undefined) {
    greshki.leadTimeDaysMin = TEKST.srok;
  }

  if (doDni === undefined) {
    greshki.leadTimeDaysMax = TEKST.srok;
  } else if (ot !== undefined && doDni < ot) {
    // Сървърът би вдигнал максимума до минимума; екранът го казва, преди
    // търговецът да види на витрината друг срок от въведения.
    greshki.leadTimeDaysMax = TEKST.srokRazmenen;
  }

  if (podredba(p.sortOrder) === undefined) {
    greshki.sortOrder = TEKST.podredba;
  }

  return greshki;
}

/** Тялото за сървъра. Вика се само без грешки. */
export function metodZaZapis(p: MetodVPoleta): ShippingMethodInput {
  const zadadeno = iskaOfisPoKod(p.code);

  return {
    code: normaliziraiKod(p.code),
    name: p.name.trim(),
    description: p.description.trim() || null,
    carrier: p.carrier.trim() || null,
    price: otPole(p.price) ?? 0,
    freeOver: otPole(p.freeOver) ?? null,
    leadTimeDaysMin: otCyalo(p.leadTimeDaysMin) ?? 0,
    leadTimeDaysMax: otCyalo(p.leadTimeDaysMax) ?? 0,
    requiresOffice: zadadeno ?? p.requiresOffice,
    isActive: p.isActive,
    sortOrder: otCyalo(p.sortOrder) ?? 0,
    courierCost: otPole(p.courierCost) ?? null,
  };
}

// --- Начин на плащане -------------------------------------------------------

export interface PlashtaneVPoleta {
  code: string;
  name: string;
  description: string;
  isActive: boolean;
  sortOrder: string;
}

export type GreshkiNaPlashtaneto = Partial<Record<keyof PlashtaneVPoleta, string>>;

export const REDAT_NA_PLASHTANETO: (keyof PlashtaneVPoleta)[] = [
  'code',
  'name',
  'description',
  'sortOrder',
];

export function plashtaneVPoleta(nachin: PaymentMethod | null, podredbaNaNov: number): PlashtaneVPoleta {
  return nachin === null
    ? { code: '', name: '', description: '', isActive: true, sortOrder: String(podredbaNaNov) }
    : {
        code: nachin.code,
        name: nachin.name,
        description: nachin.description ?? '',
        isActive: nachin.isActive,
        sortOrder: String(nachin.sortOrder),
      };
}

export function greshkiNaPlashtaneto(p: PlashtaneVPoleta): GreshkiNaPlashtaneto {
  const greshki: GreshkiNaPlashtaneto = {};

  if (!kodatEVaren(p.code)) {
    greshki.code = TEKST.kod;
  }

  if (p.name.trim() === '' || p.name.trim().length > LIMITI.ime) {
    greshki.name = TEKST.ime;
  }

  if (p.description.trim().length > LIMITI.opisanie) {
    greshki.description = TEKST.opisanie;
  }

  if (podredba(p.sortOrder) === undefined) {
    greshki.sortOrder = TEKST.podredba;
  }

  return greshki;
}

/** Надценката е нула (Р245): полето го няма, а записът я праща нула. */
export function plashtaneZaZapis(p: PlashtaneVPoleta): PaymentMethodInput {
  return {
    code: normaliziraiKod(p.code),
    name: p.name.trim(),
    description: p.description.trim() || null,
    surcharge: 0,
    isActive: p.isActive,
    sortOrder: otCyalo(p.sortOrder) ?? 0,
  };
}

// --- Клас за доставка (Р318) -------------------------------------------------

export interface KlasVPoleta {
  name: string;
  description: string;
  surcharge: string;
  sortOrder: string;
}

export type GreshkiNaKlasa = Partial<Record<keyof KlasVPoleta, string>>;

export const REDAT_NA_KLASA: (keyof KlasVPoleta)[] = ['name', 'description', 'surcharge', 'sortOrder'];

/** Новият клас тръгва с ПРАЗНА надбавка: нула е решение, не подразбиране (както цената на метода). */
export function klasVPoleta(klas: ShippingClass | null, podredbaNaNov: number): KlasVPoleta {
  return klas === null
    ? { name: '', description: '', surcharge: '', sortOrder: String(podredbaNaNov) }
    : {
        name: klas.name,
        description: klas.description ?? '',
        surcharge: suma(klas.surcharge),
        sortOrder: String(klas.sortOrder),
      };
}

export function greshkiNaKlasa(p: KlasVPoleta): GreshkiNaKlasa {
  const greshki: GreshkiNaKlasa = {};

  if (p.name.trim() === '' || p.name.trim().length > LIMITI.klasIme) {
    greshki.name = TEKST.klasIme;
  }

  if (p.description.trim().length > LIMITI.klasOpisanie) {
    greshki.description = TEKST.klasOpisanie;
  }

  const nadbavka = otPole(p.surcharge);

  if (nadbavka === null) {
    greshki.surcharge = TEKST.nadbavkaLipsva;
  } else if (nadbavka === undefined || nadbavka > LIMITI.cena) {
    greshki.surcharge = TEKST.nadbavka;
  }

  if (podredba(p.sortOrder) === undefined) {
    greshki.sortOrder = TEKST.podredba;
  }

  return greshki;
}

/** Тялото за сървъра. Вика се само без грешки. */
export function klasZaZapis(p: KlasVPoleta): ShippingClassInput {
  return {
    name: p.name.trim(),
    description: p.description.trim() || null,
    surcharge: otPole(p.surcharge) ?? 0,
    sortOrder: otCyalo(p.sortOrder) ?? 0,
  };
}

// --- Списъците ---------------------------------------------------------------

/** Новият запис отива най-отзад: най-голямата подредба + 1, но не над тавана. */
export function slednaPodredba(spisak: readonly { sortOrder: number }[]): number {
  if (spisak.length === 0) {
    return 0;
  }

  return Math.min(LIMITI.podredba, Math.max(...spisak.map((red) => red.sortOrder)) + 1);
}

/**
 * Последният включен ли е този ред: изтриването или изключването му оставя
 * магазина без начин да се поръча. Предупреждава се, не се забранява.
 */
export function eposledenVklyuchen(
  spisak: readonly { id: string; isActive: boolean }[],
  id: string,
): boolean {
  const vklyucheni = spisak.filter((red) => red.isActive);

  return vklyucheni.length === 1 && vklyucheni[0]?.id === id;
}

// --- „Магазин“, таб „Доставка“ ---------------------------------------------------
//
// Ставката на ДДС е в „Данъци“ (Р321): тук вече няма поле за нея.

export interface NastroykiVPoleta {
  prag: string;
  chas: string;
}

export type GreshkiNaNastroykite = Partial<Record<keyof NastroykiVPoleta, string>>;

export function nastroykiVPoleta(nastroyki: ShopSettings): NastroykiVPoleta {
  return {
    prag: suma(nastroyki.freeShippingThreshold),
    chas: String(nastroyki.cutOffHour),
  };
}

export function greshkiNaNastroykite(p: NastroykiVPoleta): GreshkiNaNastroykite {
  const greshki: GreshkiNaNastroykite = {};

  const prag = otPole(p.prag);

  if (prag === null || prag === undefined || prag > LIMITI.prag) {
    greshki.prag = TEKST.obshtPrag;
  }

  const chas = otCyalo(p.chas);

  if (chas === null || chas === undefined || chas > LIMITI.chas) {
    greshki.chas = TEKST.chas;
  }

  return greshki;
}

/** Числата за записа. Вика се само без грешки. */
export function nastroykiZaZapis(p: NastroykiVPoleta): Pick<
  ShopSettings,
  'freeShippingThreshold' | 'cutOffHour'
> {
  return {
    freeShippingThreshold: otPole(p.prag) ?? 0,
    cutOffHour: otCyalo(p.chas) ?? 0,
  };
}
