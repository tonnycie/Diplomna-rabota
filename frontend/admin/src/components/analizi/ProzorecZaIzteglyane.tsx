import { useEffect, useId, useRef, useState } from 'react';

import { ApiError } from '../../api/client';
import {
  FORMATI_ZA_IZTEGLYANE,
  MAKS_REDOVE_ZA_PDF,
  izborSlediVchitane,
  obobshtenieNaIzbora,
} from './izteglyaneIzbor';
import type { FormatZaIzteglyane, KolonaZaIzteglyane } from './izteglyaneIzbor';

import '../templates/FormPage.css';
import './Analizi.css';
import './ProzorecZaIzteglyane.css';

const OPISANIYA: Record<FormatZaIzteglyane, { ime: string; tekst: string }> = {
  xlsx: { ime: 'Excel (.xlsx)', tekst: 'За работа и сметки: числата се събират.' },
  csv: { ime: 'CSV (.csv)', tekst: 'За счетоводство или друга програма.' },
  pdf: { ime: 'PDF (.pdf)', tekst: 'За печат и изпращане.' },
};

interface ProzorecZaIzteglyaneProps {
  /** „Приходи“, „Продукти“ — в заглавието на прозореца. */
  imeNaSpravkata: string;
  /** Ключът за запомнения избор: `analizi-prihodi`. */
  klyuchNaSpravkata: string;
  potrebitel: string | undefined;
  /** „1–30 дек. 2026“. */
  periodTekst: string;
  /** Всички редове за периода и филтъра — толкова влизат във файла. */
  broyRedove: number;
  /** Колоните в реда на таблицата и с имената от нея. */
  koloni: readonly KolonaZaIzteglyane[];
  /** Ключовете на видимите сега колони. */
  vidimi: readonly string[];
  /** Сваля файла; хвърля `ApiError` при отказ. */
  onSvali: (format: FormatZaIzteglyane, koloni: string[]) => Promise<void>;
  /** Затваряне без или след сваляне — страницата връща фокуса на „Изтегляне“. */
  onZatvori: () => void;
}

function zapisaniyatKlyuch(spravka: string, potrebitel: string | undefined): string {
  return `pero.izteglyane.${spravka}.${potrebitel}`;
}

/**
 * „Изтегляне“ на две стъпки (задача „Анализи → Приходи“, Етап 6), общ за
 * всички справки: първо файлът (Excel, CSV, PDF), после колоните.
 *
 * Сваля се ВСИЧКО за периода и филтъра, с подредбата от страницата, не само
 * видимата страница — прозорецът го казва с броя. След успешно сваляне
 * помни формата и колоните за тази справка и този потребител.
 */
