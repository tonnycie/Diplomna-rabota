import { useEffect, type ReactNode } from 'react';

import type { Adres } from '../adres';
import { useVhodat } from './Vhodat';

/**
 * Пазената зона: `/profil/*` иска вход (Етап 9, критерий 12).
 *
 * Три неща, които лесно се объркват:
 *
 * 1. **Чака се, докато състоянието е „зарежда“.** Излезлият и „още не знам“ са
 *    различни: при всяко презареждане токенът се взема от бисквитката, и
 *    пренасочване преди това изхвърля влязъл посетител.
 * 2. **Пренасочва се със `replace`.** Иначе бутонът „Назад“ връща на
 *    `/profil`, зоната пренасочва пак и посетителят е в капан.
 * 3. **Исканият адрес се носи в `?nakade=`**, за да се върне човекът там,
 *    където е отивал. Относителен адрес, проверен при четенето: `?nakade=`
 *    с чужд домейн е отворено пренасочване.
 */
export function PazenaZona({ adres, children }: { adres: Adres; children: ReactNode }) {
  const { sastoyanie } = useVhodat();

  useEffect(() => {
    if (sastoyanie !== 'izlyazal') {
      return;
    }

    const nakade = encodeURIComponent(adres.path + adres.search);

    adres.idi(`/vhod?nakade=${nakade}`, true);
  }, [sastoyanie, adres]);

  if (sastoyanie === 'zarezhda') {
    return (
      <main className="wrap" id="sadarzhanie">
        <p className="profil-chaka" role="status">
          Зареждане…
        </p>
      </main>
    );
  }

  if (sastoyanie === 'izlyazal') {
    // Пренасочването вече е насрочено от ефекта; дотогава не се рисува нищо,
    // защото съдържанието е лично.
    return null;
  }

  return <>{children}</>;
}

/**
 * Накъде да се върне посетителят след вход. Приема САМО адрес в този сайт:
 * `?nakade=https://chuzhd.example` е отворено пренасочване, с което чужда
 * страница се представя за наша след успешен вход.
 */
export function nakadeSledVhod(search: string): string {
  const poiskan = new URLSearchParams(search).get('nakade');

  if (poiskan === null || poiskan === '') {
    return '/profil';
  }

  // Една наклонена черта, последвана от нещо, което не е наклонена черта или
  // обратна: `//chuzhd.example` и `/\chuzhd.example` са адреси към ЧУЖД хост.
  const bezopasen = /^\/(?![/\\])/.test(poiskan);

  return bezopasen ? poiskan : '/profil';
}
