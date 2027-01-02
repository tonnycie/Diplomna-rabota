import { useEffect, useId, useRef, useState } from 'react';
import type { FormEvent } from 'react';

import { LOSH_ADRES, opraviAdres } from './html';
import { BROY_KOLONI, MESTA_NA_SNIMKA, RAZPREDELENIYA, SHIRINI_NA_SNIMKA } from './statiya';
import type { MyastoNaSnimka, Razpredelenie, ShirinaNaSnimka } from './statiya';
import { LOSHO_VIDEO, videoOtAdres } from './videoAdres';

/*
 * Прозорчетата на блоковете в статията: колони, видео и бутон. `<dialog>` с
 * `showModal()` — капанът за фокуса и Esc са наготово, както в „Връзка“.
 */

/** Ширините на колоните в рисунката, в дванайсетини. */
const SHIRINI: Record<Razpredelenie, number[]> = {
  '50-50': [6, 6],
  '33-66': [4, 8],
  '66-33': [8, 4],
  '33-33-33': [4, 4, 4],
  '25-50-25': [3, 6, 3],
};

const IMENA: Record<Razpredelenie, string> = {
  '50-50': 'Две равни',
  '33-66': 'Тясна и широка',
  '66-33': 'Широка и тясна',
  '33-33-33': 'Три равни',
  '25-50-25': 'Широка в средата',
};

/** Малката рисунка на разпределението. */
export function RisunkaNaKolonite({ razpredelenie }: { razpredelenie: Razpredelenie }) {
  let x = 0;

  return (
    <svg aria-hidden="true" width="48" height="24" viewBox="0 0 48 24">
      {SHIRINI[razpredelenie].map((shirina, nomer) => {
        const lyavo = x;

        x += shirina * 4;

        return (
          <rect key={nomer} x={lyavo + 1} y="2" width={shirina * 4 - 2} height="20" rx="2" fill="currentColor" opacity="0.55" />
        );
      })}
    </svg>
  );
}

export function imeNaRazpredelenie(razpredelenie: Razpredelenie): string {
  return `${IMENA[razpredelenie]} (${BROY_KOLONI[razpredelenie]} колони)`;
}

function useDialog() {
  const ref = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    ref.current?.showModal();
  }, []);

  return ref;
}

interface IzborNaKoloniProps {
  /** Сегашното, когато се сменя разпределението на готов ред. */
  sega?: Razpredelenie;
  onIzbor: (razpredelenie: Razpredelenie) => void;
  onClose: () => void;
}

/** Петте разпределения с рисунка. Смяната по-късно не губи нищо. */
export function IzborNaKoloni({ sega, onIzbor, onClose }: IzborNaKoloniProps) {
  const ref = useDialog();

  return (
    <dialog ref={ref} className="forma__dialog viz-redaktor__dialog" aria-label="Колони" onClose={onClose}>
      <h2>Колони</h2>

      <div className="blok-koloni__izbor" role="group" aria-label="Разпределение">
        {RAZPREDELENIYA.map((razpredelenie) => (
          <button
            key={razpredelenie}
            type="button"
            className="blok-koloni__vid"
            aria-pressed={razpredelenie === sega}
            onClick={() => onIzbor(razpredelenie)}
          >
            <RisunkaNaKolonite razpredelenie={razpredelenie} />
            <span>{imeNaRazpredelenie(razpredelenie)}</span>
          </button>
        ))}
      </div>

      <div className="forma__dialog-butoni">
        <button type="button" className="forma__but" onClick={() => ref.current?.close()}>
          Отказ
        </button>
      </div>
    </dialog>
  );
}

interface VideoProps {
  onSave: (video: string) => void;
  onClose: () => void;
}

/** Връзката към видеото. Без заявка към сайта: ид-то се взима от самия адрес. */
export function KutiyaVideo({ onSave, onClose }: VideoProps) {
  const ref = useDialog();
  const id = useId();
  const [adres, setAdres] = useState('');
  const [losh, setLosh] = useState(false);

  function zapazi(event: FormEvent) {
    event.preventDefault();

    const video = videoOtAdres(adres);

    if (video === null) {
      setLosh(true);
    } else {
      onSave(video);
    }
  }

  return (
    <dialog ref={ref} className="forma__dialog viz-redaktor__dialog" aria-label="Видео" onClose={onClose}>
      <h2>Видео</h2>

      <form className="viz-redaktor__forma" onSubmit={zapazi} noValidate>
        <label className="forma__etiket" htmlFor={`${id}-adres`}>
          Връзка към видеото
        </label>
        <input
          id={`${id}-adres`}
          className="forma__vhod"
          type="text"
          inputMode="url"
          placeholder="https://www.youtube.com/watch?v=…"
          value={adres}
          aria-invalid={losh || undefined}
          aria-describedby={losh ? `${id}-greshka` : undefined}
          onChange={(event) => {
            setAdres(event.target.value);
            setLosh(false);
          }}
        />

        {losh && (
          <p className="forma__greshka" id={`${id}-greshka`} role="alert">
            {LOSHO_VIDEO}
          </p>
        )}

        <div className="forma__dialog-butoni">
          <button type="submit" className="forma__but forma__but--glaven">
            Вмъкни
          </button>
          <button type="button" className="forma__but" onClick={() => ref.current?.close()}>
            Отказ
          </button>
        </div>
      </form>
    </dialog>
  );
}

interface ButonProps {
  tekst?: string;
  adres?: string;
  onSave: (tekst: string, adres: string) => void;
  onClose: () => void;
}

