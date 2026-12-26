import { useState } from 'react';

import { razchetiStranica } from '../izgledNaTablica';
import './Stranicirane.css';

interface StraniciraneProps {
  /** Колко е намерено, вече с думата: „300 продукта“. */
  label: string;
  page: number;
  pages: number;
  onPageChange: (page: number) => void;
}

/**
 * Страниците над таблицата (Р174): стрелки и число, което се пише. До
 * седмата страница се стига наведнъж, без шест клика.
 */
export function Stranicirane({ label, page, pages, onPageChange }: StraniciraneProps) {
  const [tekst, setTekst] = useState(String(page));
  const [predishna, setPredishna] = useState(page);

  // Страницата се сменя и отдругаде: от бутоните долу, от филтър, от „Назад“.
  if (page !== predishna) {
    setPredishna(page);
    setTekst(String(page));
  }

  function otvori() {
    const nomer = razchetiStranica(tekst, pages);

    setTekst(String(nomer ?? page));

    if (nomer !== null && nomer !== page) {
      onPageChange(nomer);
    }
  }

  return (
    <div className="stran">
      <span className="stran__broy">{label}</span>

      <button
        type="button"
        className="stran__strelka"
        aria-label="Предишна страница"
        disabled={page <= 1}
        onClick={() => onPageChange(page - 1)}
      >
        <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
          <path d="M15 6l-6 6 6 6" />
        </svg>
      </button>

      <form
        className="stran__forma"
        onSubmit={(event) => {
          event.preventDefault();
          otvori();
        }}
      >
        {/* Текст, не `type="number"`: числовото поле връща празно при „12а“ и
            сменя стойността при превъртане с колелцето. */}
        <input
          className="stran__pole"
          type="text"
          inputMode="numeric"
          autoComplete="off"
          aria-label={`Страница, от 1 до ${pages}`}
          value={tekst}
          onChange={(event) => setTekst(event.target.value)}
          onBlur={() => setTekst(String(page))}
        />
        <span>от {pages}</span>
      </form>

      <button
        type="button"
        className="stran__strelka"
        aria-label="Следваща страница"
        disabled={page >= pages}
        onClick={() => onPageChange(page + 1)}
      >
        <svg aria-hidden="true" width="16" height="16" viewBox="0 0 24 24" fill="none"
          stroke="currentColor" strokeWidth={2} strokeLinecap="round" strokeLinejoin="round">
          <path d="M9 6l6 6-6 6" />
        </svg>
      </button>
    </div>
  );
}
