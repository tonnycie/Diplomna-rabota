import { useEffect, useState } from 'react';

import { ApiError, apiGet } from './client';

/**
 * Методите на доставка и плащане за текущата количка (Етап 11).
 *
 * Типовете са огледало на `CheckoutDtos.cs`. Витрината ги ползва на две
 * места в този етап — количката, за да каже „Безплатна“ вместо „на следващата
 * стъпка“ (Р114), и продуктовата страница, за да покаже най-ранната дата.
 * Самият checkout екран ги рисува в Етап 12.
 */
export interface ShippingOption {
  id: string;
  code: string;
  name: string;
  description: string | null;
  carrier: string | null;

  /** Цената СЕГА — нула, когато прагът е достигнат. */
  price: number;
  priceLeva: number;

  /** Цената без прага: макетът иска зачертана цена до „Безплатна“. */
  fullPrice: number;

  free: boolean;
  freeBecauseOfThreshold: boolean;

  /** КОНКРЕТНА дата, не „1–2 работни дни“ (Р108). ISO: „2026-11-04“. */
  deliveryFrom: string;
  deliveryTo: string;

  requiresOffice: boolean;

  /**
   * Междинната сума плюс доставката и левовете на ОБЩОТО — от сървъра (Р246).
   * Сборът от закръглени левове на двете части се разминава със стотинка с
   * поръчката (Н11), затова тук не се събира нищо.
   */
  total: number;
  totalLeva: number;

  /**
   * Надбавката на класа, която се ПЛАЩА с този метод (Р319, Р320): вътре е в `price`;
   * нула при безплатна доставка. Името е само когато се плаща.
   */
  surcharge: number;
  surchargeName: string | null;

  /** ДДС в `total`, от сървъра — „в т.ч. ДДС 20%: 4,30 €“. Браузърът не смята данък. */
  vatAmount: number;
}

export interface PaymentOption {
  id: string;
  code: string;
  name: string;
  description: string | null;
  surcharge: number;

  /** Кодовете на методите на доставка, с които този начин НЕ върви (Р117). */
  incompatibleWith: string[];
  reason: string | null;
}

export interface VatView {
  rate: number;
  net: number;
  tax: number;
  gross: number;
}

export interface CheckoutOptions {
  subtotal: number;
  subtotalLeva: number;

  /**
   * Всички методи ли са безплатни за тази сума. Количката го ползва, за да
   * покаже „Безплатна“ вместо „на следващата стъпка“: да се покаже
   * най-ниската цена значи число, което после расте.
   */
  allFree: boolean;

  engravingExtraDays: number;
  shipping: ShippingOption[];
  payment: PaymentOption[];
  vat: VatView;
}

export function vzemiOpciiZaPorachka(): Promise<CheckoutOptions> {
  return apiGet<CheckoutOptions>('/api/checkout/options');
}

export interface Office {
  id: string;
  carrier: string;
  name: string;
  city: string;
  address: string;

  /**
   * Работното време. Най-важното поле: checkout макетът казва, че то е
   * истинската причина за избора на офис и се вижда ПРЕДИ него.
   */
  openingHours: string;

  isAutomat: boolean;
}

/**
 * Офисите в града, които избраният метод приема (Р240): `office` — само
 * гишета, `locker` — само автомати на своя превозвач. Правилото е на
 * сървъра, тук само се казва кой е методът.
 */
export function tarsiOfisi(grad: string, metod: string, prevozvach?: string): Promise<Office[]> {
  const zapitvane = new URLSearchParams({ city: grad, method: metod });

  // Резервният списък под картата е стеснен и по избрания куриер (5.3).
  if (prevozvach) {
    zapitvane.set('carrier', prevozvach);
  }

  return apiGet<Office[]>(`/api/checkout/offices?${zapitvane.toString()}`);
}

const DNI = ['неделя', 'понеделник', 'вторник', 'сряда', 'четвъртък', 'петък', 'събота'];

const MESECI = [
  'януари', 'февруари', 'март', 'април', 'май', 'юни',
  'юли', 'август', 'септември', 'октомври', 'ноември', 'декември',
];

/**
 * „в“ или „във“.
 *
 * Пред дума, която почва с „в“ или „ф“, предлогът получава гласна: „във
 * вторник“, не „в вторник“. От седемте дни само вторникът го иска — но
 * правилото се пише, а не се изброява, защото утре ще потрябва и за месец
 * („във февруари“).
 */
function predlog(duma: string): string {
  const parva = duma[0]?.toLowerCase();

  return parva === 'в' || parva === 'ф' ? 'във' : 'в';
}

