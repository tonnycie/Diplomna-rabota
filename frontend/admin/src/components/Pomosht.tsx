import { useEffect, useId, useState } from 'react';

import './Pomosht.css';

interface PomoshtProps {
  /** Името на полето, за което е помощта. */
  label: string;
  text: string;
}

/**
 * Въпросителната до поле (И4). Текстът излиза при посочване и при фокус от
 * клавиатурата и се скрива с Esc, без да мести фокуса.
 *
 * Отварянето е със състояние, не с `:hover` в CSS: правило в CSS не може да бъде
 * затворено с клавиш, докато мишката стои отгоре.
 */
export function Pomosht({ label, text }: PomoshtProps) {
  const [otvorena, setOtvorena] = useState(false);
  const id = useId();

  // На целия документ: при посочване с мишка фокусът е другаде и бутонът не чува
  // клавиша.
  useEffect(() => {
    if (!otvorena) {
      return;
    }

    function skriy(event: KeyboardEvent) {
      if (event.key === 'Escape') {
        setOtvorena(false);
      }
    }

    document.addEventListener('keydown', skriy);

    return () => document.removeEventListener('keydown', skriy);
  }, [otvorena]);

  return (
    <span
      className={otvorena ? 'pomosht pomosht--otvorena' : 'pomosht'}
      onMouseEnter={() => setOtvorena(true)}
      onMouseLeave={() => setOtvorena(false)}
    >
      <button
        type="button"
        className="pomosht__but"
        aria-label={`Помощ за „${label}“`}
        aria-describedby={id}
        onFocus={(event) => {
          // Кликът също дава фокус, но при него текстът вече е отворен от мишката.
          if (event.currentTarget.matches(':focus-visible')) {
            setOtvorena(true);
          }
        }}
        onBlur={() => setOtvorena(false)}
      >
        ?
      </button>
      <span role="tooltip" className="pomosht__tekst" id={id}>
        {text}
      </span>
    </span>
  );
}
