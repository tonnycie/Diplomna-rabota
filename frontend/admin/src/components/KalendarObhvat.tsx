import { useLayoutEffect, useRef, useState } from 'react';

import { mesecNaDen, podrediKraishtata, pokazhiDen } from '../kalendarDni';
import type { Mesec } from '../kalendarDni';
import { MesechnaReshetka } from './MesechnaReshetka';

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

  // `useLayoutEffect`: диалогът трябва да е отворен, преди решетката (дете)
  // да премести фокуса на деня в своя `useEffect`. Обикновен ефект на
  // родителя тръгва СЛЕД ефектите на децата, а фокус в затворен диалог се губи.
  useLayoutEffect(() => {
    dialogRef.current?.showModal();
  }, []);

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

  return (
    <dialog ref={dialogRef} className="kal" aria-label="Избор на период" onClose={onClose}>
      {/* Решетката е обща с „Анализи“ (задача „Анализи“, Етап 4). Тук:
          годините от 2026 до следващата, стрелките без граница, без забранени
          дни — както беше досега. */}
      <MesechnaReshetka
        mesec={mesec}
        onMesec={setMesec}
        nachalo={nachalo}
        kray={kray}
        onIzberi={izberi}
        parvaGodina={PARVATA_GODINA}
        poslednaGodina={new Date().getFullYear() + 1}
        nachalenFokus={ot || dnes()}
      />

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
