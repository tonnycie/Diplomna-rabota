import { useState } from 'react';
import { useMutation } from '@tanstack/react-query';

import {
  broyPorachki,
  IMENA_NA_SASTOYANIYA,
  masovoOtKoshcheto,
  masovoSastoyanie,
  masovoVKoshcheto,
  SASTOYANIYA,
} from '../api/porachki';
import type { BulkOrderResult, OrderRow } from '../api/porachki';
import { Vapros } from '../components/Vapros';
import { ProduktiMenyu } from './ProduktiMenyu';

/** Празно е надписът на менюто: нищо не е избрано. */
export type PorachkiBulkAction = '' | 'koshche' | 'status' | 'varni';

/**
 * Трите цели на „Промяна на статуса“ (решение 3). „Изпратена“ я НЯМА:
 * тя иска товарителница на всяка поръчка (Р128). „Върната“ също: рядка е
 * и иска причина към конкретната поръчка.
 */
const MASOVI_CELI = [SASTOYANIYA.prieta, SASTOYANIYA.dostavena, SASTOYANIYA.otkazana];

/** Отчетът на масовото действие: частичният успех е изречение, не грешка. */
export function opishiMasovoto(rezultat: BulkOrderResult): string {
  const nachalo = `Готово: ${rezultat.succeeded.length}.`;

  if (rezultat.skipped.length === 0) {
    return nachalo;
  }

  const redove = rezultat.skipped
    .map((red) => `№ ${red.number} — ${red.reason}`)
    .join(' ');

  return `${nachalo} Пропуснати: ${rezultat.skipped.length} — ${redove}`;
}

interface PorachkiMasovoProps {
  /** В таба „Кошче“ менюто предлага САМО връщане. */
  vKoshcheto: boolean;
  action: PorachkiBulkAction;
  onActionChange: (action: PorachkiBulkAction) => void;

  /** Целта на „Промяна на статуса“ — държи я екранът, за да я чисти със списъка. */
  target: string;
  onTargetChange: (target: string) => void;

  /** Избраните РЕДОВЕ, не само ид-та: въпросът за кошчето гледа статусите им. */
  selected: OrderRow[];
  onDone: (rezultat: BulkOrderResult) => void;
  onError: (greshka: unknown) => void;
}

/** Лентата с масови действия над таблицата с поръчки (решение 3). */
export function PorachkiMasovo({
  vKoshcheto,
  action,
  onActionChange,
  target,
  onTargetChange,
  selected,
  onDone,
  onError,
}: PorachkiMasovoProps) {
  const [pita, setPita] = useState(false);

  const ids = selected.map((red) => red.id);

  const zayavka = useMutation({
    mutationFn: ({ kakvo, note }: { kakvo: PorachkiBulkAction; note?: string }) => {
      if (kakvo === 'koshche') {
        return masovoVKoshcheto(ids);
      }

      if (kakvo === 'varni') {
        return masovoOtKoshcheto(ids);
      }

      return masovoSastoyanie(ids, target, note ?? null);
    },
    onSuccess: (rezultat) => {
      setPita(false);
      onDone(rezultat);
    },
    onError: (greshka) => {
      setPita(false);
      onError(greshka);
    },
  });

  // Изборът може да изчезне под отворения диалог: новите редове са дошли и
  // старите не са на екрана. Въпрос за нула поръчки няма смисъл.
  if (pita && selected.length === 0) {
    setPita(false);
  }

  /**
   * Неприключила поръчка (Нова/Приета/Изпратена) в избора: кошчето само я
   * скрива, а стоката остава запазена — панелът пита първо (решение 2).
   */
  const imaNepriklyuchili = selected.some(
    (red) =>
      red.status === SASTOYANIYA.nova
      || red.status === SASTOYANIYA.prieta
      || red.status === SASTOYANIYA.izpratena,
  );

  function prilozhi() {
    if (ids.length === 0) {
      return;
    }

    if (action === 'koshche') {
      if (imaNepriklyuchili) {
        setPita(true);
      } else {
        zayavka.mutate({ kakvo: 'koshche' });
      }

      return;
    }

    if (action === 'varni') {
      zayavka.mutate({ kakvo: 'varni' });

      return;
    }

    if (action !== 'status' || !target) {
      return;
    }

    // Масовият отказ иска ЕДНА причина за всички (решение 3): тя влиза във
    // всяко писмо и всеки ред от историята.
    if (target === SASTOYANIYA.otkazana) {
      const prichina = window.prompt(
        'Защо се отказват поръчките? Една причина за всички — влиза в писмата до клиентите.',
      );

      if (prichina === null || prichina.trim() === '') {
        return;
      }

      zayavka.mutate({ kakvo: 'status', note: prichina.trim() });

      return;
    }

    zayavka.mutate({ kakvo: 'status' });
  }

  const gotovo =
    ids.length > 0
    && action !== ''
    && (action !== 'status' || target !== '')
    && !zayavka.isPending;

  return (
    <>
      <ProduktiMenyu
        label="Масови действия"
        value={action}
        onChange={(stoynost) => {
          onActionChange(stoynost as PorachkiBulkAction);

          // Целта е на „Промяна на статуса“: друго действие я прави лъжа.
          if (stoynost !== 'status') {
            onTargetChange('');
          }
        }}
        options={
          vKoshcheto
            ? [{ value: 'varni', label: 'Връщане от кошчето' }]
            : [
                { value: 'koshche', label: 'Преместване в кошчето' },
                { value: 'status', label: 'Промяна на статуса' },
              ]
        }
        wide
      />

      {action === 'status' && (
        <ProduktiMenyu
          label="Ново състояние"
          value={target}
          onChange={onTargetChange}
          options={MASOVI_CELI.map((kod) => ({
            value: kod,
            label: IMENA_NA_SASTOYANIYA[kod] ?? kod,
          }))}
        />
      )}

      <button
        type="button"
        className="tabl__butone"
        disabled={!gotovo}
        onClick={prilozhi}
      >
        Прилагане
      </button>

      {pita && (
        <Vapros
          title={`Преместване на ${broyPorachki(selected.length)} в кошчето`}
          text="Сред избраните има неприключили. Стоката остава запазена — ако поръчката няма да се изпълнява, първо я откажи. Кошчето само я скрива."
          confirmLabel="Премести"
          busy={zayavka.isPending}
          onConfirm={() => zayavka.mutate({ kakvo: 'koshche' })}
          onClose={() => setPita(false)}
        />
      )}
    </>
  );
}