/**
 * Датата, както макетът я иска: „в сряда, 4 ноември“ при точен срок,
 * „4–5 ноември“ при диапазон.
 *
 * Пише се тук, а не с `Intl.DateTimeFormat`, защото форматът на макета не е
 * нито един от стандартните: денят от седмицата е с предлог („в сряда“), а
 * диапазонът слива месеца, когато е един и същ.
 */
export function kogaPristiga(ot: string, do_: string): string {
  const nachalo = new Date(`${ot}T00:00:00`);
  const kray = new Date(`${do_}T00:00:00`);

  if (Number.isNaN(nachalo.getTime())) {
    return '';
  }

  if (ot === do_) {
    return `${predlog(DNI[nachalo.getDay()]!)} ${DNI[nachalo.getDay()]}, `
      + `${nachalo.getDate()} ${MESECI[nachalo.getMonth()]}`;
  }

  return nachalo.getMonth() === kray.getMonth()
    ? `${nachalo.getDate()}–${kray.getDate()} ${MESECI[nachalo.getMonth()]}`
    : `${nachalo.getDate()} ${MESECI[nachalo.getMonth()]} – ${kray.getDate()} ${MESECI[kray.getMonth()]}`;
}

/**
 * Най-ранната дата сред методите — за продуктовата страница, където още няма
 * избран метод. „Получаваш най-рано в сряда“ е вярно и полезно; средна или
 * най-късна дата би била обещание, което никой метод не дава.
 */
export function nayRannata(opcii: CheckoutOptions): ShippingOption | null {
  if (opcii.shipping.length === 0) {
    return null;
  }

  return opcii.shipping.reduce((nay, metod) =>
    metod.deliveryFrom < nay.deliveryFrom ? metod : nay,
  );
}

/**
 * Опциите, прочетени при монтиране и наново при всяка смяна на `klyuch`.
 *
 * Отделна заявка, не поле в количката: `CartService` не чете методите на
 * доставка и не бива да ги чете — иначе всяко добавяне на продукт минава през
 * още една таблица. Крайната точка е анонимна и САМО ЧЕТЕ бисквитката, затова
 * продуктовата страница може да я вика, без да създава количка на гост.
 */
export function useOpciiZaPorachka(klyuch: string | number): CheckoutOptions | null {
  // Продуктовата страница и количката мълчат при отказ: методите се искат пак
  // на плащането, където отказът наистина има значение.
  return useOpciiIOtkaz(klyuch).opcii;
}

/**
 * Същото, но с отказа на сървъра — за плащането (НВ2). Без нито един включен
 * метод сървърът казва `checkout.no_methods`, а екранът преди пишеше „зареждат
 * се“ завинаги.
 *
 * При ново четене старите опции остават, докато не дойдат новите: изчезнал
 * за миг списък би изтрил избора на клиента.
 */
export function useOpciiIOtkaz(klyuch: string | number): {
  opcii: CheckoutOptions | null;
  otkaz: string | null;
} {
  const [opcii, setOpcii] = useState<CheckoutOptions | null>(null);
  const [otkaz, setOtkaz] = useState<string | null>(null);

  useEffect(() => {
    let otkazano = false;

    void (async () => {
      try {
        const novi = await vzemiOpciiZaPorachka();

        if (!otkazano) {
          setOpcii(novi);
          setOtkaz(null);
        }
      } catch (problem) {
        if (!otkazano) {
          setOpcii(null);
          // Текстът на сървъра, когато има такъв; паднала мрежа дава
          // английското съобщение на браузъра, а то не е за клиента.
          setOtkaz(
            problem instanceof ApiError && problem.message !== ''
              ? problem.message
              : 'Опциите за доставка не се заредиха. Опитай пак след малко.',
          );
        }
      }
    })();

    return () => {
      otkazano = true;
    };
  }, [klyuch]);

  return { opcii, otkaz };
}

/**
 * „Получаваш най-рано в сряда, 4 ноември“ — най-ранната дата сред методите.
 *
 * Най-ранната, не средната: тя е единствената, която НЯКОЙ метод наистина
 * дава. Средна дата би била обещание, което не стои зад нито един избор.
 */
export function redZaSroka(opcii: CheckoutOptions | null): string | null {
  if (opcii === null) {
    return null;
  }

  const nay = nayRannata(opcii);

  if (nay === null) {
    return null;
  }

  const koga = kogaPristiga(nay.deliveryFrom, nay.deliveryTo);

  return koga === '' ? null : `Получаваш най-рано ${koga}`;
}
