import { useEffect, useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';

import { adresZaPlochka, tarsiMediya } from '../api/media';
import { useOtlozheno } from '../hooks/useOtlozheno';
import './IzborNaSnimka.css';

const PAGE_SIZE = 18;

interface IzborNaSnimkaProps {
  otvoren: boolean;
  izbrano: string | null;
  onIzbor: (id: string | null) => void;
  onZatvori: () => void;
}

/**
 * Избор на снимка от медийната библиотека — първата употреба на Етап 2 от
 * друг екран.
 *
 * Самата библиотека остава мястото за качване: диалогът само ИЗБИРА. Иначе
 * същият код за опашка, прогрес и дедупликация би трябвало да живее на две
 * места, а разминаването между тях щеше да се види едва при голям файл.
 */
export function IzborNaSnimka({ otvoren, izbrano, onIzbor, onZatvori }: IzborNaSnimkaProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [search, setSearch] = useState('');

  const otlozheno = useOtlozheno(search);

  // Заявката тръгва само когато диалогът се отвори: формата се отваря много
  // по-често, отколкото снимката се сменя.
  const { data, isLoading, error } = useQuery({
    queryKey: ['mediya-izbor', otlozheno],
    queryFn: () => tarsiMediya({ search: otlozheno, page: 1, pageSize: PAGE_SIZE }),
    enabled: otvoren,
  });

  // <dialog> дава капан за фокуса и затваряне с Esc наготово.
  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  const redove = data?.items ?? [];

  return (
    <dialog className="izbor" ref={dialogRef} onCancel={onZatvori} aria-label="Избор на снимка">
      <div className="izbor__glava">
        <h2 className="izbor__zaglavie">Избор на снимка</h2>

        <input
          className="izbor__tarsene"
          type="search"
          value={search}
          onChange={(event) => setSearch(event.target.value)}
          placeholder="Търси по име, алт текст или заглавие"
          aria-label="Търсене в библиотеката"
        />
      </div>

      {isLoading && <p className="izbor__sastoyanie">Зарежда…</p>}

      {error && (
        <p className="izbor__sastoyanie izbor__sastoyanie--greshka">
          Библиотеката не се зареди.
        </p>
      )}

      {!isLoading && !error && redove.length === 0 && (
        <p className="izbor__sastoyanie">
          Няма снимки по това търсене. Качването става в „Медия“.
        </p>
      )}

      {redove.length > 0 && (
        <ul className="izbor__reshetka">
          {redove.map((red) => (
            <li key={red.id}>
              <button
                type="button"
                className={
                  'izbor__plochka' + (red.id === izbrano ? ' izbor__plochka--izbrana' : '')
                }
                onClick={() => {
                  onIzbor(red.id);
                  onZatvori();
                }}
                aria-pressed={red.id === izbrano}
              >
                <img
                  className="izbor__snimka"
                  src={adresZaPlochka(red)}
                  alt={red.altText ?? red.originalFileName}
                  loading="lazy"
                />
                <span className="izbor__ime">{red.title ?? red.originalFileName}</span>
              </button>
            </li>
          ))}
        </ul>
      )}

      <div className="izbor__butoni">
        {izbrano && (
          <button
            type="button"
            className="izbor__butone"
            onClick={() => {
              onIzbor(null);
              onZatvori();
            }}
          >
            Махни снимката
          </button>
        )}

        <button type="button" className="izbor__butone" onClick={onZatvori}>
          Затвори
        </button>
      </div>
    </dialog>
  );
}
