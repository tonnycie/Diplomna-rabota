import { useEffect, useState } from 'react';

import { useOtlozheno } from '../../hooks/useOtlozheno';

import '../templates/FormPage.css';

/**
 * Полето за търсене в лентата над таблицата на „Категории“ и „Кодове за
 * отстъпка“ (задача „Анализи → четири справки“, 6.3, 6.4). Пише се свободно,
 * а адресът се сменя, след като писането спре (`useOtlozheno`) — иначе всяка
 * буква е заявка и стъпка в историята.
 *
 * Дойде ли друга дума отвън („Назад“, „Изчисти търсенето“), полето я взима.
 */
export function TarseneVLentata({
  stoynost,
  placeholder,
  onTarsi,
}: {
  /** Думата от адреса. */
  stoynost: string;
  placeholder: string;
  onTarsi: (duma: string) => void;
}) {
  const [tekst, setTekst] = useState(stoynost);
  const [otAdresa, setOtAdresa] = useState(stoynost);
  const otlozhen = useOtlozheno(tekst.trim());

  if (otAdresa !== stoynost) {
    setOtAdresa(stoynost);
    setTekst(stoynost);
  }

  useEffect(() => {
    if (otlozhen !== stoynost) {
      onTarsi(otlozhen);
    }
    // Само изчаканата дума пуска търсене; смяната отвън вече е в полето.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [otlozhen]);

  return (
    <input
      className="forma__vhod anl-tarsene"
      type="text"
      inputMode="search"
      autoComplete="off"
      spellCheck={false}
      maxLength={100}
      value={tekst}
      placeholder={placeholder}
      aria-label={placeholder.replace('…', '')}
      onChange={(sabitie) => setTekst(sabitie.target.value)}
    />
  );
}