export function ProzorecZaIzteglyane({
  imeNaSpravkata,
  klyuchNaSpravkata,
  potrebitel,
  periodTekst,
  broyRedove,
  koloni,
  vidimi,
  onSvali,
  onZatvori,
}: ProzorecZaIzteglyaneProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const zaglavieRef = useRef<HTMLHeadingElement>(null);
  const vZayavka = useRef(false);
  const id = useId();
  const pdfZabranen = broyRedove > MAKS_REDOVE_ZA_PDF;

  const [nachalen] = useState(() => {
    let zapis: string | null = null;

    try {
      zapis = potrebitel ? window.localStorage.getItem(zapisaniyatKlyuch(klyuchNaSpravkata, potrebitel)) : null;
    } catch {
      // Хранилището може да е изключено: тогава важат видимите колони.
    }

    return izborSlediVchitane(zapis, koloni, vidimi, pdfZabranen);
  });

  const [stapka, setStapka] = useState<1 | 2>(1);
  const [format, setFormat] = useState<FormatZaIzteglyane>(nachalen.format);
  const [izbrani, setIzbrani] = useState<string[]>(nachalen.koloni);
  const [zaet, setZaet] = useState(false);
  const [greshka, setGreshka] = useState<string | null>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  // Смяната на стъпката мести фокуса на заглавието ѝ: четецът я чува, а Tab
  // продължава от началото на новата стъпка. Първото отваряне е същото.
  useEffect(() => {
    zaglavieRef.current?.focus();
  }, [stapka]);

  const zadalzhitelni = koloni.filter((kolona) => kolona.zadalzhitelna).map((kolona) => kolona.klyuch);

  function smeniKolona(klyuch: string, otmetnata: boolean) {
    setIzbrani((predi) => {
      const sled = otmetnata ? [...predi, klyuch] : predi.filter((drug) => drug !== klyuch);

      // Редът е на таблицата, не на отмятането.
      return koloni.map((kolona) => kolona.klyuch).filter((drug) => sled.includes(drug) || zadalzhitelni.includes(drug));
    });
  }

  async function izteglyane() {
    // Второ натискане докато първото пътува не пуска втора заявка.
    if (vZayavka.current) {
      return;
    }

    vZayavka.current = true;
    setZaet(true);
    setGreshka(null);

    try {
      await onSvali(format, izbrani);

      try {
        if (potrebitel) {
          window.localStorage.setItem(
            zapisaniyatKlyuch(klyuchNaSpravkata, potrebitel),
            JSON.stringify({ format, koloni: izbrani }),
          );
        }
      } catch {
        // Пълно или изключено хранилище: следващия път пак видимите.
      }

      dialogRef.current?.close();
    } catch (problem) {
      // Отказ на сървъра (`report.…`) казва какво не е наред; спряно API или
      // мрежа дават само номер („Грешка 502“), който на човека нищо не казва.
      setGreshka(
        problem instanceof ApiError && problem.code
          ? problem.message
          : 'Файлът не се изтегли: няма връзка със сървъра. Опитай пак.',
      );
    } finally {
      vZayavka.current = false;
      setZaet(false);
    }
  }

  const zaglavieNaStapkata = stapka === 1 ? 'Избери файл' : 'Избери колони';

  return (
    <dialog
      ref={dialogRef}
      className="izt"
      aria-labelledby={`${id}-zaglavie`}
      aria-describedby={`${id}-stapka`}
      aria-busy={zaet || undefined}
      onClose={(sabitie) => {
        // React бълбука синтетично и `close` на вложен диалог: само нашият.
        if (sabitie.target === sabitie.currentTarget) {
          onZatvori();
        }
      }}
      onCancel={(sabitie) => {
        // Esc по време на сваляне не затваря: заявката вече пътува.
        if (zaet) {
          sabitie.preventDefault();
        }
      }}
    >
      <header className="izt__glava">
        <div>
          <p className="izt__nadpis" id={`${id}-stapka`}>
            Изтегляне на „{imeNaSpravkata}“ · стъпка {stapka} от 2
          </p>
          <h2 className="izt__zaglavie" id={`${id}-zaglavie`} ref={zaglavieRef} tabIndex={-1}>
            {zaglavieNaStapkata}
          </h2>
        </div>

        <button
          type="button"
          className="izt__zatvori"
          aria-label="Затваряне"
          disabled={zaet}
          onClick={() => dialogRef.current?.close()}
        >
          ✕
        </button>
      </header>

      <div className="izt__tyalo">
        {stapka === 1 ? (
          <fieldset className="izt__formati">
            <legend className="vizualno-skrito">Формат на файла</legend>

            {FORMATI_ZA_IZTEGLYANE.map((kod) => {
              const zabranen = kod === 'pdf' && pdfZabranen;

              return (
                <label
                  key={kod}
                  className={[
                    'izt__format',
                    format === kod ? 'izt__format--izbran' : '',
                    zabranen ? 'izt__format--zabranen' : '',
                  ].filter(Boolean).join(' ')}
                >
                  <input
                    type="radio"
                    name={`${id}-format`}
                    value={kod}
                    checked={format === kod}
                    disabled={zabranen}
                    aria-describedby={`${id}-${kod}-opisanie`}
                    onChange={() => setFormat(kod)}
                  />
                  <span className="izt__format-ime">{OPISANIYA[kod].ime}</span>
                  <span className="izt__format-opisanie" id={`${id}-${kod}-opisanie`}>
                    {zabranen
                      ? `PDF се прави до ${MAKS_REDOVE_ZA_PDF} реда, а тук са ${broyRedove}. Избери Excel или по-кратък период.`
                      : OPISANIYA[kod].tekst}
                  </span>
                </label>
              );
            })}
          </fieldset>
        ) : (
          <>
            <div className="izt__brzi">
              <button
                type="button"
                className="forma__but forma__but--tih"
                onClick={() => setIzbrani(koloni.map((kolona) => kolona.klyuch))}
              >
                Избери всички
              </button>
              <button
                type="button"
                className="forma__but forma__but--tih"
                onClick={() => setIzbrani(koloni
                  .map((kolona) => kolona.klyuch)
                  .filter((klyuch) => vidimi.includes(klyuch) || zadalzhitelni.includes(klyuch)))}
              >
                Само видимите
              </button>
            </div>

            <fieldset className="izt__koloni">
              <legend className="vizualno-skrito">Колони във файла</legend>

              {koloni.map((kolona) => (
                <label key={kolona.klyuch} className="izt__kolona">
                  <input
                    type="checkbox"
                    checked={kolona.zadalzhitelna || izbrani.includes(kolona.klyuch)}
                    disabled={kolona.zadalzhitelna}
                    aria-describedby={kolona.zadalzhitelna ? `${id}-vinagi` : undefined}
                    onChange={(sabitie) => smeniKolona(kolona.klyuch, sabitie.target.checked)}
                  />
                  <span>{kolona.ime}</span>
                  {kolona.zadalzhitelna && (
                    <small className="izt__vinagi" id={`${id}-vinagi`}>Винаги е във файла</small>
                  )}
                </label>
              ))}
            </fieldset>
          </>
        )}

        <p className="izt__obobshtenie" aria-live="polite">
          {stapka === 1
            ? `Във файла влизат всички ${broyRedove} ${broyRedove === 1 ? 'ред' : 'реда'} за ${periodTekst}, не само видимата страница, и ред „Общо“.`
            : obobshtenieNaIzbora(format, broyRedove, izbrani.length, periodTekst)}
        </p>

        {greshka && (
          <p className="forma__greshka izt__greshka" role="alert">{greshka}</p>
        )}
      </div>

      <footer className="izt__butoni">
        {stapka === 1 ? (
          <>
            <button
              type="button"
              className="forma__but forma__but--tih"
              onClick={() => dialogRef.current?.close()}
            >
              Отказ
            </button>
            <button
              type="button"
              className="forma__but forma__but--glaven"
              onClick={() => {
                setGreshka(null);
                setStapka(2);
              }}
            >
              Напред
            </button>
          </>
        ) : (
          <>
            <button
              type="button"
              className="forma__but forma__but--tih"
              disabled={zaet}
              onClick={() => {
                setGreshka(null);
                setStapka(1);
              }}
            >
              Назад
            </button>
            <button
              type="button"
              className="forma__but forma__but--glaven"
              disabled={zaet}
              aria-disabled={zaet || undefined}
              onClick={() => void izteglyane()}
            >
              {zaet ? 'Изтегля се…' : 'Изтегли'}
            </button>
          </>
        )}
      </footer>
    </dialog>
  );
}
