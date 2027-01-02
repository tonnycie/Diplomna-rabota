/**
 * Периодът като текст и писаната дата като ден — за „Избери дата“ в
 * „Анализи“. Чисти функции без нито един import, за да се проверяват
 * самостоятелно. Денят е низ `YYYY-MM-DD`, както го праща сървърът.
 */

export const NADPISI_NA_PERIODITE: Record<string, string> = {
  today: 'Днес',
  yesterday: 'Вчера',
  week: 'Тази седмица',
  'last-week': 'Миналата седмица',
  month: 'Този месец',
  'last-month': 'Миналият месец',
  quarter: 'Това тримесечие',
  'last-quarter': 'Миналото тримесечие',
  year: 'Тази година',
  'last-year': 'Миналата година',
  all: 'От началото',
  custom: 'Персонален',
};

export const NADPISI_NA_SRAVNENIYATA: Record<string, string> = {
  period: 'Предходен период',
  year: 'Предходна година',
};

/**
 * Двете колони от скрийншота, ред по ред: „Днес | Вчера“, „Тази седмица |
 * Миналата седмица“… Единадесетият, „От началото“, стои под десетте на
 * цялата ширина.
 */
export const PODREDBA_NA_PERIODITE = [
  'today',
  'yesterday',
  'week',
  'last-week',
  'month',
  'last-month',
  'quarter',
  'last-quarter',
  'year',
  'last-year',
  'all',
] as const;

const KRATKI_MESECI = [
  'ян.',
  'февр.',
  'март',
  'апр.',
  'май',
  'юни',
  'юли',
  'авг.',
  'септ.',
  'окт.',
  'ноем.',
  'дек.',
];

const PALNI_MESECI = [
  'януари',
  'февруари',
  'март',
  'април',
  'май',
  'юни',
  'юли',
  'август',
  'септември',
  'октомври',
  'ноември',
  'декември',
];

function chasti(den: string) {
  return {
    godina: Number(den.slice(0, 4)),
    mesec: Number(den.slice(5, 7)),
    den: Number(den.slice(8, 10)),
  };
}

/**
 * „1–30 дек. 2026“; в различни месеци на една година „1 окт. – 30 дек. 2026“;
 * в различни години — и двата края изцяло: „28 дек. 2026 – 1 ян. 2027“.
 */
export function obhvatVTekst(ot: string, doKoga: string): string {
  const a = chasti(ot);
  const b = chasti(doKoga);

  if (ot === doKoga) {
    return `${a.den} ${KRATKI_MESECI[a.mesec - 1]} ${a.godina}`;
  }

  if (a.godina !== b.godina) {
    return `${a.den} ${KRATKI_MESECI[a.mesec - 1]} ${a.godina} – ${b.den} ${KRATKI_MESECI[b.mesec - 1]} ${b.godina}`;
  }

  if (a.mesec !== b.mesec) {
    return `${a.den} ${KRATKI_MESECI[a.mesec - 1]} – ${b.den} ${KRATKI_MESECI[b.mesec - 1]} ${b.godina}`;
  }

  return `${a.den}–${b.den} ${KRATKI_MESECI[a.mesec - 1]} ${a.godina}`;
}

/** „6 декември 2026“ — за прозорчето на графиката. */
export function denVTekst(den: string): string {
  const a = chasti(den);

  return `${a.den} ${PALNI_MESECI[a.mesec - 1]} ${a.godina}`;
}

/**
 * Обхватът на точка от графиката: „6 декември 2026“; седмица „7–13 декември
 * 2026“; през месеца „28 декември 2026 – 3 януари 2027“; час
 * „14:00–15:00, 6 декември 2026“.
 */
export function tochkaVTekst(nachalo: string, kray: string, chas: number | null): string {
  if (chas !== null) {
    const ot = String(chas).padStart(2, '0');
    const doChas = String(chas + 1).padStart(2, '0');

    return `${ot}:00–${doChas}:00, ${denVTekst(nachalo)}`;
  }

  if (nachalo === kray) {
    return denVTekst(nachalo);
  }

  const a = chasti(nachalo);
  const b = chasti(kray);

  if (a.godina === b.godina && a.mesec === b.mesec) {
    return `${a.den}–${b.den} ${PALNI_MESECI[a.mesec - 1]} ${a.godina}`;
  }

  if (a.godina === b.godina) {
    return `${a.den} ${PALNI_MESECI[a.mesec - 1]} – ${b.den} ${PALNI_MESECI[b.mesec - 1]} ${a.godina}`;
  }

  return `${denVTekst(nachalo)} – ${denVTekst(kray)}`;
}

