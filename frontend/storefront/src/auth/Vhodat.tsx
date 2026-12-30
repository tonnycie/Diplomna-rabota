import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useState,
  type ReactNode,
} from 'react';

import { refreshAccessToken, setAccessToken } from '../api/client';
import {
  az,
  izhod as izhodApi,
  registraciya as registraciyaApi,
  vhod as vhodApi,
  type Potrebitel,
  type RegistraciyaVhod,
} from '../api/profil';

/**
 * Кой е влязъл, за цялата витрина (Етап 9).
 *
 * Състоянието е ТРИ, не две: „още не знам“ е отделно от „никой“. Без него
 * хедърът мига — показва „Вход“ за миг, после името — а пазената зона изхвърля
 * влезлия посетител към формата за вход, преди токенът да се е подновил.
 */
type Sastoyanie = 'zarezhda' | 'vlyazal' | 'izlyazal';

interface VhodatStoynost {
  sastoyanie: Sastoyanie;
  potrebitel: Potrebitel | null;

  /** `zapomni` решава дали бисквитката е постоянна, или сесийна (решение 13). */
  vlez: (identifikator: string, parola: string, zapomni: boolean) => Promise<void>;
  registriray: (vhodno: RegistraciyaVhod) => Promise<void>;
  izlez: () => Promise<void>;

  /** Презарежда профила — след потвърждение на имейла например. */
  opresni: () => Promise<void>;
}

const Kontekst = createContext<VhodatStoynost | null>(null);

export function VhodatProvider({ children }: { children: ReactNode }) {
  const [sastoyanie, setSastoyanie] = useState<Sastoyanie>('zarezhda');
  const [potrebitel, setPotrebitel] = useState<Potrebitel | null>(null);

  // При зареждане на страницата в паметта няма токен — той се взема от refresh
  // бисквитката. Това е и причината състоянието да тръгва от „зарежда“: всяко
  // презареждане минава през една заявка, преди да се знае кой е влязъл.
  useEffect(() => {
    let otkazano = false;

    async function vazstanovi() {
      const uspeshno = await refreshAccessToken();

      if (otkazano) {
        return;
      }

      if (!uspeshno) {
        setSastoyanie('izlyazal');
        return;
      }

      try {
        const kazal = await az();

        if (!otkazano) {
          setPotrebitel(kazal);
          setSastoyanie('vlyazal');
        }
      } catch {
        if (!otkazano) {
          setAccessToken(null);
          setSastoyanie('izlyazal');
        }
      }
    }

    void vazstanovi();

    return () => {
      otkazano = true;
    };
  }, []);

  const vlez = useCallback(
    async (identifikator: string, parola: string, zapomni: boolean) => {
      const otgovor = await vhodApi(identifikator, parola, zapomni);

      setAccessToken(otgovor.accessToken);
      setPotrebitel(otgovor.user);
      setSastoyanie('vlyazal');
    },
    [],
  );

  const registriray = useCallback(async (vhodno: RegistraciyaVhod) => {
    const otgovor = await registraciyaApi(vhodno);

    setAccessToken(otgovor.accessToken);
    setPotrebitel(otgovor.user);
    setSastoyanie('vlyazal');
  }, []);

  const izlez = useCallback(async () => {
    try {
      await izhodApi();
    } catch {
      // Излизането НЕ зависи от сървъра: ако заявката не мине, токенът в
      // паметта пак се маха. Посетител, натиснал „Изход“ на чужд компютър, не
      // бива да остане влязъл заради мрежова грешка.
    }

    setAccessToken(null);
    setPotrebitel(null);
    setSastoyanie('izlyazal');
  }, []);

  const opresni = useCallback(async () => {
    try {
      setPotrebitel(await az());
    } catch {
      setAccessToken(null);
      setPotrebitel(null);
      setSastoyanie('izlyazal');
    }
  }, []);

  const stoynost = useMemo<VhodatStoynost>(
    () => ({ sastoyanie, potrebitel, vlez, registriray, izlez, opresni }),
    [sastoyanie, potrebitel, vlez, registriray, izlez, opresni],
  );

  return <Kontekst.Provider value={stoynost}>{children}</Kontekst.Provider>;
}

export function useVhodat(): VhodatStoynost {
  const stoynost = useContext(Kontekst);

  if (stoynost === null) {
    throw new Error('useVhodat иска VhodatProvider някъде нагоре.');
  }

  return stoynost;
}
