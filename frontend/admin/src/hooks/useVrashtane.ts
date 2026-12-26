import { useMutation, useQueryClient } from '@tanstack/react-query';
import type { QueryClient } from '@tanstack/react-query';

import { varniOtKoshcheto } from '../api/produkti';
import type { ProductDetail } from '../api/produkti';

interface UseVrashtaneOptions {
  onSuccess: (produkt: ProductDetail) => void;
  onError: (greshka: unknown) => void;
}

/**
 * Обновява всичко, което показва тези продукти, след път до кошчето или
 * обратно и след запис от формата. Местата са четири, а `staleTime` е 30
 * секунди и забравено място би показвало старото.
 */
export function obnoviProduktite(kesh: QueryClient, ids: string[]) {
  return Promise.all(
    [
      ['produkti'],
      ...ids.map((id) => ['produkt', id]),
      ['sklad'],
      ['produkti-za-savmestimost'],
    ].map((queryKey) => kesh.invalidateQueries({ queryKey })),
  );
}

/** Връщането от кошчето (Р173). Едно за таблицата и за формата. */
export function useVrashtane({ onSuccess, onError }: UseVrashtaneOptions) {
  const kesh = useQueryClient();

  return useMutation({
    mutationFn: (id: string) => varniOtKoshcheto(id),
    onSuccess,
    onError,

    // И при отказ: „не е в кошчето“ значи, че колега вече го е върнал и редът
    // на екрана е стар.
    onSettled: (_rezultat, _greshka, id) => obnoviProduktite(kesh, [id]),
  });
}
