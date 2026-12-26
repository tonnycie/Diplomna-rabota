import { useEffect, useRef } from 'react';

// Диалогът е `taks-forma__dialog`, бутоните в него са `forma__but`: общите за
// панела, а екранът с таблица сам не внася листовете им.
import './templates/FormPage.css';
import '../pages/TaksonomiyaForma.css';
import './Vapros.css';

interface VaprosProps {
  title: string;
  text: string;
  confirmLabel: string;
  busy: boolean;
  onConfirm: () => void;
  onClose: () => void;
}

/** Въпрос преди действие, което не бива да стане с едно натискане. */
export function Vapros({ title, text, confirmLabel, busy, onConfirm, onClose }: VaprosProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  return (
    <dialog
      ref={dialogRef}
      className="taks-forma__dialog vapros"
      aria-label={title}
      onClose={onClose}
    >
      <h2>{title}</h2>

      <p className="forma__opisanie">{text}</p>

      <div className="taks-forma__dialog-butoni">
        <button
          type="button"
          className="forma__but forma__but--tih"
          onClick={() => dialogRef.current?.close()}
        >
          Откажи
        </button>

        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={busy}
          onClick={onConfirm}
        >
          {confirmLabel}
        </button>
      </div>
    </dialog>
  );
}
