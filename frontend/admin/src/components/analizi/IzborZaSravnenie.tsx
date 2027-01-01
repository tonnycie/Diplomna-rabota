import { useRef, useState } from 'react';
import type { ReactNode } from 'react';

import type { LiniyaNaGrafikata, TochkaNaGrafikata } from '../GrafikaPoVreme';
import { GreshkaNaSpravka, eOtkazZaIzbora, greshkaVTekst } from './GreshkaNaSpravka';

/**
 * Изборът за „Сравнение“ — общото на „Продукти“, „Вариации“, „Категории“ и
 * „Кодове за отстъпка“: цветовете на избраните, отметките в таблицата,
 * чипчетата, бутонът „Сравнение“, линиите на графиката и бележката, че
 * таблицата не се е заредила. Страницата казва само своите думи и какво
 * значи „избери“.
 */

/** Петте цвята за „Сравнение“, в реда на избора — токени, редът е проверен. */
export const CVETOVE_ZA_SRAVNENIE = [
  'var(--grafika-1)',
  'var(--grafika-2)',
  'var(--grafika-3)',
  'var(--grafika-4)',
  'var(--grafika-5)',
];

/**
 * Цветовете на избраните и отметките в таблицата.
 *
 * Махне ли се избран, останалите пазят цвета си до презареждане: новият взима
 * първия цвят, който никой от избраните не ползва. Отметките са за точно този
 * списък (механизмът от „Поръчки“, Р174): смени ли се заявката на таблицата по
 * какъвто и да е път, те се чистят.
 *
 * @param mozheSeSravnyava Кои отметнати влизат в сравнението — в „Продукти“
 *   редът на изтрит продукт се отмята, но не се сравнява.
 */
export function useIzborZaSravnenie(
  izbrani: readonly string[],
  zaTablicata: unknown,
  maks: number,
  mozheSeSravnyava: (klyuch: string) => boolean = () => true,
) {
  const cvetove = useRef(new Map<string, number>());

  for (const klyuch of izbrani) {
    if (!cvetove.current.has(klyuch)) {
      const zaeti = izbrani.map((drug) => cvetove.current.get(drug)).filter((index) => index !== undefined);
      const svoboden = CVETOVE_ZA_SRAVNENIE.findIndex((_cvyat, index) => !zaeti.includes(index));

      cvetove.current.set(klyuch, svoboden === -1 ? 0 : svoboden);
    }
  }

  const cvyatNa = (klyuch: string) => CVETOVE_ZA_SRAVNENIE[cvetove.current.get(klyuch) ?? 0] ?? 'var(--grafika-1)';

  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [predishnaTablica, setPredishnaTablica] = useState(zaTablicata);

  if (predishnaTablica !== zaTablicata) {
    setPredishnaTablica(zaTablicata);
    setOtmetnati([]);
  }

  const zaSravnenie = otmetnati.filter(mozheSeSravnyava);

  return {
    cvyatNa,
    otmetnati,
    setOtmetnati,
    zaSravnenie,
    sravnenieAktivno: zaSravnenie.length >= 2 && zaSravnenie.length <= maks,
  };
}

/**
 * Чипчетата на избраните, с бутон за махане. Цветната точка е само при
 * сравнение (две и повече) — тогава всяко чипче е линия на графиката.
 */
export function ChipoveNaIzbora({
  etiket,
  izbrani,
  imeNa,
  rezervnoIme,
  rezervnoImeVMahni,
  cvyatNa,
  onMahni,
}: {
  /** За екранния четец: „Избрани категории“. */
  etiket: string;
  izbrani: readonly string[];
  imeNa: (klyuch: string) => string | undefined;
  /** Докато името не е дошло: „Категория“. */
  rezervnoIme: string;
  /** Същото в „Махни „…““: „категорията“. */
  rezervnoImeVMahni: string;
  cvyatNa: (klyuch: string) => string;
  onMahni: (klyuch: string) => void;
}) {
  return (
    <ul className="anl-chipove" aria-label={etiket}>
      {izbrani.map((klyuch) => (
        <li key={klyuch} className="anl-chip">
          {izbrani.length >= 2 && (
            <span className="grafika__znak" style={{ background: cvyatNa(klyuch) }} aria-hidden="true" />
          )}
          <span>{imeNa(klyuch) ?? rezervnoIme}</span>
          <button
            type="button"
            className="anl-chip__mahni"
            aria-label={`Махни „${imeNa(klyuch) ?? rezervnoImeVMahni}“`}
            onClick={() => onMahni(klyuch)}
          >
            ✕
          </button>
        </li>
      ))}
    </ul>
  );
}

/**
 * Бутонът „Сравнение“ и защо не е активен: над границата — колко са
 * отметнати; при една отметка — че трябва още една.
 */
export function ButonSravnenie({
  zaSravnenie,
  maks,
  aktivno,
  mnozhestveno,
  oshteEdno,
  onSravni,
}: {
  zaSravnenie: readonly string[];
  maks: number;
  aktivno: boolean;
  /** „Сравняват се до 5 …“: „продукта“, „категории“, „кода“. */
  mnozhestveno: string;
  /** „Отметни поне още един продукт.“ */
  oshteEdno: string;
  onSravni: () => void;
}) {
  return (
    <span className="anl-sravni">
      <button
        type="button"
        className="forma__but"
        disabled={!aktivno}
        aria-describedby={!aktivno ? 'anl-sravni-zashto' : undefined}
        onClick={onSravni}
      >
        Сравнение
      </button>
      <small id="anl-sravni-zashto" className="anl-sravni__zashto">
        {zaSravnenie.length > maks
          ? `Сравняват се до ${maks} ${mnozhestveno} — отметнати са ${zaSravnenie.length}.`
          : zaSravnenie.length === 1
            ? oshteEdno
            : ''}
      </small>
    </span>
  );
}

/** При 2–5 избрани — линия по избран, в неговия цвят; иначе периодът и сравнението. */
export function liniiSIzbor<S, T extends TochkaNaGrafikata>(
  serii: readonly S[],
  liniya: (seriya: S) => Omit<LiniyaNaGrafikata<T>, 'cvyat'>,
  cvyatNa: (klyuch: string) => string,
  naPerioda: () => LiniyaNaGrafikata<T>[],
): LiniyaNaGrafikata<T>[] {
  if (serii.length < 2) {
    return naPerioda();
  }

  return serii.map((seriya) => {
    const opisanie = liniya(seriya);

    return { ...opisanie, cvyat: cvyatNa(opisanie.klyuch) };
  });
}

/**
 * Бележката над таблицата, когато тя не се е заредила. Отказ за самия избор
 * вече е казан горе, с изхода към подразбирането, затова тук го няма.
 */
export function belezhkaZaTablicata(zayavka: {
  isError: boolean;
  error: unknown;
  refetch: () => unknown;
}): ReactNode {
  return zayavka.isError && !eOtkazZaIzbora(zayavka.error) ? (
    <GreshkaNaSpravka tekst={greshkaVTekst(zayavka.error, 'Таблицата не се зареди.')} onPak={() => void zayavka.refetch()} />
  ) : undefined;
}