/** `YYYY-MM-DD` → „дд.мм.гггг“ за полето. */
export function denZaPole(den: string): string {
  return den ? `${den.slice(8, 10)}.${den.slice(5, 7)}.${den.slice(0, 4)}` : '';
}

/**
 * „дд.мм.гггг“ (и „д.м.гггг“) → `YYYY-MM-DD`, или `null` за нечетимо и за
 * несъществуващ ден (31.11, 29.02 в невисокосна година).
 */
export function denOtPole(tekst: string): string | null {
  const savpadenie = /^\s*(\d{1,2})\.(\d{1,2})\.(\d{4})\s*$/.exec(tekst);

  if (!savpadenie) {
    return null;
  }

  const den = Number(savpadenie[1]);
  const mesec = Number(savpadenie[2]);
  const godina = Number(savpadenie[3]);
  const proverka = new Date(Date.UTC(godina, mesec - 1, den));

  if (
    proverka.getUTCFullYear() !== godina
    || proverka.getUTCMonth() !== mesec - 1
    || proverka.getUTCDate() !== den
  ) {
    return null;
  }

  return `${godina}-${String(mesec).padStart(2, '0')}-${String(den).padStart(2, '0')}`;
}

/** Колко дни покрива периодът, двата края включително. */
export function broyDni(ot: string, doKoga: string): number {
  const a = chasti(ot);
  const b = chasti(doKoga);

  return Math.round(
    (Date.UTC(b.godina, b.mesec - 1, b.den) - Date.UTC(a.godina, a.mesec - 1, a.den)) / 86_400_000,
  ) + 1;
}

/** 10 години, като `ReportPeriod.MaksimalniDni` на сървъра. „От началото“ е без таван. */
export const MAKS_DNI = 3660;

/**
 * Защо „Обновяване“ е спряно в „Персонален“ — или `null`, ако не е. Празното
 * „до“ значи един ден.
 */
export function greshkaVPerioda(otTekst: string, doTekst: string, dnes: string): string | null {
  if (otTekst.trim() === '' && doTekst.trim() === '') {
    return null;
  }

  const ot = denOtPole(otTekst);
  const doKoga = doTekst.trim() === '' ? ot : denOtPole(doTekst);

  if (ot === null || doKoga === null) {
    return 'Датата се пише като дд.мм.гггг.';
  }

  if (ot > doKoga) {
    return 'Началната дата е след крайната.';
  }

  if (doKoga > dnes) {
    return 'Бъдещ ден не може да се избере.';
  }

  if (broyDni(ot, doKoga) > MAKS_DNI) {
    return 'Избери период до 10 години.';
  }

  return null;
}

/**
 * Първата колона на таблицата „Приходи“ — същият текст като в Excel и в PDF
 * (`ReportText.Kofa` на сървъра): ден „30.12.2026“; седмица „21–27 дек.
 * 2026“; цял месец „декември 2026“, непълен — обхватът му; час „14:00–15:00“.
 */
export function kofaVTekst(grupa: string, nachalo: string, kray: string, chas: number | null): string {
  if (grupa === 'hour') {
    const ot = chas ?? 0;

    return `${String(ot).padStart(2, '0')}:00–${String(ot + 1).padStart(2, '0')}:00`;
  }

  if (grupa === 'day') {
    return denZaPole(nachalo);
  }

  if (grupa === 'month') {
    const a = chasti(nachalo);
    const b = chasti(kray);
    const posledenDen = new Date(Date.UTC(a.godina, a.mesec, 0)).getUTCDate();

    if (a.den === 1 && b.godina === a.godina && b.mesec === a.mesec && b.den === posledenDen) {
      return `${PALNI_MESECI[a.mesec - 1]} ${a.godina}`;
    }
  }

  return obhvatVTekst(nachalo, kray);
}

/** Заглавието на първата колона според групирането. */
export function zaglavieNaKofata(grupa: string): string {
  return grupa === 'hour' ? 'Час' : grupa === 'week' ? 'Седмица' : grupa === 'month' ? 'Месец' : 'Дата';
}

/** Думата за броя кофи с правилното единствено число: „1 ден“, „30 дни“, „5 седмици“. */
export function dumaZaKofi(grupa: string, broy: number): string {
  if (grupa === 'hour') {
    return broy === 1 ? 'час' : 'часа';
  }

  if (grupa === 'week') {
    return broy === 1 ? 'седмица' : 'седмици';
  }

  if (grupa === 'month') {
    return broy === 1 ? 'месец' : 'месеца';
  }

  return broy === 1 ? 'ден' : 'дни';
}
