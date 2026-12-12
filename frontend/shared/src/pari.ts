/**
 * Показването на цена — на едно място за цялата витрина.
 *
 * Цената се пази в евро (Р48); левовата равностойност идва ОТ СЪРВЪРА, не се
 * смята тук. Причината е Р67: страницата се рендира и без JavaScript, значи
 * левовете трябва да са в HTML-а, а две сметки с един курс се разминават при
 * първото закръгляне.
 *
 * Тук е само форматирането: разделител запетая, две цифри, знак след числото
 * — както е в макетите („86,00 €“, „168,20 лв.“).
 */

const formatter = new Intl.NumberFormat('bg-BG', {
  minimumFractionDigits: 2,
  maximumFractionDigits: 2,
});

export function evro(stoynost: number | null | undefined): string {
  return stoynost === null || stoynost === undefined
    ? ''
    : `${formatter.format(stoynost)} €`;
}

export function leva(stoynost: number | null | undefined): string {
  return stoynost === null || stoynost === undefined ? '' : `${formatter.format(stoynost)} лв.`;
}

/**
 * Цената на карта: точна или „от …“, когато вариантите се различават.
 * Решението кое от двете е на сървъра (`isPriceRange`) — картата само го
 * изписва.
 */
export function cenaNaKarta(ot: number | null, diapazon: boolean): string {
  if (ot === null) {
    return 'Цена по заявка';
  }

  return diapazon ? `от ${evro(ot)}` : evro(ot);
}
