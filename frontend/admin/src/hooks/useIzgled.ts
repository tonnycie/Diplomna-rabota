import { useState } from 'react';

import { prochetiIzgled } from '../izgledNaTablica';
import type { TableView } from '../izgledNaTablica';

/**
 * Изгледът на един екран, запомнен в браузъра отделно за всеки служител
 * (Р172). В `localStorage` влиза само той: токенът остава в паметта.
 *
 * Хранилището може да е изключено или пълно. Тогава изборът важи до
 * презареждането, а екранът работи: загубена настройка не е причина за грешка.
 */
export function useIzgled(
  ekran: string,
  potrebitel: string | undefined,
  podrazbiran: TableView,
): [TableView, (nov: TableView) => void] {
  const klyuch = `pero.izgled.${ekran}.${potrebitel}`;

  const [izgled, setIzgled] = useState(() => {
    try {
      return prochetiIzgled(
        potrebitel ? window.localStorage.getItem(klyuch) : null,
        podrazbiran,
      );
    } catch {
      return podrazbiran;
    }
  });

  function zapomni(nov: TableView) {
    setIzgled(nov);

    if (!potrebitel) {
      return;
    }

    try {
      window.localStorage.setItem(klyuch, JSON.stringify(nov));
    } catch {
      // Виж горе: изборът остава само в паметта.
    }
  }

  return [izgled, zapomni];
}
