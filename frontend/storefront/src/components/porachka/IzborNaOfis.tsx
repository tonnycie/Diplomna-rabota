import { useEffect, useState } from 'react';

import type { Office } from '../../api/dostavka';
import { tarsiOfisi } from '../../api/dostavka';

/**
 * Името на офиса, без превозвачът да се изрече два пъти.
 *
 * В данните имената идват вече пълни — „Еконт „Руски““ — защото така ги
 * изписва и самият куриер. Слепването на `carrier` отпред дава „Еконт „Еконт
 * „Руски“““. Но името може и да е само „Руски“, ако търговецът го въведе така,
 * и тогава превозвачът трябва да се види.
 */
function imeNaOfisa(ofis: Office): string {
  return ofis.name.includes(ofis.carrier) ? ofis.name : `${ofis.carrier} ${ofis.name}`;
}

/**
 * Изборът на офис — ТЪРСЕНЕ, не падащ списък (решение 9 на макета).
 *
 * Поле за град, после офисите с адрес и работно време. Работното време е
 * истинската причина за избора на офис и се вижда ПРЕДИ него — падащ списък с
 * двеста имена не казва нито едно от двете.
 *
 * Търсенето тръгва след кратко изчакване, не при всяка буква: „Пловдив“ са
 * седем заявки, от които шест са за недовършена дума. Търси се наново и при
 * смяна на метода: „до офис“ предлага гишета, „до автомат“ — автомати (Р240).
 */
export function IzborNaOfis({
  metod,
  prevozvach,
  rezerven = false,
  grad,
  izbran,
  greshka,
  smeniGrada,
  izberi,
}: {
  metod: string;
  /** Само офисите на този куриер — резервният списък под картата (5.3). */
  prevozvach?: string;
  /** Под картата: празният списък казва какво да се направи, не „провери града“. */
  rezerven?: boolean;
  grad: string;
  izbran: string | null;
  greshka?: string;
  smeniGrada: (stoynost: string) => void;
  izberi: (ofis: Office | null) => void;
}) {
  const [ofisi, setOfisi] = useState<Office[]>([]);
  const [tarsi, setTarsi] = useState(false);

  const avtomati = metod === 'locker';
  const kakvo = avtomati ? 'автомат' : 'офис';

  useEffect(() => {
    const podryazan = grad.trim();

    if (podryazan.length < 2) {
      setOfisi([]);
      setTarsi(false);
      return;
    }

    setTarsi(true);

    let otkazano = false;

    const chasovnik = window.setTimeout(() => {
      void (async () => {
        try {
          const namereni = await tarsiOfisi(podryazan, metod, prevozvach);

          if (!otkazano) {
            setOfisi(namereni);
          }
        } catch {
          // Падналото търсене не е грешка на клиента: полето остава, списъкът
          // е празен и човекът може да опита с друго изписване.
          if (!otkazano) {
            setOfisi([]);
          }
        } finally {
          if (!otkazano) {
            setTarsi(false);
          }
        }
      })();
    }, 300);

    return () => {
      otkazano = true;
      window.clearTimeout(chasovnik);
    };
  }, [grad, metod, prevozvach]);

  return (
    <div className="por-ofis">
      <div className="por-f">
        {/* „Град“, не „Град или квартал“ (НВ5): сървърът търси по град, а
            „Лозенец“ не намираше нищо, макар офисът там да го има. */}
        <label htmlFor="por-ofis-grad">
          Град{' '}
          <i className="por-f__zvezda" aria-hidden="true">
            *
          </i>
          <span className="sr"> (задължително, за да видиш {avtomati ? 'автоматите' : 'офисите'})</span>
        </label>

        <input
          className="por-inp"
          id="por-ofis-grad"
          type="text"
          autoComplete="address-level2"
          placeholder="Започни да пишеш…"
          value={grad}
          onChange={(sabitie) => smeniGrada(sabitie.target.value)}
        />
      </div>

      {greshka && (
        <p className="por-f__greshka" role="alert">
          {greshka}
        </p>
      )}

      {/* Съобщението за търсене е `aria-live`, за да го чуе екранният четец:
          иначе списъкът се сменя под него безшумно. */}
      <div className="por-ofis__spisak" aria-live="polite">
        {grad.trim().length < 2 ? (
          <p className="por-ofis__prazno">
            Въведи град, за да видиш {avtomati ? 'автоматите' : 'офисите'}.
          </p>
        ) : tarsi ? (
          <p className="por-ofis__prazno">Търси се…</p>
        ) : ofisi.length === 0 ? (
          // В продукция локалният списък е празен (демо офисите са само в
          // разработка): тогава пътят е картата или доставка до адрес (Р314).
          <p className="por-ofis__prazno">
            {rezerven
              ? 'Списъкът е празен. Опитай картата пак или избери доставка до адрес.'
              : `Няма ${kakvo} в „${grad.trim()}“. Провери името на града.`}
          </p>
        ) : (
          ofisi.map((ofis) => (
            <label className="por-ofis__red" key={ofis.id} htmlFor={`por-ofis-${ofis.id}`}>
              <input
                type="radio"
                name="por-ofis"
                id={`por-ofis-${ofis.id}`}
                checked={izbran === ofis.id}
                onChange={() => izberi(ofis)}
              />

              <span>
                <span className="por-ofis__ime">{imeNaOfisa(ofis)}</span>
                <span className="por-ofis__red2">
                  {ofis.address} · {ofis.openingHours}
                </span>
              </span>

              {ofis.isAutomat && <span className="por-ofis__znak">автомат</span>}
            </label>
          ))
        )}
      </div>
    </div>
  );
}
