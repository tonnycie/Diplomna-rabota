import { useEffect, useReducer } from 'react';

const SEKUNDA = 1000;

/**
 * Часът на сървъра в ms, обновяван всяка секунда (Р202). `clockOffset` е от
 * `otmestvane` в `@shared/ostavashto`.
 *
 * Компонентът, който го ползва, се прерисува всяка секунда: дръж го малък.
 */
export function useSega(clockOffset: number): number {
  const [, prerisuvay] = useReducer((broy: number) => broy + 1, 0);

  useEffect(() => {
    let taymer: ReturnType<typeof setTimeout>;

    // До следващата цяла секунда на сървъра, а не през 1000 ms: промоцията
    // започва и свършва точно на секунда, а интервал, тръгнал по средата, би я
    // показал със закъснение.
    function izchakay() {
      const doSekundata = SEKUNDA - ((Date.now() + clockOffset) % SEKUNDA);

      taymer = setTimeout(() => {
        prerisuvay();
        izchakay();
      }, doSekundata);
    }

    izchakay();

    return () => clearTimeout(taymer);
  }, [clockOffset]);

  // Чете се при всяко рисуване, а не от състоянието: след запис редът трябва да е
  // верен веднага, не след остатъка от секундата.
  return Date.now() + clockOffset;
}
