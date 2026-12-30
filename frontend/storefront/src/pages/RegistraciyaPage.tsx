import { useEffect } from 'react';

import type { Adres } from '../adres';

/**
 * Регистрацията живее на /vhod, в дясната част (решение 11). Старият адрес
 * се пази като пренасочване — връзки към него има в писма и в чекмеджето —
 * и носи `?nakade=` със себе си. `replace`, за да не хваща „Назад“ в капан.
 */
export function RegistraciyaPage({ adres }: { adres: Adres }) {
  useEffect(() => {
    adres.idi(`/vhod${adres.search}`, true);
  }, [adres]);

  return null;
}
