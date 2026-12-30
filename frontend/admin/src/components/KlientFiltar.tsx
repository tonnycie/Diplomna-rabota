import { useEffect, useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';

import { tarsiKlienti } from '../api/porachki';
import type { OrderCustomerRow } from '../api/porachki';
import { useOtlozheno } from '../hooks/useOtlozheno';

import './templates/FormPage.css';
import './TarsachkaNaProdukti.css';

// Чипчето с ✕ е общото на двата филтъра — живее при календарчето.
import './KalendarObhvat.css';

const NAY_MALKO_ZNACI = 2;

/** Избраният клиент на филтъра. Имейлът е самият филтър; името е за чипчето. */
export interface IzbranKlient {
  name: string;
  email: string;
}

interface KlientFiltarProps {
  izbran: IzbranKlient | null;
  onPick: (klient: IzbranKlient | null) => void;
}

/**
 * Филтърът по клиент (решение 6): попъп с динамично търсене В САМИТЕ поръчки
 * (DISTINCT име + имейл) — така хваща и гостите без профил. Изборът е точен
 * филтър по имейл, показан като чипче „Виктор (v@…) ✕“.
 */
export function KlientFiltar({ izbran, onPick }: KlientFiltarProps) {
  const [otvoren, setOtvoren] = useState(false);
  const butonRef = useRef<HTMLButtonElement>(null);

  return (
    <>
      <span className={izbran ? 'kal-chip' : undefined}>
        <button
          ref={butonRef}
          type="button"
          className="por-sp__filtar"
          aria-haspopup="dialog"
          aria-label={izbran ? `Клиент: ${izbran.name} (${izbran.email})` : 'Филтър по клиент'}
          onClick={() => setOtvoren(true)}
        >
          {izbran ? `${izbran.name} (${izbran.email})` : 'Клиент'}
        </button>

        {izbran && (
          <button
            type="button"
            className="kal-chip__mahni"
            aria-label="Изчисти филтъра по клиент"
            onClick={() => onPick(null)}
          >
            ✕
          </button>
        )}
      </span>

      {/* Рисува се само докато е отворен: при всяко отваряне полето е празно,
          а затворен попъп не праща заявки. */}
      {otvoren && (
        <KlientPopap
          onPick={(klient) => {
            onPick(klient);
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

function KlientPopap({
  onPick,
  onClose,
}: {
  onPick: (klient: IzbranKlient) => void;
  onClose: () => void;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const poleRef = useRef<HTMLInputElement>(null);
  const [tekst, setTekst] = useState('');

  const duma = tekst.trim();
  const otlozhena = useOtlozheno(duma);
  const stiga = duma.length >= NAY_MALKO_ZNACI;

  useEffect(() => {
    dialogRef.current?.showModal();
    poleRef.current?.focus();
  }, []);

  const namereni = useQuery({
    queryKey: ['porachki', 'klienti', otlozhena],
    queryFn: () => tarsiKlienti(otlozhena),
    enabled: otlozhena.length >= NAY_MALKO_ZNACI,
  });

  // Отговорът е за написаното само когато изчакването е свършило: дотогава
  // резултатите на предишната дума не стоят под новата.
  const zaTaziDuma = stiga && duma === otlozhena;
  const rezultat = zaTaziDuma ? namereni.data : undefined;

  let sastoyanie: string;

  if (!stiga) {
    sastoyanie = `Напиши поне ${NAY_MALKO_ZNACI} знака — име или имейл.`;
  } else if (rezultat) {
    sastoyanie = rezultat.length === 0
      ? `Няма клиенти по „${duma}“.`
      : `Намерени: ${rezultat.length}. Търси се в самите поръчки — и гостите са тук.`;
  } else if (zaTaziDuma && namereni.isError) {
    sastoyanie = 'Търсенето не се зареди. Опитай пак.';
  } else {
    sastoyanie = 'Търси…';
  }

  return (
    <dialog ref={dialogRef} className="tars-prod" aria-label="Търсене на клиент" onClose={onClose}>
      <div className="tars-prod__forma">
        <div className="tars-prod__gore">
          {/* `text`, не `search`: при `search` първият Esc само изпразва
              полето и попъпът остава отворен. */}
          <input
            ref={poleRef}
            className="forma__vhod"
            type="text"
            inputMode="search"
            autoComplete="off"
            spellCheck={false}
            value={tekst}
            placeholder="Име или имейл на клиент"
            aria-label="Име или имейл на клиент"
            onChange={(sabitie) => setTekst(sabitie.target.value)}
          />

          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => dialogRef.current?.close()}
          >
            Затвори
          </button>
        </div>

        {rezultat && rezultat.length > 0 && (
          <ul className="tars-prod__spisak">
            {rezultat.map((red: OrderCustomerRow) => (
              <li key={red.email}>
                <button
                  type="button"
                  className="tars-prod__red"
                  onClick={() => onPick({ name: red.name, email: red.email })}
                >
                  <span className="tars-prod__ime">
                    {red.name}
                    <span className="tars-prod__drebno">{red.email}</span>
                  </span>

                  <span className="tars-prod__chisla">
                    {red.orders === 1 ? '1 поръчка' : `${red.orders} поръчки`}
                  </span>
                </button>
              </li>
            ))}
          </ul>
        )}

        <div className="tars-prod__dolu">
          <p className="tars-prod__sastoyanie" role="status">
            {sastoyanie}
          </p>
        </div>
      </div>
    </dialog>
  );
}
