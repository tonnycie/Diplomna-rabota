import { useId, useState } from 'react';

import '@shared/styles/tekst-html.css';
import './TekstSPoveche.css';

interface TekstSPovecheProps {
  html: string;
  /** Текстът след „Прочети повече“; `null`, когато няма какво да се крие. */
  more: string | null;
}

/**
 * Описание с „Прочети повече“ (Р197). Скритото е в страницата с `hidden`, а не
 * се добавя при клик: търсенето на браузъра и роботите го намират.
 *
 * HTML-ът е минал през белия списък на сървъра (Р46, Р196), който преписва
 * наново вместо да маха, затова се вмъква направо.
 */
export function TekstSPoveche({ html, more }: TekstSPovecheProps) {
  const [otvoren, setOtvoren] = useState(false);
  const id = useId();

  return (
    <div className="tekst-poveche">
      <div className="tekst-html" dangerouslySetInnerHTML={{ __html: html }} />

      {more !== null && (
        <>
          <div
            id={id}
            className="tekst-html"
            hidden={!otvoren}
            dangerouslySetInnerHTML={{ __html: more }}
          />

          <button
            type="button"
            className="tekst-poveche__but"
            aria-expanded={otvoren}
            aria-controls={id}
            onClick={() => setOtvoren(!otvoren)}
          >
            {otvoren ? 'Покажи по-малко' : 'Прочети повече'}
          </button>
        </>
      )}
    </div>
  );
}
