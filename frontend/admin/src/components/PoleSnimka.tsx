import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';

import { vzemiFayl } from '../api/media';
import { IzborNaSnimka } from './IzborNaSnimka';

interface PoleSnimkaProps {
  label: string;
  izbrano: string | null;
  hint?: string;
  error?: string;
  onSmyana: (id: string | null) => void;
}

/**
 * Поле за снимка от медийната библиотека. Трите оси на таксономията го искат
 * (плочка на категория, лого на марка, снимка на таг), а Етап 5 ще го иска за
 * продуктите — затова е компонент, не третото копие на същите четирийсет реда.
 */
export function PoleSnimka({ label, izbrano, hint, error, onSmyana }: PoleSnimkaProps) {
  const [otvoren, setOtvoren] = useState(false);

  // Записът носи само ид-то на снимката, за да не повлече цялата медия при
  // всяко четене на списъка — затова адресът ѝ се чете отделно.
  const snimka = useQuery({
    queryKey: ['mediya', izbrano],
    queryFn: () => vzemiFayl(izbrano ?? ''),
    enabled: izbrano !== null,
  });

  return (
    <div className="forma__pole">
      <span className="forma__etiket">{label}</span>

      <div className="taks-forma__snimka">
        {izbrano && snimka.data ? (
          <img
            className="taks-forma__preglet"
            src={snimka.data.url}
            alt={snimka.data.altText ?? snimka.data.originalFileName}
          />
        ) : (
          <span className="taks-forma__bez-snimka">Няма избрана снимка</span>
        )}

        <div className="taks-forma__snimka-butoni">
          <button type="button" className="forma__but" onClick={() => setOtvoren(true)}>
            {izbrano ? 'Смени' : 'Избери снимка'}
          </button>

          {izbrano && (
            <button
              type="button"
              className="forma__but forma__but--tih"
              onClick={() => onSmyana(null)}
            >
              Махни
            </button>
          )}
        </div>
      </div>

      {hint && <p className="forma__podskazka">{hint}</p>}

      {error && <p className="forma__greshka">{error}</p>}

      <IzborNaSnimka
        otvoren={otvoren}
        izbrano={izbrano}
        onIzbor={onSmyana}
        onZatvori={() => setOtvoren(false)}
      />
    </div>
  );
}
