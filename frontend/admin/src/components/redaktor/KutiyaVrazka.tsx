import { useEffect, useId, useRef, useState } from 'react';
import type { FormEvent } from 'react';

import { LOSH_ADRES, opraviAdres } from './html';

interface KutiyaVrazkaProps {
  /** Адресът на връзката под курсора; без него се прави нова. */
  address: string | null;
  /** Няма избран текст, затова се пита и за него. */
  askText: boolean;
  onSave: (address: string, text: string) => void;
  onRemove: () => void;
  onClose: () => void;
}

export function KutiyaVrazka({ address, askText, onSave, onRemove, onClose }: KutiyaVrazkaProps) {
  const id = useId();
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [adres, setAdres] = useState(address ?? '');
  const [tekst, setTekst] = useState('');
  const [losh, setLosh] = useState(false);

  // <dialog> дава капан за фокуса и затваряне с Esc наготово.
  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  function zapazi(event: FormEvent) {
    event.preventDefault();

    const opraven = opraviAdres(adres);

    if (opraven === null) {
      setLosh(true);
    } else {
      onSave(opraven, tekst.trim() || adres.trim());
    }
  }

  return (
    <dialog
      ref={dialogRef}
      className="forma__dialog viz-redaktor__dialog"
      aria-label="Връзка"
      onClose={onClose}
    >
      <h2>Връзка</h2>

      <form className="viz-redaktor__forma" onSubmit={zapazi} noValidate>
        <label className="forma__etiket" htmlFor={`${id}-adres`}>
          Адрес
        </label>
        <input
          id={`${id}-adres`}
          className="forma__vhod"
          type="text"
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
            {LOSH_ADRES}
          </p>
        )}

        {askText && (
          <>
            <label className="forma__etiket" htmlFor={`${id}-tekst`}>
              Текст
            </label>
            <input
              id={`${id}-tekst`}
              className="forma__vhod"
              type="text"
              value={tekst}
              onChange={(event) => setTekst(event.target.value)}
            />
          </>
        )}

        <div className="forma__dialog-butoni">
          <button type="submit" className="forma__but forma__but--glaven">
            Запази
          </button>
          {address !== null && (
            <button type="button" className="forma__but" onClick={onRemove}>
              Премахни връзката
            </button>
          )}
          <button type="button" className="forma__but" onClick={() => dialogRef.current?.close()}>
            Отказ
          </button>
        </div>
      </form>
    </dialog>
  );
}
