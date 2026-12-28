import { useEffect, useRef, useState } from 'react';

interface Vartene360Props {
  /** Адресите на кадрите, по реда на въртене. */
  kadri: string[];
  /** Името на продукта, за алтернативния текст на кадъра. */
  ime: string;
  onZatvori: () => void;
}

/** На колко пиксела влачене се сменя кадър. */
const PIKSELI_NA_KADAR = 12;

/**
 * Най-простият визуализатор на 360° изглед: показва кадрите и при влачене с
 * мишка или плъзгане с пръст сменя кадъра напред-назад. Нарочно без
 * библиотеки, без зуум и без претенции за дизайн — функционален скелет,
 * който доказва веригата от край до край; дизайнът е отделна задача.
 */
export function Vartene360({ kadri, ime, onZatvori }: Vartene360Props) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [kadar, setKadar] = useState(0);

  /** Началото на влаченето: откъде е тръгнал показалецът и кой кадър е бил. */
  const vlachene = useRef<{ otX: number; otKadar: number } | null>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (node && !node.open) {
      node.showModal();
    }
  }, []);

  const broy = kadri.length;

  function pokazhi(nachalo: number, deltaX: number) {
    // Простото правило от заданието: index = f(deltaX). Знакът е така, че
    // влачене надясно върти напред; модулът пази индекса в кръга.
    const stapki = Math.round(deltaX / PIKSELI_NA_KADAR);

    setKadar((((nachalo + stapki) % broy) + broy) % broy);
  }

  return (
    <dialog
      ref={dialogRef}
      className="vartene"
      aria-label={`360° изглед на ${ime}`}
      onCancel={onZatvori}
      onClose={onZatvori}
    >
      <div className="vartene__glava">
        <p className="vartene__podskazka">Влачи настрани, за да завъртиш</p>

        <button
          type="button"
          className="vartene__zatvori"
          aria-label="Затваряне"
          onClick={onZatvori}
        >
          ×
        </button>
      </div>

      <div
        className="vartene__scena"
        onPointerDown={(event) => {
          vlachene.current = { otX: event.clientX, otKadar: kadar };
          event.currentTarget.setPointerCapture(event.pointerId);
        }}
        onPointerMove={(event) => {
          if (vlachene.current !== null) {
            pokazhi(vlachene.current.otKadar, event.clientX - vlachene.current.otX);
          }
        }}
        onPointerUp={() => {
          vlachene.current = null;
        }}
        onPointerCancel={() => {
          vlachene.current = null;
        }}
      >
        {/* Всички кадри са в документа, а се вижда само текущият: така
            браузърът ги е смъкнал, преди влаченето да стигне до тях, и
            въртенето не мига. */}
        {kadri.map((adres, nomer) => (
          <img
            key={adres}
            src={adres}
            alt={nomer === kadar ? `360° изглед на ${ime}, кадър ${nomer + 1} от ${broy}` : ''}
            className={nomer === kadar ? 'vartene__kadar' : 'vartene__kadar vartene__kadar--skrit'}
            draggable={false}
          />
        ))}
      </div>

      <p className="vartene__broyach" aria-hidden="true">
        {kadar + 1} / {broy}
      </p>
    </dialog>
  );
}
