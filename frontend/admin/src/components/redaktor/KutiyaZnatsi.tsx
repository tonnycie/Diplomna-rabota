import { useEffect, useRef } from 'react';

const ZNATSI = [
  ...'„“”‚‘’«»–—…•·°±×÷≈≠≤≥¼½¾¹²³‰№§©®™€£$¥Øøµ†‡←→↑↓✓✗★☆♥♦',
];

interface KutiyaZnatsiProps {
  onPick: (character: string) => void;
  onClose: () => void;
}

export function KutiyaZnatsi({ onPick, onClose }: KutiyaZnatsiProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  // <dialog> дава капан за фокуса и затваряне с Esc наготово.
  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  return (
    <dialog
      ref={dialogRef}
      className="forma__dialog viz-redaktor__dialog"
      aria-label="Специален знак"
      onClose={onClose}
    >
      <h2>Специален знак</h2>

      <div className="viz-redaktor__znatsi">
        {ZNATSI.map((znak) => (
          <button key={znak} type="button" onClick={() => onPick(znak)}>
            {znak}
          </button>
        ))}
      </div>

      <div className="forma__dialog-butoni">
        <button type="button" className="forma__but" onClick={() => dialogRef.current?.close()}>
          Затвори
        </button>
      </div>
    </dialog>
  );
}
