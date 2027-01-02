/**
 * Дните на календарчето „от–до“ (Етап 6): кои дни са в месеца, кои са в
 * диапазона и как се върви напред-назад.
 *
 * Чисти функции без нито един import, за да се четат и проверяват
 * самостоятелно — самото рисуване е в `components/KalendarObhvat.tsx`.
 *
 * Денят навсякъде е низ `YYYY-MM-DD` — същият, който отива в `from`/`to`
 * на сървъра. Сметките минават през `Date.UTC`, за да не може лятното
 * часово време да изяде или удвои ден.
 */

export interface Mesec {
  godina: number;

  /** 1–12, както го чете човек. */
  mesec: number;
}

export const IMENA_NA_MESECITE = [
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
] as const;

/** Пон–нед, както е българската седмица. */
export const DNI_NA_SEDMICATA = ['пн', 'вт', 'ср', 'чт', 'пт', 'сб', 'нд'] as const;

function dopalni(chislo: number): string {
  return String(chislo).padStart(2, '0');
}

/** „2026-12-02“ от съставките му. */
export function denKamNiz(godina: number, mesec: number, den: number): string {
  return `${godina}-${dopalni(mesec)}-${dopalni(den)}`;
}

/** Месецът, в който е денят — за отварянето на календарчето върху избора. */
export function mesecNaDen(den: string): Mesec {
  return { godina: Number(den.slice(0, 4)), mesec: Number(den.slice(5, 7)) };
}

export function predishenMesec({ godina, mesec }: Mesec): Mesec {
  return mesec === 1 ? { godina: godina - 1, mesec: 12 } : { godina, mesec: mesec - 1 };
}

export function sledvashtMesec({ godina, mesec }: Mesec): Mesec {
  return mesec === 12 ? { godina: godina + 1, mesec: 1 } : { godina, mesec: mesec + 1 };
}

/** Денят, преместен с `broy` дни — за стрелките на клавиатурата. */
export function dobaviDni(den: string, broy: number): string {
  const moment = new Date(
    Date.UTC(Number(den.slice(0, 4)), Number(den.slice(5, 7)) - 1, Number(den.slice(8, 10))),
  );

  moment.setUTCDate(moment.getUTCDate() + broy);

  return denKamNiz(moment.getUTCFullYear(), moment.getUTCMonth() + 1, moment.getUTCDate());
}

/**
 * Седмиците на месеца, пон–нед: редове по седем клетки, `null` извън месеца.
 * Съседният месец не се дорисува нарочно — клик върху „чужд“ ден тихо би
 * сменил месеца под ръката на човека.
 */
export function sedmiciteNaMeseca({ godina, mesec }: Mesec): (string | null)[][] {
  const broyDni = new Date(Date.UTC(godina, mesec, 0)).getUTCDate();

  // `getUTCDay` брои от неделя (0); българската седмица брои от понеделник.
  const parvi = new Date(Date.UTC(godina, mesec - 1, 1)).getUTCDay();
  const otstap = (parvi + 6) % 7;

  const kletki: (string | null)[] = [
    ...Array.from({ length: otstap }, () => null),
    ...Array.from({ length: broyDni }, (_nishto, poreden) =>
      denKamNiz(godina, mesec, poreden + 1)),
  ];

  while (kletki.length % 7 !== 0) {
    kletki.push(null);
  }

  const sedmici: (string | null)[][] = [];

  for (let red = 0; red < kletki.length; red += 7) {
    sedmici.push(kletki.slice(red, red + 7));
  }

  return sedmici;
}

/** В диапазона ли е денят, двата края включително. Низовете се сравняват направо. */
export function vObhvata(den: string, ot: string, doKoga: string): boolean {
  return ot !== '' && doKoga !== '' && ot <= den && den <= doKoga;
}

/** Двата края в правилен ред: вторият клик по-рано просто ги разменя. */
export function podrediKraishtata(parvi: string, vtori: string): [string, string] {
  return parvi <= vtori ? [parvi, vtori] : [vtori, parvi];
}

/** „2.12.2026“ — както се изписва затвореното бутонче с периода. */
export function pokazhiDen(den: string): string {
  return `${Number(den.slice(8, 10))}.${dopalni(Number(den.slice(5, 7)))}.${den.slice(0, 4)}`;
}
