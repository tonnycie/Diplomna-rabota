import { useEffect, useId, useRef, useState } from 'react';

import { SadarzhanieNaIzgleda } from '../NastroykiNaIzgleda';

import '../templates/FormPage.css';
import './Analizi.css';

/**
 * Трите точки над таблицата в „Анализи“: видимите колони и „Редове на
 * страница“ — съдържанието е общо с „Настройки на изгледа“.
 */
export function MenyuTriTochki(props: {
  columns: readonly { key: string; header: string }[];
  view: Parameters<typeof SadarzhanieNaIzgleda>[0]['view'];
  onColumnToggle: (key: string, visible: boolean) => void;
  onPageSizeChange: (pageSize: number) => void;
}) {
  const [otvoreno, setOtvoreno] = useState(false);
  const obvivkaRef = useRef<HTMLDivElement>(null);
  const butonRef = useRef<HTMLButtonElement>(null);
  const id = useId();

  useEffect(() => {
    if (!otvoreno) {
      return undefined;
    }

    function priNatiskane(sabitie: PointerEvent) {
      if (!obvivkaRef.current?.contains(sabitie.target as Node)) {
        setOtvoreno(false);
      }
    }

    document.addEventListener('pointerdown', priNatiskane);

    return () => document.removeEventListener('pointerdown', priNatiskane);
  }, [otvoreno]);

  return (
    <div
      className="anl-tochki"
      ref={obvivkaRef}
      onKeyDown={(sabitie) => {
        if (sabitie.key === 'Escape' && otvoreno) {
          setOtvoreno(false);
          butonRef.current?.focus();
        }
      }}
    >
      <button
        ref={butonRef}
        type="button"
        className="anl-tochki__but"
        aria-label="Колони и редове на страница"
        aria-expanded={otvoreno}
        aria-controls={id}
        onClick={() => setOtvoreno((bilo) => !bilo)}
      >
        <svg aria-hidden="true" width="20" height="20" viewBox="0 0 24 24" fill="currentColor">
          <circle cx="12" cy="5" r="2" />
          <circle cx="12" cy="12" r="2" />
          <circle cx="12" cy="19" r="2" />
        </svg>
      </button>

      {otvoreno && (
        <div className="anl-tochki__panel izgled__panel" id={id}>
          <SadarzhanieNaIzgleda {...props} pageSizeLabel="Редове на страница" />
        </div>
      )}
    </div>
  );
}
