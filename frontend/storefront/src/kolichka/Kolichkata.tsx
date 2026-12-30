import {
  createContext,
  useCallback,
  useContext,
  useEffect,
  useMemo,
  useRef,
  useState,
  type ReactNode,
} from 'react';

import {
  PRAZNA_KOLICHKA,
  dobaviVKolichkata,
  izprazniKolichkata,
  premahniOtKolichkata,
  smeniKolichestvo,
  vzemiKolichkata,
  type DobavyaneVKolichkata,
  type Kolichka,
} from '../api/kolichka';
import { useVhodat } from '../auth/Vhodat';

/**
 * Количката, за цялата витрина (Етап 10).
 *
 * Един контекст, защото количката се пипа от три места и се показва от
 * четири: добавя се от продуктовата страница, сменя се в количката, брои се в
 * хедъра, а лентата за безплатна доставка я чете и на трите екрана. Отделни
 * заявки от всяко място биха значели четири копия на едно и също число.
 *
 * Всяка операция връща целия изглед (Р102), значи тук няма сливане на
 * състояние — последният отговор ЗАМЕСТВА предишния изцяло. Това е нарочно:
 * количката на сървъра е истината, а не локалното ѝ копие.
 */
interface KolichkataStoynost {
  kolichka: Kolichka;

  /** Първото четене още не е минало. Хедърът не показва брояч дотогава. */
  zarezhda: boolean;

  /** Тече операция — бутоните се заключват, за да няма двойно добавяне. */
  rabota: boolean;

  /** Последната грешка, на български. Изчиства се при следващо действие. */
  greshka: string | null;

  dobavi: (iskane: DobavyaneVKolichkata) => Promise<boolean>;
  smeni: (id: string, kolichestvo: number) => Promise<void>;
  premahni: (id: string) => Promise<void>;
  izprazni: () => Promise<void>;

  /**
   * Чете количката наново и вдига `versiya` — за плащането след отказ
   * „сумата се промени“ (НВ1). Новата версия кара опциите да се прочетат
   * пак, дори междинната сума да е същата: сменила се е цената на доставката.
   */
  opresni: () => Promise<void>;
  versiya: number;
}

const Kontekst = createContext<KolichkataStoynost | null>(null);

export function KolichkataProvider({ children }: { children: ReactNode }) {
  const { sastoyanie } = useVhodat();

  const [kolichka, setKolichka] = useState<Kolichka>(PRAZNA_KOLICHKA);
  const [zarezhda, setZarezhda] = useState(true);
  const [rabota, setRabota] = useState(false);
  const [greshka, setGreshka] = useState<string | null>(null);

  // Пази подредбата на отговорите: бавна заявка, върнала се след бърза, не
  // бива да върне количката в по-старо състояние.
  const pokolenie = useRef(0);

  const nalozhi = useCallback((nova: Kolichka, moe: number) => {
    if (moe === pokolenie.current) {
      setKolichka(nova);
    }
  }, []);

  /**
   * Чете количката наново при всяка смяна на входа.
   *
   * Причината не е спретнатост: при вход количката на госта се слива в
   * профилната НА СЪРВЪРА (Р95), значи локалното копие вече е невярно. Същото
   * важи и за изход — тогава човекът се връща към гост-количка, която може да
   * е друга.
   *
   * Състоянието „зарежда“ се изчаква нарочно: заявка, пратена преди токенът да
   * е подновен, би прочела количката на госта и след миг щеше да се наложи да
   * се чете пак.
   */
  useEffect(() => {
    if (sastoyanie === 'zarezhda') {
      return;
    }

    const moe = ++pokolenie.current;
    let otkazano = false;

    async function prochetiAsync() {
      try {
        const nova = await vzemiKolichkata();

        if (!otkazano) {
          nalozhi(nova, moe);
        }
      } catch {
        // Количката, която не се чете, не е повод за съобщение: посетителят
        // още нищо не е поискал. Броячът просто остава на нула.
      } finally {
        if (!otkazano) {
          setZarezhda(false);
        }
      }
    }

    void prochetiAsync();

    return () => {
      otkazano = true;
    };
  }, [sastoyanie, nalozhi]);

  const izpalni = useCallback(
    async (deystvie: () => Promise<Kolichka>): Promise<boolean> => {
      const moe = ++pokolenie.current;

      setRabota(true);
      setGreshka(null);

      try {
        nalozhi(await deystvie(), moe);
        return true;
      } catch (problem) {
        setGreshka(problem instanceof Error ? problem.message : 'Нещо се обърка.');
        return false;
      } finally {
        setRabota(false);
      }
    },
    [nalozhi],
  );

  const dobavi = useCallback(
    (iskane: DobavyaneVKolichkata) => izpalni(() => dobaviVKolichkata(iskane)),
    [izpalni],
  );

  const smeni = useCallback(
    async (id: string, kolichestvo: number) => {
      await izpalni(() => smeniKolichestvo(id, kolichestvo));
    },
    [izpalni],
  );

  const premahni = useCallback(
    async (id: string) => {
      await izpalni(() => premahniOtKolichkata(id));
    },
    [izpalni],
  );

  const izprazni = useCallback(async () => {
    await izpalni(izprazniKolichkata);
  }, [izpalni]);

  const [versiya, setVersiya] = useState(0);

  const opresni = useCallback(async () => {
    const moe = ++pokolenie.current;

    try {
      nalozhi(await vzemiKolichkata(), moe);
    } catch {
      // Неуспялото опресняване оставя показаната количка: следващото
      // натискане ще мине през същата проверка на сървъра.
    } finally {
      setVersiya((predi) => predi + 1);
    }
  }, [nalozhi]);

  const stoynost = useMemo<KolichkataStoynost>(
    () => ({
      kolichka, zarezhda, rabota, greshka, dobavi, smeni, premahni, izprazni, opresni, versiya,
    }),
    [kolichka, zarezhda, rabota, greshka, dobavi, smeni, premahni, izprazni, opresni, versiya],
  );

  return <Kontekst.Provider value={stoynost}>{children}</Kontekst.Provider>;
}

export function useKolichkata(): KolichkataStoynost {
  const stoynost = useContext(Kontekst);

  if (stoynost === null) {
    throw new Error('useKolichkata иска KolichkataProvider някъде нагоре.');
  }

  return stoynost;
}
