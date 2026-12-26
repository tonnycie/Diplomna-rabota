import { useRef, useState } from 'react';
import { Link } from 'react-router';
import { useQuery, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import {
  adresZaPlochka,
  eDokument,
  kachiFayl,
  kakvoNeENaredSFayla,
  PRIETI_FORMATI,
  PRIETI_TIPOVE,
  razmerPaleno,
  TAVAN_BAYTOVE,
  tarsiMediya,
} from '../api/media';
import type { MediaListItem } from '../api/media';
import { useOtlozheno } from '../hooks/useOtlozheno';
import './MediyaPage.css';

const PAGE_SIZE = 24;

type SastoyanieNaKachvane = 'chaka' | 'kachva' | 'gotovo' | 'veche' | 'greshka';

interface Kachvane {
  id: string;
  ime: string;
  razmer: number;
  procent: number;
  sastoyanie: SastoyanieNaKachvane;
  greshka?: string;
}

export function MediyaPage() {
  const [search, setSearch] = useState('');
  const [page, setPage] = useState(1);
  const [kachvaniya, setKachvaniya] = useState<Kachvane[]>([]);
  const [vlachi, setVlachi] = useState(false);

  const otlozhenoTarsene = useOtlozheno(search);
  const queryClient = useQueryClient();
  const poleZaFayl = useRef<HTMLInputElement>(null);

  // Опашката е в ref, не в състояние: променя се от асинхронния цикъл и
  // всяка нейна промяна не бива да прерисува екрана. Видимото състояние
  // на качванията е отделно, в `kachvaniya`.
  const opashka = useRef<{ id: string; file: File }[]>([]);
  const raboti = useRef(false);

  // dragleave пристига и когато показалецът мине от зоната върху нейно
  // дете. Без брояч рамката мига при всяко движение над плочките.
  const dalbochina = useRef(0);

  const { data, isPending, error } = useQuery({
    queryKey: ['mediya', otlozhenoTarsene, page],
    queryFn: () => tarsiMediya({ search: otlozhenoTarsene, page, pageSize: PAGE_SIZE }),
    placeholderData: (predishni) => predishni,
  });

  function promeni(id: string, promyana: Partial<Kachvane>) {
    setKachvaniya((predishni) =>
      predishni.map((red) => (red.id === id ? { ...red, ...promyana } : red)));
  }

  async function kachiEdin(id: string, file: File) {
    promeni(id, { sastoyanie: 'kachva', procent: 0 });

    try {
      const rezultat = await kachiFayl(file, (procent) => promeni(id, { procent }));

      promeni(id, {
        sastoyanie: rezultat.alreadyExisted ? 'veche' : 'gotovo',
        procent: 100,
      });

      // Опреснява се след всеки файл, не в края: при десет снимки човекът
      // вижда решетката да се пълни, вместо да чака всичко наведнъж.
      await queryClient.invalidateQueries({ queryKey: ['mediya'] });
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
          await kachiEdin(sleden.id, sleden.file);
        }
      }
    } finally {
      raboti.current = false;
    }
  }

  function dobavi(faylove: File[]) {
    if (faylove.length === 0) {
      return;
    }

    const novi: Kachvane[] = [];
    const zaOpashka: { id: string; file: File }[] = [];

    for (const file of faylove) {
      const id = crypto.randomUUID();
      const problem = kakvoNeENaredSFayla(file);

      // Негодният файл не влиза в опашката, но се показва: ако просто се
      // премълчи, човекът пуска десет снимки, вижда осем и не знае кои две
      // липсват.
      if (problem) {
        novi.push({
          id,
          ime: file.name,
          razmer: file.size,
          procent: 0,
          sastoyanie: 'greshka',
          greshka: problem,
        });

        continue;
      }

      novi.push({ id, ime: file.name, razmer: file.size, procent: 0, sastoyanie: 'chaka' });
      zaOpashka.push({ id, file });
    }

    setKachvaniya((predishni) => [...predishni, ...novi]);
    opashka.current.push(...zaOpashka);

    void poemiOpashkata();
  }

  const redove = data?.items ?? [];
  const obshto = data?.total ?? 0;
  const stranici = data?.pages ?? 1;

  const kachvaSe = kachvaniya.some(
    (red) => red.sastoyanie === 'chaka' || red.sastoyanie === 'kachva');

  return (
    <div className="mediya">
      <div className="mediya__glava">
        <div>
          <h1 className="mediya__zaglavie">Медийна библиотека</h1>
          <p className="mediya__opisanie">
            Снимките и документите на магазина. Последно качените са отгоре.
          </p>
        </div>

        <div className="mediya__kachi">
          <button
            type="button"
            className="mediya__butone mediya__butone--glaven"
            aria-describedby="mediya-formati mediya-publichni"
            onClick={() => poleZaFayl.current?.click()}
          >
            Качи файлове
          </button>

          <div className="mediya__belezhki">
            <p id="mediya-formati">
              {PRIETI_FORMATI}, до {razmerPaleno(TAVAN_BAYTOVE)}
            </p>

            {/* `/media/{id}` се отваря без вход, а PDF с товарителница или
                фактура изглежда като подходящ за това място (Р182). */}
            <p id="mediya-publichni" className="mediya__publichni">
              Файловете тук са публични. Не качвай документи с данни на клиенти.
            </p>
          </div>
        </div>
      </div>

      <input
        ref={poleZaFayl}
        type="file"
        multiple
        accept={PRIETI_TIPOVE}
        className="mediya__skrito-pole"
        onChange={(event) => {
          dobavi(Array.from(event.target.files ?? []));

          // Полето се изчиства, иначе изборът на същия файл втори път не
          // задейства onChange — стойността не се е променила.
          event.target.value = '';
        }}
      />

      <div className="mediya__lenta">
        <input
          type="search"
          className="mediya__tarsene"
          value={search}
          placeholder="Търси по име на файл, алт текст или заглавие…"
          aria-label="Търсене в библиотеката"
          onChange={(event) => {
            setSearch(event.target.value);
            setPage(1);
          }}
        />
      </div>

      {kachvaniya.length > 0 && (
        <ul className="mediya__kachvaniya">
          {kachvaniya.map((red) => (
            <li key={red.id} className={`mediya__kachvane mediya__kachvane--${red.sastoyanie}`}>
              <div className="mediya__kachvane-red">
                <span className="mediya__kachvane-ime" title={red.ime}>
                  {red.ime}
                </span>

                <span className="mediya__kachvane-sastoyanie">
                  {tekstNaSastoyanieto(red)}
                </span>
              </div>

              {red.sastoyanie === 'kachva' && (
                <div
                  className="mediya__lentichka"
                  role="progressbar"
                  aria-label={`Качване на ${red.ime}`}
                  aria-valuenow={red.procent}
                  aria-valuemin={0}
                  aria-valuemax={100}
                >
                  <div className="mediya__lentichka-pulnezh" style={{ width: `${red.procent}%` }} />
                </div>
              )}

              {red.greshka && <p className="mediya__kachvane-greshka">{red.greshka}</p>}
            </li>
          ))}

          {!kachvaSe && (
            <li className="mediya__kachvane mediya__kachvane--deystvie">
              <button
                type="button"
                className="mediya__link"
                onClick={() => setKachvaniya([])}
              >
                Изчисти списъка
              </button>
            </li>
          )}
        </ul>
      )}

      <div
        className={`mediya__zona${vlachi ? ' mediya__zona--vlachi' : ''}`}
        onDragEnter={(event) => {
          event.preventDefault();
          dalbochina.current += 1;
          setVlachi(true);
        }}
        onDragOver={(event) => {
          // Без това drop изобщо не се случва: браузърът по подразбиране
          // отваря пуснатия файл в таба и страницата изчезва.
          event.preventDefault();
        }}
        onDragLeave={() => {
          dalbochina.current -= 1;

          if (dalbochina.current <= 0) {
            dalbochina.current = 0;
            setVlachi(false);
          }
        }}
        onDrop={(event) => {
          event.preventDefault();
          dalbochina.current = 0;
          setVlachi(false);
          dobavi(Array.from(event.dataTransfer.files));
        }}
      >
        {redove.length === 0 ? (
          <div className="mediya__prazno">
            <h2>{zaglavieNaPraznoto(isPending, error, otlozhenoTarsene)}</h2>
            <p>
              {error
                ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
                : 'Пусни файлове тук или натисни „Качи файлове“.'}
            </p>
          </div>
        ) : (
          <ul className="mediya__reshetka">
            {redove.map((red) => (
              <li key={red.id}>
                <Link className="mediya__plochka" to={`/mediya/${red.id}`}>
                  <span className="mediya__kadar">
                    <KadarNaPlochka red={red} />
                  </span>

                  <span className="mediya__plochka-ime" title={red.originalFileName}>
                    {red.originalFileName}
                  </span>

                  <span className="mediya__plochka-red">
                    {/* Документът няма пиксели, а „0×0“ изглежда като счупен файл. */}
                    <span>{eDokument(red) ? 'документ' : `${red.width}×${red.height}`}</span>
                    <span>{razmerPaleno(red.sizeBytes)}</span>
                  </span>

                  {!red.altText && !eDokument(red) && (
                    // Липсващият алт текст се вижда още от решетката: той е
                    // част от Ф1.3 и се забравя точно защото нищо не го
                    // напомня, докато някой не отвори всяка снимка поред.
                    <span className="mediya__znak">Без алт текст</span>
                  )}
                </Link>
              </li>
            ))}
          </ul>
        )}

        {vlachi && (
          <div className="mediya__pokrivalo" aria-hidden="true">
            Пусни файловете тук
          </div>
        )}
      </div>

      {stranici > 1 && (
        <div className="mediya__stranici">
          <span className="mediya__broyach">
            Страница {data?.page ?? page} от {stranici} · {obshto} файла
          </span>

          <div className="mediya__butoni">
            <button
              type="button"
              className="mediya__butone"
              disabled={(data?.page ?? page) <= 1}
              onClick={() => setPage((predishna) => Math.max(1, predishna - 1))}
            >
              Назад
            </button>

            <button
              type="button"
              className="mediya__butone"
              disabled={(data?.page ?? page) >= stranici}
              onClick={() => setPage((predishna) => predishna + 1)}
            >
              Напред
            </button>
          </div>
        </div>
      )}
    </div>
  );
}

/**
 * Какво стои в квадрата на плочката. За документ е надпис, а не `<img>`: PDF
 * като снимка дава счупена картинка.
 */
function KadarNaPlochka({ red }: { red: MediaListItem }) {
  if (eDokument(red)) {
    return <span className="mediya__dokument">PDF</span>;
  }

  return (
    <img
      src={adresZaPlochka(red)}
      alt={red.altText ?? ''}
      width={red.width}
      height={red.height}
      loading="lazy"
      decoding="async"
    />
  );
}

function tekstNaSastoyanieto(red: Kachvane): string {
  switch (red.sastoyanie) {
    case 'chaka':
      return 'на ред';
    case 'kachva':
      return `${red.procent}%`;
    case 'gotovo':
      return 'качено';
    case 'veche':
      return 'вече е в библиотеката';
    case 'greshka':
      return 'не стана';
  }
}

function zaglavieNaPraznoto(isPending: boolean, error: unknown, tarsene: string): string {
  if (error) {
    return 'Библиотеката не се зареди';
  }

  if (isPending) {
    return 'Зареждане…';
  }

  return tarsene ? 'Няма файлове по това търсене' : 'Библиотеката е празна';
}
