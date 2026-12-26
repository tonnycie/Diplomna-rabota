import { useMutation, useQueryClient } from '@tanstack/react-query';

import { premestiVKoshcheto } from '../api/produkti';
import type { ProductTrashResult } from '../api/produkti';
import { obnoviProduktite } from './useVrashtane';

interface UseMesteneOptions {
  onSuccess: (rezultat: ProductTrashResult) => void;
  onError: (greshka: unknown) => void;
}

/** Преместването на избраните в кошчето, с една заявка за всички (Р174). */
export function useMestene({ onSuccess, onError }: UseMesteneOptions) {
  const kesh = useQueryClient();

  return useMutation({
    mutationFn: (ids: string[]) => premestiVKoshcheto(ids),
    onSuccess,
    onError,
    onSettled: (_rezultat, _greshka, ids) => obnoviProduktite(kesh, ids),
  });
}
