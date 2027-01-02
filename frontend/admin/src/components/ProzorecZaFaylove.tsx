import { useEffect, useRef, useState } from 'react';
import { useInfiniteQuery, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import {
  adresZaPlochka,
  bezRazshirenie,
  eDokument,
  iztriyFayl,
  PRIETI_FORMATI,
  PRIETI_TIPOVE,
  razmerVKb,
  redaktirayFayl,
  tarsiMediya,
  tipNaFayla,
  VID_DOKUMENT,
  VID_SNIMKA,
  vzemiFayl,
  vzemiMesecite,
} from '../api/media';
import type { MediaChange, MediaDetail, MediaListItem, MediaMonth } from '../api/media';
import type { ProductImage } from '../api/produkt-sadarzhanie';
import { ROLI_NA_SNIMKA } from '../api/produkt-sadarzhanie';
import { POLICIES, useAuth } from '../auth/AuthProvider';
import { kamFayl } from '../vitrina';
import { useKachvane } from './KachvaneProvider';
import type { Kachvane } from './KachvaneProvider';
import { KopiraneNaVrazkata } from './KopiraneNaVrazkata';
import { Vapros } from './Vapros';

// Редовете на качването и скритото поле са от „Библиотека“, а бутоните и
// полетата — общите на панела: прозорецът може да се отвори от страница,
// която сама не ги внася.
import '../pages/MediyaPage.css';
import './templates/FormPage.css';
import './ProzorecZaFaylove.css';

/**
 * Местата, на които прозорецът служи (И9). Различава се само по дребно.
 * `spin360` е секцията „360° изглед“: множествен избор като галерията, но
 * качванията оттук отиват във физическата папка за 360 (отделна опашка).
 */
export type KontekstNaProzoreca =
  | 'glavna'
  | 'galeriya'
  | 'redaktor'
  | 'spin360'
  // Задача „Блог“: картинката на публикацията и блокът „Галерия“ в статията —
  // без продуктовите подробности (роля, alt за продукта).
  | 'statiya'
  | 'galeriyaStatiya';

const ZAGLAVIYA: Record<KontekstNaProzoreca, string> = {
  glavna: 'Изображение за продукт',
  galeriya: 'Добавяне на изображение към галерията на продукта',
  redaktor: 'Избери файл',
  spin360: 'Добави продукти за 360 градусов изглед',
  statiya: 'Картинка на публикацията',
  galeriyaStatiya: 'Снимки за галерията',
};

const DOKUMENT_NE_E_SNIMKA = 'Документ не може да бъде изображение на продукт.';
const DOKUMENT_NE_E_KARTINKA = 'Документ не може да бъде картинка на публикацията.';

const PAGE_SIZE = 24;

/** Промяна по реда на снимката В ГАЛЕРИЯТА на продукта (Р228). */
export interface PromyanaNaRed {
  role?: string | null;
  altText?: string | null;
}

interface ProzorecZaFayloveProps {
  otvoren: boolean;
  kontekst: KontekstNaProzoreca;

  /** Избраната при отварянето, в контекст „главна снимка“. */
  nachalno?: string | null;
  onZatvori: () => void;

  /** „Задаване на изображение за продукта“. */
  onGlavna?: (mediaAssetId: string) => void;

  /** „Добави избраните (N)“. */
  onDobavi?: (mediaAssetIds: string[]) => void;

  /** „Вмъкни в текста“: целият ред, за адреса и текста на вмъкнатото (Р227). */
  onVmakni?: (red: MediaListItem) => void;

  /**
   * Редът на тази снимка в галерията на продукта, ако е там (Р228): тогава
   * дясната лента показва и „Роля“ и „Alt текст за този продукт“.
   */
  redVGaleriyata?: (mediaAssetId: string) => ProductImage | undefined;
  onPromyanaNaReda?: (mediaAssetId: string, promyana: PromyanaNaRed) => void;
}

/**
 * Прозорецът за файлове (Р226): един компонент за трите места. Два таба —
 * качване и качени, филтри по тип и дата, търсене с Enter и дясна лента
 * „Подробности за файла“, в която полетата се записват при напускане.
 *
 * Старият `IzborNaSnimka` остава за таксономиите и старата форма:
 * уеднаквяването е отделна задача.
 */
export function ProzorecZaFaylove({
  otvoren,
  kontekst,
  nachalno = null,
  onZatvori,
  onGlavna,
  onDobavi,
  onVmakni,
  redVGaleriyata,
  onPromyanaNaReda,
}: ProzorecZaFayloveProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [tab, setTab] = useState<'kachvane' | 'kacheni'>('kacheni');
  const [tip, setTip] = useState('');
  const [mesec, setMesec] = useState('');
  const [napisano, setNapisano] = useState('');

  /** Търсенето тръгва с Enter, не с всяко натискане (И11). */
  const [tarsene, setTarsene] = useState('');

  /** Избраните, в реда на избирането. При единичен избор е най-много една. */
  const [izbrani, setIzbrani] = useState<string[]>([]);

  /** Плочката, чиито подробности се виждат: последно избраната. */
  const [poslednata, setPoslednata] = useState<string | null>(null);

  const mnozhestven = kontekst === 'galeriya' || kontekst === 'spin360' || kontekst === 'galeriyaStatiya';

  // Качванията от 360 поп-ъпа са в отделна опашка: тя носи флага `spin` към
  // сървъра и не бива да се смесва с качванията от другите контексти.
  const ekranZaKachvane = kontekst === 'spin360' ? 'prozorec-spin' : 'prozorec';

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      // Започва се отначало: остатък от предишното отваряне би добавил
      // файлове, които човекът не вижда избрани.
      setTab('kacheni');
      setTip('');
      setMesec('');
      setNapisano('');
      setTarsene('');
      setIzbrani(nachalno ? [nachalno] : []);
      setPoslednata(nachalno ?? null);
      imenaNaIzbranite.current.clear();
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren, nachalno]);

  // Месеците с файлове пълнят филтъра по дата (И11).
  const meseci = useQuery({
    queryKey: ['mediya', 'meseci'],
    queryFn: vzemiMesecite,
    enabled: otvoren,
  });

  const [godina, mesecat] = mesec ? mesec.split('-').map(Number) : [undefined, undefined];

  // Под общия корен „mediya“: качването и записът обезсилват по него и
  // решетката тук се опреснява заедно с „Библиотека“.
  const kacheni = useInfiniteQuery({
    queryKey: ['mediya', 'prozorec', tip, mesec, tarsene],
    queryFn: ({ pageParam }) =>
      tarsiMediya({
        search: tarsene,
        page: pageParam,
        pageSize: PAGE_SIZE,
        ...(tip ? { kind: tip } : {}),
        ...(godina && mesecat ? { year: godina, month: mesecat } : {}),
      }),
    initialPageParam: 1,
    getNextPageParam: (posledna) =>
      posledna.page < posledna.pages ? posledna.page + 1 : undefined,
    enabled: otvoren,
  });

  const redove = kacheni.data?.pages.flatMap((stranica) => stranica.items) ?? [];

  const { spisak, dobavi } = useKachvane();
  const kachvaniya = spisak(ekranZaKachvane);

  // Успешно качените се избират сами и прозорецът минава на „Качени файлове“
  // (при „галерия“ се добавят към избраните). Помни се кое вече е прието, за
  // да не се добавя втори път при всяко рисуване.
  const prieti = useRef(new Set<string>());

  /**
   * Името на файла КЪМ МОМЕНТА на избиране, по ид. Решетката се сменя с
   * филтрите и търсенето, а селекцията остава — избран кадър, който вече не
   * е на екрана, иначе би се сортирал без име и завъртането би влязло в
   * тихо грешен ред.
   */
  const imenaNaIzbranite = useRef(new Map<string, string>());

  useEffect(() => {
    const novi = kachvaniya.filter(
      (red): red is Kachvane & { media: MediaDetail } =>
        red.media !== undefined && !prieti.current.has(red.id));

    if (novi.length === 0) {
      return;
    }

    for (const red of novi) {
      prieti.current.add(red.id);
      imenaNaIzbranite.current.set(red.media.id, red.media.originalFileName);
    }

    const idta = novi.map((red) => red.media.id);

    // Документът не влиза в избраните (И14) и тук: качен PDF иначе би
    // отровил „Добави избраните (N)“ — сървърът отказва целия запис, а
    // Shift+клик не може да го махне, защото документ не се избира.
    const snimki = novi
      .filter((red) => !eDokument(red.media))
      .map((red) => red.media.id);

    setIzbrani((predishni) => {
      const bezPovtoreni = snimki.filter((id) => !predishni.includes(id));

      return mnozhestven ? [...predishni, ...bezPovtoreni] : idta.slice(-1);
    });
    setPoslednata(idta[idta.length - 1] ?? null);
    setTab('kacheni');
  }, [kachvaniya, mnozhestven]);

  /**
   * Изборът в решетката. В множествен контекст обикновеният клик свива
   * селекцията до цъкнатото (и тогава подробностите вдясно редактират точно
   * него), а Shift+клик добавя и маха, без да пипа другите. След пускане на
   * Shift селекцията си остава.
   */
  function izberi(red: MediaListItem, sShift: boolean) {
    setPoslednata(red.id);
    imenaNaIzbranite.current.set(red.id, red.originalFileName);

    if (!mnozhestven) {
      setIzbrani([red.id]);

      return;
    }

    // В множествен контекст документът не влиза в избраните (И14): плочката
    // само показва подробностите му, без да пипа селекцията.
    if (eDokument(red)) {
      return;
    }

    if (!sShift) {
      setIzbrani([red.id]);

      return;
    }

    setIzbrani((predishni) =>
      predishni.includes(red.id)
        ? predishni.filter((edno) => edno !== red.id)
        : [...predishni, red.id]);
  }

  const izbranRed = redove.find((red) => red.id === poslednata);

  /**
   * Избраните кадри за 360: сортирани по име на файла (natural sort: `02` <
   * `10`), после по реда на избиране за еднакви имена. Така кадри, именувани
   * `01.jpg, 02.jpg…`, влизат в реда на въртенето, както човекът ги е снимал.
   */
  function izbraniPoImeNaFayla(): string[] {
    // Основата са имената, запомнени при избирането: изборът преживява
    // смяната на филтър и търсене, а решетката — не. Видимите редове отгоре
    // са само опресняване на същите стойности.
    const imena = new Map(imenaNaIzbranite.current);

    for (const red of redove) {
      imena.set(red.id, red.originalFileName);
    }

    const sravnyava = new Intl.Collator('bg', { numeric: true, sensitivity: 'base' });

    return izbrani
      .map((id, nomer) => ({ id, nomer, ime: imena.get(id) ?? '' }))
      .sort((lyavo, dyasno) =>
        sravnyava.compare(lyavo.ime, dyasno.ime) || lyavo.nomer - dyasno.nomer)
      .map((red) => red.id);
  }

  /** Изтритата изчезва и от избора, не само от решетката. */
  function sledIztrivane(id: string) {
    setIzbrani((predishni) => predishni.filter((edno) => edno !== id));
    setPoslednata((segashna) => (segashna === id ? null : segashna));
  }

  return (
    <dialog
      ref={dialogRef}
      className="pz-faylove"
      aria-label={ZAGLAVIYA[kontekst]}
      onCancel={onZatvori}
    >
      <header className="pz-faylove__glava">
        <h2 className="pz-faylove__zaglavie">{ZAGLAVIYA[kontekst]}</h2>

        <button
          type="button"
          className="pz-faylove__zatvori"
          aria-label="Затваряне"
          onClick={onZatvori}
        >
          ×
        </button>
      </header>

      <div className="pz-faylove__tabove" role="tablist">
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'kachvane'}
          className={tab === 'kachvane' ? 'pz-faylove__tab pz-faylove__tab--akt' : 'pz-faylove__tab'}
          onClick={() => setTab('kachvane')}
        >
          Качване на файлове
        </button>
        <button
          type="button"
          role="tab"
          aria-selected={tab === 'kacheni'}
          className={tab === 'kacheni' ? 'pz-faylove__tab pz-faylove__tab--akt' : 'pz-faylove__tab'}
          onClick={() => setTab('kacheni')}
        >
          Качени файлове
        </button>
      </div>

      {tab === 'kachvane' ? (
        <Kachvaneto
          kachvaniya={kachvaniya}
          onFaylove={(faylove) => dobavi(ekranZaKachvane, faylove)}
        />
      ) : (
        <div className="pz-faylove__telo">
          <div className="pz-faylove__sadarzhanie">
            <div className="pz-faylove__filtri">
              <label className="pz-faylove__filtar">
                <span className="sr">Филтриране по тип</span>
                <select
                  className="pz-faylove__izbor"
                  value={tip}
                  onChange={(event) => setTip(event.target.value)}
                >
                  <option value="">Всички файлове</option>
                  <option value={VID_SNIMKA}>Изображения</option>
                  <option value={VID_DOKUMENT}>Документи</option>
                </select>
              </label>

              <label className="pz-faylove__filtar">
                <span className="sr">Филтриране по дата</span>
                <select
                  className="pz-faylove__izbor"
                  value={mesec}
                  onChange={(event) => setMesec(event.target.value)}
                >
                  <option value="">Всички дати</option>
                  {(meseci.data ?? []).map((red) => (
                    <option key={`${red.year}-${red.month}`} value={`${red.year}-${red.month}`}>
                      {imeNaMesec(red)}
                    </option>
                  ))}
                </select>
              </label>

              <input
                type="search"
                className="pz-faylove__tarsene"
                aria-label="Търсене във файловете"
                placeholder="Търсене във файловете"
                value={napisano}
                onChange={(event) => setNapisano(event.target.value)}
                onKeyDown={(event) => {
                  if (event.key === 'Enter') {
                    event.preventDefault();
                    setTarsene(napisano.trim());
                  }
                }}
              />
            </div>

            {kacheni.isPending && <p className="pz-faylove__sastoyanie">Зарежда…</p>}

            {kacheni.error != null && (
              <p className="pz-faylove__sastoyanie pz-faylove__sastoyanie--greshka">
                Библиотеката не се зареди.
              </p>
            )}

            {!kacheni.isPending && kacheni.error == null && redove.length === 0 && (
              <p className="pz-faylove__sastoyanie">Няма файлове по тези филтри.</p>
            )}

            {redove.length > 0 && (
              <ul className="pz-faylove__reshetka">
                {redove.map((red) => (
                  <li key={red.id}>
                    <button
                      type="button"
                      className={
                        'pz-faylove__plochka'
                        + (izbrani.includes(red.id) ? ' pz-faylove__plochka--izbrana' : '')
                        + (red.id === poslednata ? ' pz-faylove__plochka--posledna' : '')
                      }
                      // „Натисната“ значи избрана. Последно цъкнатата БЕЗ
                      // избор (документ, Shift-махане) е само откроена: да
                      // чете true, значи да лъже екранния четец.
                      aria-pressed={izbrani.includes(red.id)}
                      onClick={(event) => izberi(red, event.shiftKey)}
                    >
                      <span className="pz-faylove__kadar">
                        {eDokument(red) ? (
                          <span className="pz-faylove__dokument">{tipNaFayla(red.contentType)}</span>
                        ) : (
                          <img
                            src={adresZaPlochka(red)}
                            alt={red.altText ?? red.originalFileName}
                            loading="lazy"
                            decoding="async"
                          />
                        )}
                      </span>
                      <span className="pz-faylove__ime" title={red.originalFileName}>
                        {red.title ?? red.originalFileName}
                      </span>
                      {izbrani.includes(red.id) && (
                        <span className="pz-faylove__tik" aria-hidden="true">
                          ✓
                        </span>
                      )}
                    </button>
                  </li>
                ))}
              </ul>
            )}

            {kacheni.hasNextPage && (
              <button
                type="button"
                className="pz-faylove__oshte"
                disabled={kacheni.isFetchingNextPage}
                onClick={() => void kacheni.fetchNextPage()}
              >
                {kacheni.isFetchingNextPage ? 'Зарежда…' : 'Зареди още'}
              </button>
            )}
          </div>

          <PodrobnostiZaFayla
            red={izbranRed ?? null}
            kontekst={kontekst}
            onIztrit={sledIztrivane}
            redVGaleriyata={redVGaleriyata}
            onPromyanaNaReda={onPromyanaNaReda}
          />
        </div>
      )}

      <footer className="pz-faylove__dolu">
        {kontekst === 'glavna' && izbranRed && eDokument(izbranRed) && (
          <p className="pz-faylove__belezhka">{DOKUMENT_NE_E_SNIMKA}</p>
        )}

        {kontekst === 'glavna' && (
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={!izbranRed || eDokument(izbranRed)}
            title={izbranRed && eDokument(izbranRed) ? DOKUMENT_NE_E_SNIMKA : undefined}
            onClick={() => izbranRed && onGlavna?.(izbranRed.id)}
          >
            Задаване на изображение за продукта
          </button>
        )}

        {kontekst === 'galeriya' && (
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={izbrani.length === 0}
            onClick={() => onDobavi?.(izbrani)}
          >
            Добави избраните ({izbrani.length})
          </button>
        )}

        {kontekst === 'spin360' && (
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={izbrani.length === 0}
            onClick={() => onDobavi?.(izbraniPoImeNaFayla())}
          >
            Добави избраните ({izbrani.length})
          </button>
        )}

        {kontekst === 'redaktor' && (
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={!izbranRed}
            onClick={() => izbranRed && onVmakni?.(izbranRed)}
          >
            Вмъкни в текста
          </button>
        )}

        {kontekst === 'statiya' && izbranRed && eDokument(izbranRed) && (
          <p className="pz-faylove__belezhka">{DOKUMENT_NE_E_KARTINKA}</p>
        )}

        {kontekst === 'statiya' && (
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={!izbranRed || eDokument(izbranRed)}
            onClick={() => izbranRed && onGlavna?.(izbranRed.id)}
          >
            Задаване на картинка
          </button>
        )}

        {kontekst === 'galeriyaStatiya' && (
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={izbrani.length === 0}
            onClick={() => onDobavi?.(izbrani)}
          >
            Добави избраните ({izbrani.length})
          </button>
        )}
      </footer>
    </dialog>
  );
}

