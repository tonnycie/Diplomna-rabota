import { useEffect, useRef, useState } from 'react';

import {
  DNI_NA_SEDMICATA,
  IMENA_NA_MESECITE,
  dobaviDni,
  mesecNaDen,
  podrediKraishtata,
  pokazhiDen,
  predishenMesec,
  sedmiciteNaMeseca,
  sledvashtMesec,
  vObhvata,
} from '../kalendarDni';
import type { Mesec } from '../kalendarDni';

import './templates/FormPage.css';
import './KalendarObhvat.css';

/** Годините в менюто: магазинът няма поръчки отпреди 2026. */
const PARVATA_GODINA = 2026;

interface KalendarObhvatProps {
  /** Двата края, `YYYY-MM-DD`, или празно. Една дата значи от = до. */
  ot: string;
  doKoga: string;
  onChange: (ot: string, doKoga: string) => void;
}

/**
 * Филтърът по период: календарче „от–до“ (решение 5), свой компонент без
 * библиотека. Затворено е бутонче с периода; отворено е месечна решетка с
 * два клика — начало и край, а една дата прави от = до.
 */
export function KalendarObhvat({ ot, doKoga, onChange }: KalendarObhvatProps) {
  const [otvoren, setOtvoren] = useState(false);
  const butonRef = useRef<HTMLButtonElement>(null);

  const izbran = ot !== '' && doKoga !== '';

  const nadpis = izbran
    ? ot === doKoga
      ? pokazhiDen(ot)
      : `${pokazhiDen(ot)} – ${pokazhiDen(doKoga)}`
    : 'Период';

  return (
    <>
      <span className={izbran ? 'kal-chip' : undefined}>
        <button
          ref={butonRef}
          type="button"
          className="por-sp__filtar"
          aria-haspopup="dialog"
          aria-label={izbran ? `Период: ${nadpis}` : 'Филтър по период'}
          onClick={() => setOtvoren(true)}
        >
          {nadpis}
        </button>

        {izbran && (
          <button
            type="button"
            className="kal-chip__mahni"
            aria-label="Изчисти периода"
            onClick={() => onChange('', '')}
          >
            ✕
          </button>
        )}
      </span>

      {/* Рисува се само докато е отворен: всяко отваряне тръгва от записания
          период, а затворен попъп не държи състояние. */}
      {otvoren && (
        <KalendarPopap
          ot={ot}
          doKoga={doKoga}
          onApply={(novoOt, novoDo) => {
            onChange(novoOt, novoDo);
            setOtvoren(false);
            butonRef.current?.focus();
          }}
          onClose={() => {
            setOtvoren(false);
            butonRef.current?.focus();
          }}
        />
      )}
    </>
  );
}

function dnes(): string {
  const sega = new Date();

  return `${sega.getFullYear()}-${String(sega.getMonth() + 1).padStart(2, '0')}-${String(
    sega.getDate(),
  ).padStart(2, '0')}`;
}

