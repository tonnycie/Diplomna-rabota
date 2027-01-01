import { useState } from 'react';

import { razchetiStranica } from '../izgledNaTablica';
import './PoleZaStranica.css';

interface PoleZaStranicaProps {
  page: number;
  pages: number;
  onPageChange: (page: number) => void;
}

/**
 * Полето за номер на страница с „от N“ (Р174): числото се пише и Enter отваря
 * страницата. Общо за страниците над таблицата (`Stranicirane`) и за долната
 * лента в „Анализи“ (Р278). Буква или празно връщат текущата; число след
 * последната отваря последната.
 */
export function PoleZaStranica({ page, pages, onPageChange }: PoleZaStranicaProps) {
  const [tekst, setTekst] = useState(String(page));
  const [predishna, setPredishna] = useState(page);

  // Страницата се сменя и отдругаде: от бутоните, от филтър, от „Назад“.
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
  );
}
