import { useMutation, useQueryClient } from '@tanstack/react-query';

import { iztriyProdukt } from '../api/produkti';
import type { ProductDeleteResult } from '../api/produkti';
import { obnoviProduktite } from './useVrashtane';

interface UseIztrivaneOptions {
  onSuccess: (rezultat: ProductDeleteResult) => void;
  onError: (greshka: unknown) => void;
}

/** Окончателното изтриване от кошчето (Р178). */
export function useIztrivane({ onSuccess, onError }: UseIztrivaneOptions) {
  const kesh = useQueryClient();

  return useMutation({
    mutationFn: (id: string) => iztriyProdukt(id),
    onSuccess: (rezultat, id) => {
      // Маха се, не се презарежда: отговорът вече е само 404.
      if (rezultat.deleted) {
        kesh.removeQueries({ queryKey: ['produkt', id] });
      }

      onSuccess(rezultat);
    },
    onError,

    // И при отказ: „не е в кошчето“ значи, че редът на екрана е стар.
    onSettled: (rezultat, _greshka, id) => obnoviProduktite(kesh, rezultat?.deleted ? [] : [id]),
  });
}