function KalendarPopap({
  ot,
  doKoga,
  onApply,
  onClose,
}: {
  ot: string;
  doKoga: string;
  onApply: (ot: string, doKoga: string) => void;
  onClose: () => void;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [nachalo, setNachalo] = useState(ot);
  const [kray, setKray] = useState(doKoga);
  const [mesec, setMesec] = useState<Mesec>(mesecNaDen(ot || dnes()));
  const [fokus, setFokus] = useState(ot || dnes());

  // Фокусът тръгва ОТ решетката: стрелките работят веднага, без Tab дотам.
  const [mestiFokusa, setMestiFokusa] = useState(true);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  // Стрелките местят фокусирания ден; излезе ли от месеца, месецът го следва.
  // Фокусът се мести СЛЕД рисуването: дотогава бутонът на новия ден го няма.
  useEffect(() => {
    if (mestiFokusa) {
      document.getElementById(`kal-den-${fokus}`)?.focus();
      setMestiFokusa(false);
    }
  }, [fokus, mestiFokusa]);

  function izberi(den: string) {
    // Първият клик е начало, вторият — край; по-ранен втори клик разменя.
    // Трети клик започва нов избор: диапазонът е два клика, не три.
    if (nachalo === '' || kray !== '') {
      setNachalo(den);
      setKray('');

      return;
    }

    const [novoOt, novoDo] = podrediKraishtata(nachalo, den);

    setNachalo(novoOt);
    setKray(novoDo);
  }

  function premesti(broy: number) {
    const nov = dobaviDni(fokus, broy);

    setFokus(nov);
    setMesec(mesecNaDen(nov));
    setMestiFokusa(true);
  }

  function smeniMesec(nov: Mesec) {
    setMesec(nov);

    // Фокусираният ден остава в видимия месец: иначе стрелките „връщат“
    // човека в месец, който вече не гледа.
    setFokus(`${nov.godina}-${String(nov.mesec).padStart(2, '0')}-01`);
  }

  const sedmici = sedmiciteNaMeseca(mesec);

  // Докато вторият край го няма, самото начало се откроява.
  const pokazanOt = nachalo;
  const pokazanDo = kray !== '' ? kray : nachalo;

  const godini = Array.from(
    { length: new Date().getFullYear() - PARVATA_GODINA + 2 },
    (_nishto, poreden) => PARVATA_GODINA + poreden,
  );

  return (
    <dialog ref={dialogRef} className="kal" aria-label="Избор на период" onClose={onClose}>
      <div className="kal__glava">
        <button
          type="button"
          className="kal__strelka"
          aria-label="Предишен месец"
          onClick={() => smeniMesec(predishenMesec(mesec))}
        >
          ‹
        </button>

        <span className="kal__mesec" aria-live="polite">
          {IMENA_NA_MESECITE[mesec.mesec - 1]}
          {' '}
          <select
            className="kal__godina"
            aria-label="Година"
            value={mesec.godina}
            onChange={(sabitie) =>
              smeniMesec({ godina: Number(sabitie.target.value), mesec: mesec.mesec })}
          >
            {godini.map((godina) => (
              <option key={godina} value={godina}>
                {godina}
              </option>
            ))}
          </select>
        </span>

        <button
          type="button"
          className="kal__strelka"
          aria-label="Следващ месец"
          onClick={() => smeniMesec(sledvashtMesec(mesec))}
        >
          ›
        </button>
      </div>

      <table
        className="kal__tablica"
        role="grid"
        aria-label="Дни на месеца"
        onKeyDown={(sabitie) => {
          const hodove: Record<string, number> = {
            ArrowLeft: -1,
            ArrowRight: 1,
            ArrowUp: -7,
            ArrowDown: 7,
          };

          const hod = hodove[sabitie.key];

          if (hod !== undefined) {
            sabitie.preventDefault();
            premesti(hod);
          }
        }}
      >
        <thead>
          <tr>
            {DNI_NA_SEDMICATA.map((den) => (
              <th key={den} scope="col" className="kal__den-ime">
                {den}
              </th>
            ))}
          </tr>
        </thead>
        <tbody>
          {sedmici.map((sedmica, poreden) => (
            // Редът е ред от месеца: няма друг ключ освен мястото му.
            <tr key={poreden}>
              {sedmica.map((den, myasto) =>
                den === null ? (
                  <td key={`prazno-${myasto}`} className="kal__kletka" />
                ) : (
                  <td key={den} className="kal__kletka">
                    <button
                      type="button"
                      id={`kal-den-${den}`}
                      className={
                        vObhvata(den, pokazanOt, pokazanDo)
                          ? den === pokazanOt || den === pokazanDo
                            ? 'kal__den kal__den--kray'
                            : 'kal__den kal__den--vatre'
                          : 'kal__den'
                      }
                      tabIndex={den === fokus ? 0 : -1}
                      aria-label={pokazhiDen(den)}
                      aria-pressed={vObhvata(den, pokazanOt, pokazanDo)}
                      onClick={() => {
                        setFokus(den);
                        izberi(den);
                      }}
                    >
                      {Number(den.slice(8, 10))}
                    </button>
                  </td>
                ))}
            </tr>
          ))}
        </tbody>
      </table>

      <p className="kal__sastoyanie" role="status">
        {nachalo === ''
          ? 'Избери начало.'
          : kray === ''
            ? `От ${pokazhiDen(nachalo)} — избери край или „Приложи“ за един ден.`
            : `${pokazhiDen(nachalo)} – ${pokazhiDen(kray)}`}
      </p>

      <div className="kal__dolu">
        <button
          type="button"
          className="forma__but forma__but--tih"
          onClick={() => {
            setNachalo('');
            setKray('');
          }}
        >
          Изчисти
        </button>

        <button
          type="button"
          className="forma__but forma__but--tih"
          onClick={() => dialogRef.current?.close()}
        >
          Затвори
        </button>

        <button
          type="button"
          className="forma__but forma__but--glaven"
          onClick={() => {
            // Празното чисти филтъра; една дата значи от = до (решение 5).
            if (nachalo === '') {
              onApply('', '');
            } else {
              onApply(nachalo, kray || nachalo);
            }
          }}
        >
          Приложи
        </button>
      </div>
    </dialog>
  );
}
