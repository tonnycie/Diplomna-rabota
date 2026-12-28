import { createContext, use, useEffect, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import { kachiFayl, kakvoNeENaredSFayla } from '../api/media';
import type { MediaDetail } from '../api/media';

/**
 * Откъде е започнато качването. Всеки екран показва само своите (Р186).
 * `prozorec-spin` е 360 поп-ъпът: отделна опашка, защото тези качвания носят
 * флага `spin` към сървъра и файловете им отиват в папката за 360 — смесени с
 * другите, флагът би се загубил.
 */
export type EkranZaKachvane = 'biblioteka' | 'dobavi' | 'prozorec' | 'prozorec-spin';

export type SastoyanieNaKachvane = 'chaka' | 'kachva' | 'gotovo' | 'veche' | 'greshka';

export interface Kachvane {
  id: string;
  ekran: EkranZaKachvane;
  ime: string;
  razmer: number;

  /**
   * Процент 100 при „качва се“ значи, че файлът е пристигнал, а сървърът още
   * прави версиите. Отделно състояние за това няма нарочно: при изтекъл токен
   * файлът тръгва втори път и процентът пада на нула, а състоянието би
   * останало закачено.
   */
  procent: number;
  sastoyanie: SastoyanieNaKachvane;
  greshka?: string;

  /** Записът от библиотеката, щом файлът е там. */
  media?: MediaDetail;
}

interface KachvaneContextValue {
  spisak: (ekran: EkranZaKachvane) => Kachvane[];

  /** `papki` са онези от `faylove`, които екранът е познал като папки. */
  dobavi: (ekran: EkranZaKachvane, faylove: File[], papki?: ReadonlySet<File>) => void;

  /** Маха редовете, не и файловете. */
  izchisti: (ekran: EkranZaKachvane) => void;

  /** Файлът е изтрит от библиотеката и редът му няма към какво да сочи. */
  mahniFayl: (mediaId: string) => void;
}

const KachvaneContext = createContext<KachvaneContextValue | null>(null);

/**
 * Единствената опашка за качване в панела (Р186). Стои над екраните, в
 * `AdminShell`: списъкът преживява смяната на екрана, а при изход изчезва и
 * следващият служител не вижда чужди файлове.
 */
export function KachvaneProvider({ children }: { children: ReactNode }) {
  const [kachvaniya, setKachvaniya] = useState<Kachvane[]>([]);
  const queryClient = useQueryClient();

  // Опашката е в ref, не в състояние: променя се от асинхронния цикъл и
  // всяка нейна промяна не бива да прерисува екрана. Видимото състояние
  // на качванията е отделно, в `kachvaniya`.
  const opashka = useRef<{ id: string; file: File; spin: boolean }[]>([]);
  const raboti = useRef(false);
  const tekushto = useRef<AbortController | null>(null);

  // При изход чакащите не тръгват, а текущото качване спира: иначе файлът
  // продължава да пътува от името на човек, който вече е излязъл.
  useEffect(() => {
    return () => {
      opashka.current = [];
      tekushto.current?.abort();
    };
  }, []);

  function promeni(id: string, promyana: Partial<Kachvane>) {
    setKachvaniya((predishni) =>
      predishni.map((red) => (red.id === id ? { ...red, ...promyana } : red)));
  }

  async function kachiEdin(id: string, file: File, spin: boolean) {
    // Нов за всеки файл. Общ за всички би бил прекъснат още от двойното
    // монтиране на StrictMode и в разработка не би се качило нищо.
    const prekasvach = new AbortController();
    tekushto.current = prekasvach;

    promeni(id, { sastoyanie: 'kachva', procent: 0 });

    try {
      const { media, alreadyExisted } = await kachiFayl(
        file,
        (procent) => promeni(id, { procent }),
        prekasvach.signal,
        spin,
      );

      promeni(id, { sastoyanie: alreadyExisted ? 'veche' : 'gotovo', procent: 100, media });

      // Опреснява се след всеки файл, не в края: при десет снимки човекът
      // вижда решетката да се пълни, вместо да чака всичко наведнъж.
      //
      // Изборът на снимка е отделен кеш. Без него новата снимка липсва там до
      // половин минута (Д35).
      await Promise.all([
        queryClient.invalidateQueries({ queryKey: ['mediya'] }),
        queryClient.invalidateQueries({ queryKey: ['mediya-izbor'] }),
      ]);
    } catch (greshka) {
      promeni(id, {
        sastoyanie: 'greshka',
        greshka: greshka instanceof ApiError ? greshka.message : 'Качването не стана.',
      });
    }
  }

  async function poemiOpashkata() {
    // Един файл наведнъж. Паралелно би било по-бързо, но прогресът на три
    // ленти, които се борят за същата връзка, подскача напред-назад и не
    // казва нищо за това кога ще свърши.
    if (raboti.current) {
      return;
    }

    raboti.current = true;

    try {
      while (opashka.current.length > 0) {
        const sleden = opashka.current.shift();

        if (sleden) {
          await kachiEdin(sleden.id, sleden.file, sleden.spin);
        }
      }
    } finally {
      raboti.current = false;
    }
  }

  function dobavi(ekran: EkranZaKachvane, faylove: File[], papki?: ReadonlySet<File>) {
    if (faylove.length === 0) {
      return;
    }

    const novi: Kachvane[] = [];
    const zaOpashka: { id: string; file: File; spin: boolean }[] = [];

    for (const file of faylove) {
      const id = crypto.randomUUID();
      const obshto = { id, ekran, ime: file.name, razmer: file.size, procent: 0 };

      const problem = papki?.has(file)
        ? 'Това е папка. Отвори я и пусни снимките от нея.'
        : kakvoNeENaredSFayla(file);

      // Негодният файл не влиза в опашката, но се показва: ако просто се
      // премълчи, човекът пуска десет снимки, вижда осем и не знае кои две
      // липсват.
      if (problem) {
        novi.push({ ...obshto, sastoyanie: 'greshka', greshka: problem });
        continue;
      }

      novi.push({ ...obshto, sastoyanie: 'chaka' });
      zaOpashka.push({ id, file, spin: ekran === 'prozorec-spin' });
    }

    // Новите са отгоре: второ качване под дълъг списък не се вижда.
    // „Библиотека“ ги реди отдолу, както досега (Р186).
    setKachvaniya((predishni) =>
      ekran === 'dobavi' ? [...novi, ...predishni] : [...predishni, ...novi]);

    opashka.current.push(...zaOpashka);

    void poemiOpashkata();
  }

  const value: KachvaneContextValue = {
    spisak: (ekran) => kachvaniya.filter((red) => red.ekran === ekran),
    dobavi,
    izchisti: (ekran) =>
      setKachvaniya((predishni) => predishni.filter((red) => red.ekran !== ekran)),
    mahniFayl: (mediaId) =>
      setKachvaniya((predishni) => predishni.filter((red) => red.media?.id !== mediaId)),
  };

  return <KachvaneContext value={value}>{children}</KachvaneContext>;
}

export function useKachvane(): KachvaneContextValue {
  const context = use(KachvaneContext);

  if (!context) {
    throw new Error('useKachvane трябва да се ползва вътре в <KachvaneProvider>.');
  }

  return context;
}
