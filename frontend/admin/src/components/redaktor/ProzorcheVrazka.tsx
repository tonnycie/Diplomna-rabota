import { useCallback, useEffect, useId, useLayoutEffect, useRef, useState } from 'react';
import type { FormEvent, MouseEvent } from 'react';

import { adresZaOtvaryane } from '../../vitrina';
import { Ikona } from '../Ikona';
import { LOSH_ADRES, opraviAdres } from './html';

/** Разстоянието до връзката и до края на екрана, в пиксели. */
const PROLUKA = 6;

/* Чака малко, преди да се покаже: мишката често само минава през връзката. Преди да се
   скрие, чака повече, за да може да се стигне до самото прозорче. */
const DO_POKAZVANE = 150;
const DO_SKRIVANE = 300;

/**
 * При превъртане и писане връзката се мести, а мишката не: прозорчето би останало над
 * друг текст. `input` е за писане без клавиш, като от панела с емотикони.
 */
const SKRIVAT = ['scroll', 'keydown', 'input'];

/** Връзката в текста и кой от редовете ѝ е под мишката: дългата е на няколко. */
interface Posochena {
  element: HTMLAnchorElement;
  line: number;
}

/**
 * Коя връзка е под мишката. Докато адресът ѝ се редактира, мишката вече не решава нищо:
 * прозорчето се затваря само със запис, с отказ или с клик встрани.
 */
export function useVrazkaPodMishkata() {
  const [posochena, setPosochena] = useState<Posochena | null>(null);
  const [redaktira, setRedaktira] = useState(false);
  const taymer = useRef<number>(undefined);

  const skriy = useCallback(() => {
    clearTimeout(taymer.current);
    setPosochena(null);
    setRedaktira(false);
  }, []);

  useEffect(() => () => clearTimeout(taymer.current), []);

  function sled(vreme: number, rabota: () => void) {
    clearTimeout(taymer.current);
    taymer.current = window.setTimeout(rabota, vreme);
  }

  function izvan() {
    if (!redaktira) {
      sled(DO_SKRIVANE, skriy);
    }
  }

  function nadTeksta({ target, clientY, buttons }: MouseEvent) {
    // С натиснат бутон се избира текст.
    if (redaktira || buttons > 0) {
      return;
    }

    const element = target instanceof Element ? target.closest('a') : null;

    if (!element) {
      izvan();
    } else if (element === posochena?.element) {
      zadrazh();
    } else {
      const line = [...element.getClientRects()].findIndex(({ bottom }) => clientY <= bottom);

      sled(DO_POKAZVANE, () => setPosochena({ element, line }));
    }
  }

  function zadrazh() {
    clearTimeout(taymer.current);
  }

  return {
    posochena,
    redaktira,
    nadTeksta,
    izvan,
    zadrazh,
    skriy,
    redaktiray: () => setRedaktira(true),
  };
}

interface ProzorcheVrazkaProps {
  link: Posochena;
  editing: boolean;
  /** Без право на запис остава само адресът. */
  editable: boolean;
  onEdit: () => void;
  /** `null` маха връзката, а текстът ѝ остава. */
  onChange: (address: string | null) => void;
  onMouseEnter: () => void;
  onMouseLeave: () => void;
  onClose: () => void;
}

/**
 * Прозорчето над връзка в текста: адресът ѝ, а до него моливче и махане. Така връзката се
 * сменя на място, без да се маркира и без да се търси бутонът в лентата.
 */
