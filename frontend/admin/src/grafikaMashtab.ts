/**
 * Мащабът и надписите на графиката в „Анализи“ — чисти функции без нито един
 * import, за да се проверяват самостоятелно. Самото рисуване е в
 * `components/GrafikaPoVreme.tsx`.
 */

/** Най-малката ширина на един ден (ивица) в пиксели; под нея графиката се превърта. */
export const NAY_TYASNA_IVICA = 22;

/** Над толкова точки остават само линиите; точката излиза при посочване. */
export const TAVAN_NA_TOCHKITE = 62;

/**
 * Деленията на оста Y: от нула, 3–5 кръгли стъпки (1, 2, 2,5, 5 по степен на
 * десет), които покриват най-голямата стойност. При бройки и поръчки стъпката
 * е цяло число. При само нули оста пак има деления.
 */
export function deleniya(maksimum: number, samoCyali: boolean): number[] {
  const gorna = maksimum > 0 ? maksimum : 1;
  const grubo = gorna / 4;
  const stepen = 10 ** Math.floor(Math.log10(grubo));
  const kandidati = samoCyali ? [1, 2, 5, 10] : [1, 2, 2.5, 5, 10];

  let stapka = kandidati.map((k) => k * stepen).find((k) => k >= grubo) ?? 10 * stepen;

  if (samoCyali) {
    stapka = Math.max(1, Math.round(stapka));
  }

  const broy = Math.max(2, Math.ceil(gorna / stapka));
  const izhod: number[] = [];

  for (let i = 0; i <= broy; i++) {
    // Закръглянето маха опашки като 0,30000000000000004.
    izhod.push(Math.round(i * stapka * 1e6) / 1e6);
  }

  return izhod;
}

/**
 * През колко ивици се пише надпис по оста X, за да не се застъпват:
 * всеки, всеки втори, всеки пети…
 */
export function stapkaNaNadpisite(broyIvici: number, shirinaNaIvica: number, shirinaNaNadpis: number): number {
  if (broyIvici <= 0 || shirinaNaIvica <= 0) {
    return 1;
  }

  return Math.max(1, Math.ceil(shirinaNaNadpis / shirinaNaIvica));
}

/**
 * Колко широк е надписът по оста X според групирането — за стъпката между
 * надписите. По месец е „февр. 21“ (около 45 px при 11,5 px шрифт): с 30 px,
 * както при дните, надписите се застъпват щом месеците са над ~20 („От
 * началото“, 10 години — задача „Анализи → От началото“).
 */
export function shirinaNaNadpisa(grupa: string): number {
  return grupa === 'hour' ? 40 : grupa === 'month' ? 52 : 30;
}

/**
 * Първата ивица, чийто надпис (центриран под нея) се побира целият в
 * рамката: при тесни ивици надписът на първата би излязъл вляво.
 */
export function parvaIvicaSNadpis(shirinaNaIvica: number, shirinaNaNadpis: number): number {
  if (shirinaNaIvica <= 0) {
    return 0;
  }

  return Math.max(0, Math.ceil((shirinaNaNadpis / 2 - shirinaNaIvica / 2) / shirinaNaIvica));
}

/**
 * Ширината на ивицата: побират ли се всички в рамката — разпънати по нея; не
 * се ли побират — най-тясната и графиката се превърта вътре в рамката си.
 */
export function shirinaNaIvicata(broyIvici: number, shirinaNaRamkata: number): number {
  if (broyIvici <= 0) {
    return shirinaNaRamkata;
  }

  return Math.max(NAY_TYASNA_IVICA, shirinaNaRamkata / broyIvici);
}

/**
 * Къде отива прозорчето спрямо ивицата: вдясно от нея, а ако там не се
 * побира — вляво, и никога извън рамката.
 */
export function myastoNaProzorcheto(
  centar: number,
  polovinIvica: number,
  shirinaNaProzorcheto: number,
  lyavGranica: number,
  dyasnaGranica: number,
): number {
  const otstap = Math.max(polovinIvica, 8) + 6;
  const vdyasno = centar + otstap;

  if (vdyasno + shirinaNaProzorcheto <= dyasnaGranica) {
    return vdyasno;
  }

  const vlyavo = centar - otstap - shirinaNaProzorcheto;

  return Math.max(lyavGranica, vlyavo);
}