/** „декември 2026“, както във филтъра на образеца. */
function imeNaMesec({ year, month }: MediaMonth): string {
  return `${new Date(year, month - 1, 1).toLocaleDateString('bg-BG', { month: 'long' })} ${year}`;
}

/** Денят на качването, както на образеца: „23.10.2026 г.“. */
function denNaKachvane(moment: string): string {
  return new Date(moment).toLocaleDateString('bg-BG');
}

// --- Качването --------------------------------------------------------------

interface KachvanetoProps {
  kachvaniya: Kachvane[];
  onFaylove: (faylove: File[]) => void;
}

/** Табът „Качване на файлове“: готовият drag & drop, през общата опашка. */
function Kachvaneto({ kachvaniya, onFaylove }: KachvanetoProps) {
  const poleZaFayl = useRef<HTMLInputElement>(null);
  const [vlachi, setVlachi] = useState(false);

  // dragleave пристига и при минаване върху дете: без брояч рамката мига.
  const dalbochina = useRef(0);

  return (
    <div className="pz-faylove__kachvane">
      <input
        ref={poleZaFayl}
        type="file"
        multiple
        accept={PRIETI_TIPOVE}
        className="mediya__skrito-pole"
        onChange={(event) => {
          onFaylove(Array.from(event.target.files ?? []));

          // Същият файл втори път иначе не задейства onChange.
          event.target.value = '';
        }}
      />

      <div
        className={`pz-faylove__zona${vlachi ? ' pz-faylove__zona--vlachi' : ''}`}
        onDragEnter={(event) => {
          event.preventDefault();
          dalbochina.current += 1;
          setVlachi(true);
        }}
        onDragOver={(event) => event.preventDefault()}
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
          onFaylove(Array.from(event.dataTransfer.files));
        }}
      >
        <p className="pz-faylove__pokana">Пусни файлове тук или натисни „Избери файлове“</p>

        <button
          type="button"
          className="forma__but"
          onClick={() => poleZaFayl.current?.click()}
        >
          Избери файлове
        </button>

        <p className="pz-faylove__formati">{PRIETI_FORMATI}</p>
      </div>

      {kachvaniya.length > 0 && (
        <ul className="mediya__kachvaniya">
          {kachvaniya.map((red) => (
            <li key={red.id} className={`mediya__kachvane mediya__kachvane--${red.sastoyanie}`}>
              <div className="mediya__kachvane-red">
                <span className="mediya__kachvane-ime" title={red.ime}>
                  {red.ime}
                </span>
                <span className="mediya__kachvane-sastoyanie">{sastoyanieZaChovek(red)}</span>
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
                  <div
                    className="mediya__lentichka-pulnezh"
                    style={{ width: `${red.procent}%` }}
                  />
                </div>
              )}

              {red.greshka && <p className="mediya__kachvane-greshka">{red.greshka}</p>}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function sastoyanieZaChovek(red: Kachvane): string {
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

// --- Подробностите ------------------------------------------------------------

interface PodrobnostiProps {
  red: MediaListItem | null;
  kontekst: KontekstNaProzoreca;
  onIztrit: (id: string) => void;
  redVGaleriyata?: (mediaAssetId: string) => ProductImage | undefined;
  onPromyanaNaReda?: (mediaAssetId: string, promyana: PromyanaNaRed) => void;
}

/**
 * Дясната лента „Подробности за файла“ (И12, И13): данните и четирите полета,
 * всяко записвано при напускане, само ако е променено. Успехът е тих; отказът
 * се показва под полето.
 */
function PodrobnostiZaFayla({
  red,
  kontekst,
  onIztrit,
  redVGaleriyata,
  onPromyanaNaReda,
}: PodrobnostiProps) {
  return (
    <aside className="pz-faylove__podrobnosti" aria-label="Подробности за файла">
      <h3 className="pz-faylove__podzaglavie">Подробности за файла</h3>

      {red ? (
        <Podrobnosti
          key={red.id}
          red={red}
          kontekst={kontekst}
          onIztrit={onIztrit}
          redVGaleriyata={redVGaleriyata}
          onPromyanaNaReda={onPromyanaNaReda}
        />
      ) : (
        <p className="pz-faylove__sastoyanie">Избери файл от решетката.</p>
      )}
    </aside>
  );
}

interface PoletaNaFayla {
  altText: string;
  title: string;
  shortDescription: string;
  longDescription: string;
}

function otZapisa(fayl: MediaDetail): PoletaNaFayla {
  return {
    altText: fayl.altText ?? '',

    // Файл без заглавие показва името си; в базата то остава празно (Р188).
    title: fayl.title ?? bezRazshirenie(fayl.originalFileName),
    shortDescription: fayl.shortDescription ?? '',
    longDescription: fayl.longDescription ?? '',
  };
}

function kamZayavka(fayl: MediaDetail, stoynosti: PoletaNaFayla): MediaChange {
  const zaglavie = stoynosti.title.trim();

  return {
    title: zaglavie === bezRazshirenie(fayl.originalFileName).trim() ? null : zaglavie || null,
    altText: stoynosti.altText.trim() || null,
    shortDescription: stoynosti.shortDescription.trim() || null,
    longDescription: stoynosti.longDescription.trim() || null,
  };
}

function Podrobnosti({ red, kontekst, onIztrit, redVGaleriyata, onPromyanaNaReda }: PodrobnostiProps & { red: MediaListItem }) {
  const kesh = useQueryClient();
  const { hasPolicy } = useAuth();
  const { mahniFayl } = useKachvane();

  const mozheDaIztriva = hasPolicy(POLICIES.catalog);

  // Същият ключ като страницата „Редактиране на информация за файл“: двете
  // четат един запис и единият кеш служи и на другия.
  const fayl = useQuery({
    queryKey: ['mediya-fayl', red.id],
    queryFn: () => vzemiFayl(red.id),
  });

  const dokument = eDokument(red);

  // Ролята и alt текстът за продукта важат само за галерията и главната
  // снимка (Р228): кадърът от 360 няма нито роля, нито alt.
  const vGaleriyata = kontekst === 'glavna' || kontekst === 'galeriya'
    ? redVGaleriyata?.(red.id)
    : undefined;

  const [pitaZaIztrivane, setPitaZaIztrivane] = useState(false);
  const [otkazNaIztrivane, setOtkazNaIztrivane] = useState<string | null>(null);

  const iztrivane = useMutation({
    mutationFn: () => iztriyFayl(red.id),
    onSuccess: () => {
      mahniFayl(red.id);

      // Както в `MediyaDetail`: махат се, вместо само да остареят, за да не
      // може изтритата снимка още да се избере (Д37).
      kesh.removeQueries({ queryKey: ['mediya'] });
      kesh.removeQueries({ queryKey: ['mediya-izbor'] });

      setPitaZaIztrivane(false);
      onIztrit(red.id);
    },
    onError: (problem: unknown) => {
      setPitaZaIztrivane(false);

      // 409 изброява местата, където файлът се ползва (Р189).
      setOtkazNaIztrivane(opishiGreshka(problem, 'Файлът вече го няма.'));
    },
  });

  return (
    <div className="pz-faylove__danni">
      <span className="pz-faylove__miniatyura">
        {dokument ? (
          <span className="pz-faylove__dokument">{tipNaFayla(red.contentType)}</span>
        ) : (
          <img src={adresZaPlochka(red)} alt={red.altText ?? ''} decoding="async" />
        )}
      </span>

      <p className="pz-faylove__fakt pz-faylove__fakt--ime">{red.originalFileName}</p>
      <p className="pz-faylove__fakt">{denNaKachvane(red.createdAt)}</p>
      <p className="pz-faylove__fakt">{razmerVKb(red.sizeBytes)}</p>

      {!dokument && (
        <p className="pz-faylove__fakt">
          {red.width} на {red.height} пиксела
        </p>
      )}

      {mozheDaIztriva && (
        <button
          type="button"
          className="pz-faylove__iztriy"
          onClick={() => {
            setOtkazNaIztrivane(null);
            setPitaZaIztrivane(true);
          }}
        >
          Изтриване завинаги
        </button>
      )}

      {otkazNaIztrivane && (
        <p className="forma__greshka" role="alert">
          {otkazNaIztrivane}
        </p>
      )}

      {fayl.data ? (
        <Poleta key={fayl.data.id} fayl={fayl.data} dokument={dokument} />
      ) : (
        <p className="pz-faylove__sastoyanie">
          {fayl.error ? opishiGreshka(fayl.error, 'Файлът не се зареди.') : 'Зарежда…'}
        </p>
      )}

      {vGaleriyata && onPromyanaNaReda && (
        <PoletaZaProdukta
          key={`${red.id}-${vGaleriyata.role ?? ''}-${vGaleriyata.altText ?? ''}`}
          red={vGaleriyata}
          onPromyana={(promyana) => onPromyanaNaReda(red.id, promyana)}
        />
      )}

      <AdresNaFayla url={red.url} />

      {pitaZaIztrivane && (
        <Vapros
          title="Изтриване завинаги"
          text={`„${red.title ?? red.originalFileName}“ ще изчезне от библиотеката и от диска. Това не може да се върне.`}
          confirmLabel="Изтрий завинаги"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate()}
          onClose={() => setPitaZaIztrivane(false)}
        />
      )}
    </div>
  );
}

/** Четирите полета на библиотеката (И13): запис при напускане, само при промяна. */
function Poleta({ fayl, dokument }: { fayl: MediaDetail; dokument: boolean }) {
  const kesh = useQueryClient();

  const [osnova, setOsnova] = useState(() => otZapisa(fayl));
  const [stoynosti, setStoynosti] = useState(osnova);
  const [otkaz, setOtkaz] = useState<string | null>(null);

  const zapis = useMutation({
    mutationFn: (novi: PoletaNaFayla) => redaktirayFayl(fayl.id, kamZayavka(fayl, novi)),
    networkMode: 'always',
    onSuccess: (zapisan) => {
      // Тихо (И13): без съобщение, само новата основа.
      setOsnova(otZapisa(zapisan));
      kesh.setQueryData(['mediya-fayl', fayl.id], zapisan);

      // Текстовете се виждат в „Библиотека“, в избора и в галерията — всяко
      // е отделен кеш, както в `MediyaDetail`.
      for (const klyuch of [['mediya'], ['mediya-izbor'], ['produkt-galeriya']]) {
        void kesh.invalidateQueries({ queryKey: klyuch });
      }
    },
    onError: (problem: unknown) => {
      setOtkaz(opishiGreshka(problem, 'Файлът вече го няма.'));
    },
  });

  /** При напускане на полето, само ако е променено (И13). */
  function zapishiAkoEPromeneno() {
    if (
      Object.keys(stoynosti).some(
        (pole) => stoynosti[pole as keyof PoletaNaFayla] !== osnova[pole as keyof PoletaNaFayla])
    ) {
      setOtkaz(null);
      zapis.mutate(stoynosti);
    }
  }

  // Прозорецът може да се затвори с недовършена промяна: blur идва преди
  // close и `onBlur` горе я записва; това тук пази и пътя без blur.
  const posledni = useRef({ osnova, stoynosti });

  posledni.current = { osnova, stoynosti };

  useEffect(
    () => () => {
      const { osnova: staraOsnova, stoynosti: posledniStoynosti } = posledni.current;

      if (
        Object.keys(posledniStoynosti).some(
          (pole) =>
            posledniStoynosti[pole as keyof PoletaNaFayla]
            !== staraOsnova[pole as keyof PoletaNaFayla])
      ) {
        zapis.mutate(posledniStoynosti);
      }
    },
    // eslint-disable-next-line react-hooks/exhaustive-deps
    [],
  );

  function postavi(pole: keyof PoletaNaFayla, stoynost: string) {
    setStoynosti((predishni) => ({ ...predishni, [pole]: stoynost }));
  }

  return (
    <div className="pz-faylove__poleta" onBlur={zapishiAkoEPromeneno}>
      {/* Документът няма алтернативен текст: четецът чете самия документ. */}
      {!dokument && (
        <label className="pz-faylove__pole">
          <span className="pz-faylove__etiket">Alt текст</span>
          <textarea
            className="forma__vhod"
            rows={2}
            maxLength={512}
            value={stoynosti.altText}
            onChange={(event) => postavi('altText', event.target.value)}
          />
        </label>
      )}

      <label className="pz-faylove__pole">
        <span className="pz-faylove__etiket">Заглавие</span>
        <input
          className="forma__vhod"
          maxLength={256}
          value={stoynosti.title}
          onChange={(event) => postavi('title', event.target.value)}
        />
      </label>

      <label className="pz-faylove__pole">
        <span className="pz-faylove__etiket">Надпис под снимката</span>
        <textarea
          className="forma__vhod"
          rows={2}
          maxLength={512}
          value={stoynosti.shortDescription}
          onChange={(event) => postavi('shortDescription', event.target.value)}
        />
      </label>

      {/* Обикновено поле, без лентата с бутони от Р190: тя е на страницата
          „Редактиране на информация за файл“ (Р188). */}
      <label className="pz-faylove__pole">
        <span className="pz-faylove__etiket">Описание</span>
        <textarea
          className="forma__vhod"
          rows={3}
          maxLength={8000}
          value={stoynosti.longDescription}
          onChange={(event) => postavi('longDescription', event.target.value)}
        />
      </label>

      {otkaz && (
        <p className="forma__greshka" role="alert">
          {otkaz}
        </p>
      )}
    </div>
  );
}

/**
 * Ролята и алт текстът ЗА ТОЗИ ПРОДУКТ (Р228): виждат се само когато
 * прозорецът е отворен от лентата и избраната снимка вече е ред в галерията.
 */
function PoletaZaProdukta({
  red,
  onPromyana,
}: {
  red: ProductImage;
  onPromyana: (promyana: PromyanaNaRed) => void;
}) {
  const [rolya, setRolya] = useState(red.role ?? '');
  const [alt, setAlt] = useState(red.altText ?? '');

  return (
    <div className="pz-faylove__poleta pz-faylove__poleta--produkt">
      <label className="pz-faylove__pole">
        <span className="pz-faylove__etiket">Роля</span>
        <select
          className="pz-faylove__izbor"
          value={rolya}
          onChange={(event) => setRolya(event.target.value)}
          onBlur={() => {
            if ((red.role ?? '') !== rolya) {
              onPromyana({ role: rolya || null });
            }
          }}
        >
          <option value="">без роля</option>
          {ROLI_NA_SNIMKA.map(({ kod, etiket }) => (
            <option key={kod} value={kod}>
              {etiket}
            </option>
          ))}
        </select>
      </label>

      <label className="pz-faylove__pole">
        <span className="pz-faylove__etiket">Alt текст за този продукт</span>
        <textarea
          className="forma__vhod"
          rows={2}
          maxLength={512}
          placeholder={red.libraryAltText ?? ''}
          value={alt}
          onChange={(event) => setAlt(event.target.value)}
          onBlur={() => {
            if ((red.altText ?? '') !== alt.trim()) {
              onPromyana({ altText: alt.trim() || null });
            }
          }}
        />
      </label>
    </div>
  );
}

function AdresNaFayla({ url }: { url: string }) {
  const adres = kamFayl(url);

  return (
    <div className="pz-faylove__adres">
      <span className="pz-faylove__etiket">Адрес на файла:</span>
      <input className="forma__vhod pz-faylove__adres-pole" readOnly value={adres} />
      <KopiraneNaVrazkata
        adres={adres}
        nadpis="Копиране на връзката в клипборда"
        etiket="Копиране на връзката в клипборда"
        saobshtenie="Връзката към файла е копирана."
        onUspeh={() => undefined}
        onOtkaz={() => undefined}
      />
    </div>
  );
}
