import { useEffect, useRef, useState } from 'react';

import { broyProdukti } from '../api/produkti';
import type { ProductTrashResult } from '../api/produkti';
import { Vapros } from '../components/Vapros';
import { useMestene } from '../hooks/useMestene';
import { ProduktiMenyu } from './ProduktiMenyu';

/** Празно е надписът на менюто: нищо не е избрано. */
export type BulkAction = '' | 'redaktirane' | 'koshche';

export const MASOVO_REDAKTIRANE = 'Масово редактиране';

interface ProduktiMasovoProps {
  action: BulkAction;
  onActionChange: (action: BulkAction) => void;
  /** Само избраните, които в момента са на екрана. */
  selected: string[];
  onMoved: (rezultat: ProductTrashResult) => void;
  onError: (greshka: unknown) => void;
}

/** Масовите действия над таблицата с продукти (Р174). */
export function ProduktiMasovo({
  action,
  onActionChange,
  selected,
  onMoved,
  onError,
}: ProduktiMasovoProps) {
  const [pita, setPita] = useState(false);
  const menyuRef = useRef<HTMLSelectElement>(null);

  const mestene = useMestene({
    onSuccess: (rezultat) => {
      setPita(false);
      onMoved(rezultat);
    },
    onError: (greshka) => {
      setPita(false);
      onError(greshka);
    },
  });

  // Изборът може да изчезне под отворения диалог: новите редове са пристигнали
  // и старите вече не са на екрана. Въпрос за нула продукта няма смисъл, а
  // останал отворен, той би изскочил сам при следващата отметка.
  if (pita && selected.length === 0) {
    setPita(false);
  }

  // След преместване „Прилагане“ е неактивно и не поема фокуса, който диалогът
  // връща. Без това човек с клавиатура започва от началото на страницата.
  useEffect(() => {
    if (!pita && mestene.isSuccess && document.activeElement === document.body) {
      menyuRef.current?.focus();
    }
  }, [pita, mestene.isSuccess]);

  return (
    <>
      <ProduktiMenyu
        ref={menyuRef}
        label="Масови действия"
        value={action}
        onChange={(value) => onActionChange(value as BulkAction)}
        options={[
          { value: 'redaktirane', label: MASOVO_REDAKTIRANE },
          { value: 'koshche', label: 'Преместване в кошчето' },
        ]}
        wide
      />

      <button
        type="button"
        className="tabl__butone"
        disabled={action !== 'koshche' || selected.length === 0 || mestene.isPending}
        onClick={() => setPita(true)}
      >
        Прилагане
      </button>

      {pita && (
        <Vapros
          title={`Преместване на ${broyProdukti(selected.length)} в кошчето`}
          text="Спират да се виждат в магазина. Можеш да ги върнеш от „Кошче“, като чернови."
          confirmLabel="Премести"
          busy={mestene.isPending}
          onConfirm={() => mestene.mutate(selected)}
          onClose={() => setPita(false)}
        />
      )}
    </>
  );
}

interface IzbraniProps {
  broy: number;
  onClear: () => void;
}

/**
 * Колко са избраните. Стои на реда със страниците, не до „Прилагане“: там би
 * изтикало менютата с филтри в мига на първата отметка.
 */
export function Izbrani({ broy, onClear }: IzbraniProps) {
  return (
    <>
      <span className="prod-izbrani" role="status">
        {broy > 0 && `Избрани: ${broy}`}
      </span>

      {broy > 0 && (
        <>
          <span aria-hidden="true">·</span>
          <button type="button" className="prod-tih-but" onClick={onClear}>
            Откажи избора
          </button>
        </>
      )}
    </>
  );
}
