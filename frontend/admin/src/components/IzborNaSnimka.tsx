import { useEffect, useRef, useState } from 'react';
import { useQuery } from '@tanstack/react-query';

import { adresZaPlochka, tarsiMediya, VID_SNIMKA } from '../api/media';
import { useOtlozheno } from '../hooks/useOtlozheno';
import './IzborNaSnimka.css';

const PAGE_SIZE = 18;

interface IzborNaSnimkaProps {
  otvoren: boolean;
  izbrano: string | null;
  onIzbor: (id: string | null) => void;
  onZatvori: () => void;

  /**
   * Множествен избор: плочките се трупат и се потвърждават наведнъж.
   *
   * Галерията на продукта (Етап 5) иска поне шест снимки — по една на диалог
   * значат шест отваряния, шест търсения и шест затваряния за едно действие.
   * Единичният избор остава по подразбиране: трите оси на таксономията искат
   * точно една снимка.
   */
  mnozhestven?: boolean;
  onIzborNaNyakolko?: (ids: string[]) => void;
}

/**
 * Избор на снимка от медийната библиотека — първата употреба на Етап 2 от
 * друг екран.
 *
 * Самата библиотека остава мястото за качване: диалогът само ИЗБИРА. Иначе
 * същият код за опашка, прогрес и дедупликация би трябвало да живее на две
 * места, а разминаването между тях щеше да се види едва при голям файл.
 */
export function IzborNaSnimka({
  otvoren,
  izbrano,
  onIzbor,
  onZatvori,
  mnozhestven = false,
  onIzborNaNyakolko,
}: IzborNaSnimkaProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [search, setSearch] = useState('');
  const [izbrani, setIzbrani] = useState<string[]>([]);

  const otlozheno = useOtlozheno(search);

  // Заявката тръгва само когато диалогът се отвори: формата се отваря много
  // по-често, отколкото снимката се сменя.
  //
  // Само снимки: в библиотеката има и PDF, а сървърът отказва документ за
  // снимка (Р183). Предложен тук, той би бил избор, който винаги пада.
  const { data, isLoading, error } = useQuery({
    queryKey: ['mediya-izbor', VID_SNIMKA, otlozheno],
    queryFn: () =>
      tarsiMediya({ search: otlozheno, page: 1, pageSize: PAGE_SIZE, kind: VID_SNIMKA }),
    enabled: otvoren,
  });

  // <dialog> дава капан за фокуса и затваряне с Esc наготово.
  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      // Изборът се изчиства при отваряне: остатък от предишния път би
      // добавил снимки, които човекът не вижда избрани.
      setIzbrani([]);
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
          Няма снимки по това търсене. Качването става във „Файлове“, „Добави снимка“.
        </p>
      )}

      {redove.length > 0 && (
        <ul className="izbor__reshetka">
          {redove.map((red) => (
            <li key={red.id}>
              <button
                type="button"
                className={
                  'izbor__plochka'
                  + (mnozhestven
                    ? izbrani.includes(red.id)
                      ? ' izbor__plochka--izbrana'
                      : ''
                    : red.id === izbrano
                      ? ' izbor__plochka--izbrana'
                      : '')
                }
                onClick={() => {
                  if (mnozhestven) {
                    setIzbrani((predishni) =>
                      predishni.includes(red.id)
                        ? predishni.filter((edno) => edno !== red.id)
                        : [...predishni, red.id],
                    );

                    return;
                  }

                  onIzbor(red.id);
                  onZatvori();
                }}
                aria-pressed={mnozhestven ? izbrani.includes(red.id) : red.id === izbrano}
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
        {mnozhestven && (
          <button
            type="button"
            className="izbor__butone"
            disabled={izbrani.length === 0}
            onClick={() => {
              onIzborNaNyakolko?.(izbrani);
              onZatvori();
            }}
          >
            {izbrani.length === 0
              ? 'Избери снимки'
              : `Добави избраните (${izbrani.length})`}
          </button>
        )}

        {!mnozhestven && izbrano && (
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
