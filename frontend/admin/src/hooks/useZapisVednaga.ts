import { useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';

interface UseZapisVednagaOptions<T> {
  queryKey: readonly unknown[];
  /** Чете се чак когато има кой да го гледа. */
  active: boolean;
  read: () => Promise<T>;
  /** Връща записаното. */
  write: (novo: T) => Promise<T>;
}

/**
 * Списък, който се записва при всяка промяна, без „Обновяване“ (Р212).
 *
 * Промяната се вижда веднага. Докато една заявка пътува, втора не тръгва: помни се само
 * последното желано и то се праща след нея. Така двойният клик не праща нищо два пъти, а
 * бързо добавен втори продукт не се губи.
 */
export function useZapisVednaga<T>({ queryKey, active, read, write }: UseZapisVednagaOptions<T>) {
  const kesh = useQueryClient();
  const patuva = useRef(false);
  const sledvashto = useRef<T | null>(null);
  const zapisano = useRef<T | undefined>(undefined);
  const [problem, setProblem] = useState<string | null>(null);

  const zapis = useMutation({
    mutationFn: async (novo: T) => {
      let otgovor = await write(novo);

      while (sledvashto.current !== null) {
        zapisano.current = otgovor;

        const oshte = sledvashto.current;

        sledvashto.current = null;
        otgovor = await write(oshte);
      }

      return otgovor;
    },

    // Без мрежа иначе заявката чака мълчаливо, а промяната на екрана изглежда записана.
    networkMode: 'always',
    onSuccess: (otgovor) => {
      kesh.setQueryData(queryKey, otgovor);
    },
    onError: (greshka) => {
      sledvashto.current = null;

      // Първо последното сигурно записано, после каквото има на сървъра: без мрежа
      // второто не идва, а незаписаното не бива да остава на екрана.
      kesh.setQueryData(queryKey, zapisano.current);
      setProblem(opishiGreshka(greshka, 'Продуктът го няма.'));
      void chetene.refetch();
    },
    onSettled: () => {
      patuva.current = false;
    },
  });

  const chetene = useQuery({
    queryKey,
    queryFn: read,

    // Четене, пуснато по време на запис, би върнало списъка отпреди него.
    enabled: active && !zapis.isPending,

    // Винаги наново, и без спомен от предишното отваряне: записва се целият списък, а
    // върху стар той би изтрил закаченото междувременно от другаде.
    staleTime: 0,
    gcTime: 0,
  });

  /** `promeni` получава сегашното; върне ли го същото, няма какво да се записва. */
  async function zapishi(promeni: (sega: T) => T) {
    await kesh.cancelQueries({ queryKey });

    const sega = kesh.getQueryData<T>(queryKey);

    if (sega === undefined) {
      return;
    }

    const novo = promeni(sega);

    if (novo === sega) {
      return;
    }

    setProblem(null);
    kesh.setQueryData(queryKey, novo);

    if (patuva.current) {
      sledvashto.current = novo;

      return;
    }

    patuva.current = true;
    zapisano.current = sega;
    zapis.mutate(novo);
  }

  return {
    data: chetene.data,
    error: chetene.error,
    /** Отказът на последния запис. Пада при следващата промяна. */
    problem,
    isSaving: zapis.isPending,
    zapishi,
  };
}