/** „Текст“ и „Адрес“ на бутона. Адресът минава през `opraviAdres`, като при връзка. */
export function KutiyaButon({ tekst: nachalenTekst = '', adres: nachalenAdres = '', onSave, onClose }: ButonProps) {
  const ref = useDialog();
  const id = useId();
  const [tekst, setTekst] = useState(nachalenTekst);
  const [adres, setAdres] = useState(nachalenAdres);
  const [greshka, setGreshka] = useState<'tekst' | 'adres' | null>(null);

  function zapazi(event: FormEvent) {
    event.preventDefault();

    const opraven = opraviAdres(adres);

    if (tekst.trim() === '') {
      setGreshka('tekst');
    } else if (opraven === null) {
      setGreshka('adres');
    } else {
      onSave(tekst.trim(), opraven);
    }
  }

  return (
    <dialog ref={ref} className="forma__dialog viz-redaktor__dialog" aria-label="Бутон" onClose={onClose}>
      <h2>Бутон</h2>

      <form className="viz-redaktor__forma" onSubmit={zapazi} noValidate>
        <label className="forma__etiket" htmlFor={`${id}-tekst`}>
          Текст
        </label>
        <input
          id={`${id}-tekst`}
          className="forma__vhod"
          type="text"
          maxLength={80}
          value={tekst}
          aria-invalid={greshka === 'tekst' || undefined}
          onChange={(event) => {
            setTekst(event.target.value);
            setGreshka(null);
          }}
        />

        {greshka === 'tekst' && (
          <p className="forma__greshka" role="alert">
            Напиши текста на бутона.
          </p>
        )}

        <label className="forma__etiket" htmlFor={`${id}-adres`}>
          Адрес
        </label>
        <input
          id={`${id}-adres`}
          className="forma__vhod"
          type="text"
          value={adres}
          aria-invalid={greshka === 'adres' || undefined}
          onChange={(event) => {
            setAdres(event.target.value);
            setGreshka(null);
          }}
        />

        {greshka === 'adres' && (
          <p className="forma__greshka" role="alert">
            {LOSH_ADRES}
          </p>
        )}

        <div className="forma__dialog-butoni">
          <button type="submit" className="forma__but forma__but--glaven">
            Запази
          </button>
          <button type="button" className="forma__but" onClick={() => ref.current?.close()}>
            Отказ
          </button>
        </div>
      </form>
    </dialog>
  );
}

const IMENA_NA_SHIRINITE: Record<ShirinaNaSnimka, string> = { '': 'Цяла', '75': '75%', '50': '50%', '33': '33%' };

const IMENA_NA_MESTATA: Record<MyastoNaSnimka, string> = { '': 'Вляво', sreda: 'В средата', dyasno: 'Вдясно' };

interface SnimkaProps {
  shirina: ShirinaNaSnimka;
  myasto: MyastoNaSnimka;
  alt: string;
  onSave: (shirina: ShirinaNaSnimka, myasto: MyastoNaSnimka, alt: string) => void;
  onClose: () => void;
}

/**
 * „Настройки на снимката“ (4.3): ширината, мястото и алтернативният текст.
 * Обтичане от текст няма (решение 8): текст до снимка се прави с колони.
 */
export function KutiyaSnimka({ shirina: nachalnaShirina, myasto: nachalnoMyasto, alt: nachalenAlt, onSave, onClose }: SnimkaProps) {
  const ref = useDialog();
  const id = useId();
  const [shirina, setShirina] = useState(nachalnaShirina);
  const [myasto, setMyasto] = useState(nachalnoMyasto);
  const [alt, setAlt] = useState(nachalenAlt);

  function zapazi(event: FormEvent) {
    event.preventDefault();
    onSave(shirina, myasto, alt.trim());
  }

  return (
    <dialog ref={ref} className="forma__dialog viz-redaktor__dialog" aria-label="Настройки на снимката" onClose={onClose}>
      <h2>Настройки на снимката</h2>

      <form className="viz-redaktor__forma" onSubmit={zapazi} noValidate>
        <fieldset className="blok-snimka__grupa">
          <legend className="forma__etiket">Ширина</legend>
          {SHIRINI_NA_SNIMKA.map((stoynost) => (
            <label key={stoynost || 'tsyala'} className="blok-snimka__izbor">
              <input
                type="radio"
                name={`${id}-shirina`}
                value={stoynost}
                checked={shirina === stoynost}
                onChange={() => setShirina(stoynost)}
              />
              {IMENA_NA_SHIRINITE[stoynost]}
            </label>
          ))}
        </fieldset>

        <fieldset className="blok-snimka__grupa">
          <legend className="forma__etiket">Място</legend>
          {MESTA_NA_SNIMKA.map((stoynost) => (
            <label key={stoynost || 'lyavo'} className="blok-snimka__izbor">
              <input
                type="radio"
                name={`${id}-myasto`}
                value={stoynost}
                checked={myasto === stoynost}
                onChange={() => setMyasto(stoynost)}
              />
              {IMENA_NA_MESTATA[stoynost]}
            </label>
          ))}
        </fieldset>

        <label className="forma__etiket" htmlFor={`${id}-alt`}>
          Алтернативен текст
        </label>
        <input
          id={`${id}-alt`}
          className="forma__vhod"
          type="text"
          maxLength={300}
          value={alt}
          aria-describedby={`${id}-alt-podskazka`}
          onChange={(event) => setAlt(event.target.value)}
        />
        <p className="forma__podskazka" id={`${id}-alt-podskazka`}>
          Какво има на снимката — за хората, които не я виждат.
        </p>

        <div className="forma__dialog-butoni">
          <button type="submit" className="forma__but forma__but--glaven">
            Запази
          </button>
          <button type="button" className="forma__but" onClick={() => ref.current?.close()}>
            Отказ
          </button>
        </div>
      </form>
    </dialog>
  );
}
