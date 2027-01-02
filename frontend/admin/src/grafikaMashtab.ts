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
 * Деленията, когато има и числа под нулата (печалбата може да е загуба —
 * задача „Доставка с карта, данъци и печалба“, Етап 8). Без минус са точно
 * `deleniya(maksimum)`: графиката на другите страници е до пиксел същата.
 *
 * С минус стъпката е от същите кръгли числа и покрива целия обхват от
 * най-малкото до най-голямото; нулата винаги е деление, за да се вижда
 * линията ѝ. Долу и горе има поне по едно деление, така че и загуба без
 * печалба (всичко под нулата) стои над оста X.
 */
export function deleniyaSMinus(minimum: number, maksimum: number, samoCyali: boolean): number[] {
  if (!(minimum < 0)) {
    return deleniya(maksimum, samoCyali);
  }

  const gorna = Math.max(0, maksimum);
  const obhvat = gorna - minimum;
  const grubo = obhvat / 4;
  const stepen = 10 ** Math.floor(Math.log10(grubo));
  const kandidati = samoCyali ? [1, 2, 5, 10] : [1, 2, 2.5, 5, 10];

  let stapka = kandidati.map((k) => k * stepen).find((k) => k >= grubo) ?? 10 * stepen;

  if (samoCyali) {
    stapka = Math.max(1, Math.round(stapka));
  }

  const dolu = Math.floor(minimum / stapka);
  const gore = Math.max(1, Math.ceil(gorna / stapka));
  const izhod: number[] = [];

  for (let i = dolu; i <= gore; i++) {
    // Закръглянето маха опашки; `+ 0` прави −0 на нула.
    izhod.push(Math.round(i * stapka * 1e6) / 1e6 + 0);
  }

  return izhod;
}

/**
 * Къде по Y е едно число: от долното деление до горното. С деления от нула
 * (всичко без минус) е същата сметка като досега — `(chislo / vrah) × височина`.
 */
export function poziciyaY(chislo: number, deleniyaNaOsta: readonly number[], gore: number, visochina: number): number {
  const dano = deleniyaNaOsta[0] ?? 0;
  const vrah = deleniyaNaOsta[deleniyaNaOsta.length - 1] ?? 1;

  if (dano === 0) {
    return gore + visochina - (chislo / vrah) * visochina;
  }

  return gore + visochina - ((chislo - dano) / (vrah - dano)) * visochina;
}

/**
 * Стълбът на едно число: от нулевата линия нагоре при плюс и надолу при
 * минус. Горният му край и височината — никога отрицателна.
 */
export function stalbOtNulata(yNaChisloto: number, yNaNulata: number): { y: number; visochina: number } {
  return yNaChisloto <= yNaNulata
    ? { y: yNaChisloto, visochina: Math.max(0, yNaNulata - yNaChisloto) }
    : { y: yNaNulata, visochina: yNaChisloto - yNaNulata };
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
