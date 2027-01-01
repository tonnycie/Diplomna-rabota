/**
 * Текстът на новите справки в „Анализи“ (задача „Анализи → четири справки“,
 * Етап 6): типът на клиента, бройките с един знак, продуктите на поръчка,
 * статусът на вариация, видът и валидността на кода. Същите думи като във
 * файла (`OrderReportExport`, `VariationReportExport`, `CouponReport` на
 * сървъра). Пари не се смятат — само се изписват.
 *
 * Датите са от `periodVTekst` — също без import, затова и този файл се
 * проверява самостоятелно (със сглобяване).
 */

import { denZaPole, obhvatVTekst } from './periodVTekst';

const bg = 'bg-BG';

/** Бройките на поръчка — с един знак и десетична запетая: „2,1“, „3,0“. */
export const edinZnak = new Intl.NumberFormat(bg, { minimumFractionDigits: 1, maximumFractionDigits: 1 });

export function tipNaKlienta(tip: 'New' | 'Returning' | 'Regular'): string {
  return tip === 'Regular' ? 'Редовен' : tip === 'Returning' ? 'Връщащ се' : 'Нов';
}

/**
 * „Писалка × 3“ при повече от една бройка. На екрана интервалите около „×“
 * са непрекъсваеми: бройката не бива да се пренесе сама на нов ред.
 */
export function produktSBroyki(ime: string, broy: number): string {
  return broy > 1 ? `${ime}\u00a0×\u00a0${broy}` : ime;
}

/** Думите на `ProduktNalichnost.tsx`. */
export function statusNaVariaciya(sastoyanie: 'InStock' | 'Low' | 'OutOfStock'): string {
  return sastoyanie === 'Low' ? 'На привършване' : sastoyanie === 'OutOfStock' ? 'Изчерпан' : 'В наличност';
}

/** „Процент · 15%“, „Процент · 12,5%“, „Сума · 10,00 €“; без купон — празно. */
export function vidNaKoda(vid: 'Percent' | 'Amount' | null, stoynost: number | null): string {
  if (vid === null || stoynost === null) {
    return '';
  }

  if (vid === 'Percent') {
    const procent = new Intl.NumberFormat(bg, { maximumFractionDigits: 2 }).format(Math.round(stoynost * 10000) / 100);

    return `Процент · ${procent}%`;
  }

  const suma = new Intl.NumberFormat(bg, { minimumFractionDigits: 2, maximumFractionDigits: 2 }).format(stoynost);

  return `Сума · ${suma} €`;
}

const SOFIYA = new Intl.DateTimeFormat('en-CA', { timeZone: 'Europe/Sofia', year: 'numeric', month: '2-digit', day: '2-digit' });

/** Българският ден на момент: полунощ на 1 дек. в София е 30 ноем. по UTC. */
export function balgarskiDen(moment: string): string {
  return SOFIYA.format(new Date(moment));
}

/** „1–31 дек. 2026“, „от 01.12.2026“, „до 31.12.2026“, „безсрочен“ — по българския ден. */
export function validnostNaKoda(ot: string | null, doKoga: string | null): string {
  if (ot && doKoga) {
    return obhvatVTekst(balgarskiDen(ot), balgarskiDen(doKoga));
  }

  if (ot) {
    return `от ${denZaPole(balgarskiDen(ot))}`;
  }

  if (doKoga) {
    return `до ${denZaPole(balgarskiDen(doKoga))}`;
  }

  return 'безсрочен';
}

/** Думите на „Купони“; валиден код е без дума. */
export function sastoyanieNaKoda(sastoyanie: string | null): string {
  switch (sastoyanie) {
    case 'not_started':
      return 'още не е започнал';
    case 'expired':
      return 'изтекъл';
    case 'disabled':
      return 'изключен';
    case 'exhausted':
      return 'изчерпан';
    default:
      return '';
  }
}
