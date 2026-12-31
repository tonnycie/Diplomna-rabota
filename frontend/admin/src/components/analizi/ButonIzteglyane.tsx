import { forwardRef } from 'react';

import '../templates/FormPage.css';
import './Analizi.css';

/** Числата в „Анализи“ — като `Intl.NumberFormat('bg-BG')` на сървъра (`ReportText.Chislo`). */
export const chisloBg = new Intl.NumberFormat('bg-BG');

/** „1 продукт“ / „8 продукта“ — броят с правилното единствено число. */
export function broyS(broy: number, edno: string, mnogo: string): string {
  return `${chisloBg.format(broy)} ${broy === 1 ? edno : mnogo}`;
}

/**
 * Бутонът „Изтегляне“ на реда над таблицата — един за всички справки. Отваря
 * прозореца на две стъпки; фокусът се връща на него при затваряне, затова
 * приема `ref`.
 */
export const ButonIzteglyane = forwardRef<HTMLButtonElement, { disabled: boolean; onClick: () => void }>(
  function ButonIzteglyane({ disabled, onClick }, ref) {
    return (
      <button
        ref={ref}
        type="button"
        className="forma__but anl-izteglyane"
        aria-haspopup="dialog"
        disabled={disabled}
        onClick={onClick}
      >
        <svg aria-hidden="true" width="18" height="18" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth={1.8} strokeLinecap="round" strokeLinejoin="round">
          <path d="M12 4v11" />
          <path d="M7 10l5 5 5-5" />
          <path d="M5 20h14" />
        </svg>
        Изтегляне
      </button>
    );
  },
);
