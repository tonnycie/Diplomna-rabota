import { useEffect, useState } from 'react';

import {
  DNI_NA_SEDMICATA,
  IMENA_NA_MESECITE,
  denKamNiz,
  dobaviDni,
  mesecNaDen,
  pokazhiDen,
  predishenMesec,
  sedmiciteNaMeseca,
  sledvashtMesec,
  vObhvata,
} from '../kalendarDni';
import type { Mesec } from '../kalendarDni';

import './KalendarObhvat.css';

interface MesechnaReshetkaProps {
  /** Видимият месец. Държи го родителят: написана дата мести решетката. */
  mesec: Mesec;
  onMesec: (mesec: Mesec) => void;

  /** Двата края, `YYYY-MM-DD`; празен край — още не е избран. */
  nachalo: string;
  kray: string;
  onIzberi: (den: string) => void;

  /** Годините в менюто. */
  parvaGodina: number;
  poslednaGodina: number;

  /**
   * Стрелките и клавиатурата спират на границите на годините. „Поръчки“ не
   * го иска (там стрелките вървят свободно, както досега); „Анализи“ — да.
   */
  ogranichi?: boolean;

  /**
   * Последният избираем ден. Дните след него се виждат, но са сиви и не се
   * избират: `aria-disabled`, не `disabled`, иначе фокусът на стрелките се
   * губи върху тях.
   */
  posledenIzbiraem?: string;

  /** Денят, от който тръгва фокусът при първото рисуване. */
  nachalenFokus: string;

  /** Фокусът тръгва ОТ решетката: стрелките работят веднага, без Tab дотам. */
  fokusPriOtvaryane?: boolean;
}

/**
 * Месечната решетка с избор на диапазон — обща за „Поръчки“ и „Анализи“.
 *
 * Годините, последният избираем ден и границите са свойства, защото двата
 * екрана ги искат различни. Самият избор (кой клик е начало и кой край) е на
 * родителя: тук е само рисуването и клавиатурата.
 */
export function MesechnaReshetka({
  mesec,
  onMesec,
  nachalo,
  kray,
  onIzberi,
  parvaGodina,
  poslednaGodina,
  ogranichi = false,
  posledenIzbiraem,
  nachalenFokus,
  fokusPriOtvaryane = true,
}: MesechnaReshetkaProps) {
  const [fokus, setFokus] = useState(nachalenFokus);
  const [mestiFokusa, setMestiFokusa] = useState(fokusPriOtvaryane);

  const parviDen = denKamNiz(parvaGodina, 1, 1);
  const posledenDen = denKamNiz(poslednaGodina, 12, 31);

  // Фокусът се мести СЛЕД рисуването: дотогава бутонът на новия ден го няма.
  useEffect(() => {
    if (mestiFokusa) {
      document.getElementById(`kal-den-${fokus}`)?.focus();
      setMestiFokusa(false);
    }
  }, [fokus, mestiFokusa]);

  const vMeseca = (den: string) =>
    Number(den.slice(0, 4)) === mesec.godina && Number(den.slice(5, 7)) === mesec.mesec;

  // Фокусираният ден е винаги във видимия месец: иначе Tab води до ден, който
  // не се вижда, а стрелките „връщат“ човека в месец, който вече не гледа.
  const tabDen = vMeseca(fokus) ? fokus : denKamNiz(mesec.godina, mesec.mesec, 1);

  function premesti(broy: number) {
    let nov = dobaviDni(tabDen, broy);

    if (ogranichi) {
      nov = nov < parviDen ? parviDen : nov > posledenDen ? posledenDen : nov;
    }

    setFokus(nov);
    onMesec(mesecNaDen(nov));
    setMestiFokusa(true);
  }

  const predishen = predishenMesec(mesec);
  const sledvasht = sledvashtMesec(mesec);
  const mozheNazad = !ogranichi || predishen.godina >= parvaGodina;
  const mozheNapred = !ogranichi || sledvasht.godina <= poslednaGodina;

  const godini = Array.from(
    { length: poslednaGodina - parvaGodina + 1 },
    (_nishto, poreden) => parvaGodina + poreden,
  );

  // Докато вторият край го няма, самото начало се откроява.
  const pokazanDo = kray !== '' ? kray : nachalo;

  return (
    <>
      <div className="kal__glava">
        <button
          type="button"
          className="kal__strelka"
          aria-label="Предишен месец"
          disabled={!mozheNazad}
          onClick={() => onMesec(predishen)}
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
              onMesec({ godina: Number(sabitie.target.value), mesec: mesec.mesec })}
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
          disabled={!mozheNapred}
          onClick={() => onMesec(sledvasht)}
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
          {sedmiciteNaMeseca(mesec).map((sedmica, poreden) => (
            // Редът е ред от месеца: няма друг ключ освен мястото му.
            <tr key={poreden}>
              {sedmica.map((den, myasto) => {
                if (den === null) {
                  return <td key={`prazno-${myasto}`} className="kal__kletka" />;
                }

                const zabranen = posledenIzbiraem !== undefined && den > posledenIzbiraem;
                const vatre = vObhvata(den, nachalo, pokazanDo);
                let klas = 'kal__den';

                if (vatre) {
                  klas += den === nachalo || den === pokazanDo ? ' kal__den--kray' : ' kal__den--vatre';
                }

                if (zabranen) {
                  klas += ' kal__den--zabranen';
                }

                return (
                  <td key={den} className="kal__kletka">
                    <button
                      type="button"
                      id={`kal-den-${den}`}
                      className={klas}
                      tabIndex={den === tabDen ? 0 : -1}
                      aria-label={zabranen ? `${pokazhiDen(den)}, бъдещ ден` : pokazhiDen(den)}
                      aria-pressed={vatre}
                      aria-disabled={zabranen || undefined}
                      onClick={() => {
                        setFokus(den);

                        if (!zabranen) {
                          onIzberi(den);
                        }
                      }}
                    >
                      {Number(den.slice(8, 10))}
                    </button>
                  </td>
                );
              })}
            </tr>
          ))}
        </tbody>
      </table>
    </>
  );
}