export function ProzorcheVrazka({
  link: { element, line },
  editing,
  editable,
  onEdit,
  onChange,
  onMouseEnter,
  onMouseLeave,
  onClose,
}: ProzorcheVrazkaProps) {
  const ref = useRef<HTMLDivElement>(null);
  const adres = element.getAttribute('href') ?? '';

  const postavi = useCallback(() => {
    const prozorche = ref.current;
    const red = element.getClientRects()[line] ?? element.getBoundingClientRect();

    if (!prozorche) {
      return;
    }

    const { width, height } = prozorche.getBoundingClientRect();
    const sreda = red.left + (red.width - width) / 2;
    const otgore = red.top - height - PROLUKA;
    const nayDyasno = window.innerWidth - width - PROLUKA;
    const nayDolu = window.innerHeight - height - PROLUKA;

    // Под връзката само когато над нея няма място. Докато се редактира, остава в екрана и
    // когато връзката е превъртяна извън него.
    const myasto = otgore < PROLUKA ? red.bottom + PROLUKA : otgore;

    prozorche.style.left = `${Math.max(PROLUKA, Math.min(sreda, nayDyasno))}px`;
    prozorche.style.top = `${Math.max(PROLUKA, Math.min(myasto, nayDolu))}px`;
  }, [element, line]);

  // Преди рисуването: иначе се мярка на друго място. При всяко рисуване, защото полето за
  // адреса и грешката под него сменят размера.
  useLayoutEffect(() => {
    if (!ref.current?.matches(':popover-open')) {
      ref.current?.showPopover();
    }

    postavi();
  });

  useEffect(() => {
    const otvatre = ({ target }: Event) =>
      target instanceof globalThis.Node && ref.current?.contains(target);

    function skriy(event: Event) {
      if (!otvatre(event)) {
        onClose();
      }
    }

    // Написаният адрес не бива да се губи от едно превъртане: прозорчето тръгва с връзката.
    if (editing) {
      document.addEventListener('scroll', postavi, true);
      document.addEventListener('pointerdown', skriy, true);

      return () => {
        document.removeEventListener('scroll', postavi, true);
        document.removeEventListener('pointerdown', skriy, true);
      };
    }

    SKRIVAT.forEach((sabitie) => document.addEventListener(sabitie, skriy, true));

    return () =>
      SKRIVAT.forEach((sabitie) => document.removeEventListener(sabitie, skriy, true));
  }, [editing, onClose, postavi]);

  return (
    <div
      ref={ref}
      popover="manual"
      role="dialog"
      aria-label="Връзка в текста"
      className="viz-redaktor__vrazka"
      onMouseEnter={onMouseEnter}
      onMouseLeave={onMouseLeave}
    >
      {editing ? (
        <NovAdres address={adres} onSave={onChange} onCancel={onClose} />
      ) : (
        <>
          <Adres address={adres} />

          {editable && (
            <>
              <button
                type="button"
                className="viz-redaktor__but"
                aria-label="Редактиране на връзката"
                title="Редактиране на връзката"
                onClick={onEdit}
              >
                <Ikona path="M4 20h4L19.5 8.5l-4-4L4 16zM13 7l4 4" />
              </button>
              <button
                type="button"
                className="viz-redaktor__but"
                aria-label="Премахване на връзката"
                title="Премахване на връзката"
                onClick={() => onChange(null)}
              >
                <Ikona
                  path={
                    'M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1'
                    + 'M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1M4 4l16 16'
                  }
                />
              </button>
            </>
          )}
        </>
      )}
    </div>
  );
}

/** Кликва се и отваря страницата, за да се провери накъде води. */
function Adres({ address }: { address: string }) {
  // Мястото в страницата е в магазина, не в панела: оттук няма какво да се отвори.
  if (address.startsWith('#')) {
    return <span className="viz-redaktor__vrazka-adres">{address}</span>;
  }

  return (
    <a
      className="viz-redaktor__vrazka-adres"
      href={adresZaOtvaryane(address)}
      target="_blank"
      rel="noopener"
      title="Отваряне в нов раздел"
    >
      {address.replace(/^mailto:/i, '')}
    </a>
  );
}

interface NovAdresProps {
  address: string;
  onSave: (address: string) => void;
  onCancel: () => void;
}

function NovAdres({ address, onSave, onCancel }: NovAdresProps) {
  const id = useId();
  const poleRef = useRef<HTMLInputElement>(null);
  const [adres, setAdres] = useState(address);
  const [losh, setLosh] = useState(false);

  // Избран целият: новият адрес се поставя направо върху стария.
  useEffect(() => {
    poleRef.current?.focus({ preventScroll: true });
    poleRef.current?.select();
  }, []);

  function zapazi(event: FormEvent) {
    event.preventDefault();

    const opraven = opraviAdres(adres);

    if (opraven === null) {
      setLosh(true);
      poleRef.current?.focus({ preventScroll: true });
    } else {
      onSave(opraven);
    }
  }

  return (
    <form
      className="viz-redaktor__nov-adres"
      noValidate
      onSubmit={zapazi}
      onKeyDown={(event) => {
        // Само прозорчето: Esc не бива да затвори и целия екран под него.
        if (event.key === 'Escape') {
          event.stopPropagation();
          onCancel();
        }
      }}
    >
      <input
        ref={poleRef}
        className="forma__vhod"
        type="text"
        aria-label="Адрес"
        value={adres}
        aria-invalid={losh || undefined}
        aria-describedby={losh ? `${id}-greshka` : undefined}
        onChange={(event) => {
          setAdres(event.target.value);
          setLosh(false);
        }}
      />
      <button type="submit" className="forma__but forma__but--glaven">
        Запази
      </button>
      <button type="button" className="forma__but" onClick={onCancel}>
        Отказ
      </button>

      {losh && (
        <p className="forma__greshka" id={`${id}-greshka`} role="alert">
          {LOSH_ADRES}
        </p>
      )}
    </form>
  );
}
