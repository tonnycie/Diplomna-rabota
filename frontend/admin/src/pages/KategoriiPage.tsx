import { useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import {
  broyKategorii,
  iztriyKategoriya,
  masovoKategorii,
  PODREDBA_KATEGORII,
  tarsiKategorii,
} from '../api/kategorii';
import type {
  CategoryBulkResult,
  CategoryTableRow,
  KategoriiMasovoDeystvie,
} from '../api/kategorii';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { NastroykiNaIzgleda } from '../components/NastroykiNaIzgleda';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useIzgled } from '../hooks/useIzgled';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { kamKategoriya } from '../vitrina';
import { IztriyDialog } from './KategoriiPodredba';
import { NovaKategoriyaProzorec } from './NovaKategoriyaProzorec';
import { ProduktiMenyu } from './ProduktiMenyu';
import { Izbrani } from './ProduktiMasovo';

// Таблицата повтаря шаблоните на продуктите (Р172–Р179) и носи техния лист
// със стилове: плочката, реда с действията, менютата. Свои стилове няма.
import './Produkti.css';

/** Категориите са десетки: една страница ги побира всичките. */
const KATEGORII_NA_STRANICA = 100;

/** Отстъпът на едно ниво в колоната „Име“, в пиксели. */
const OTSTAP_NA_NIVO = 18;

const KOLONA_SNIMKA = 'snimka';

/**
 * Петте масови действия, в реда на менюто. Изтриването е първо като при
 * WooCommerce; останалите са двойките флагове.
 */
const MASOVI: { value: KategoriiMasovoDeystvie; label: string }[] = [
  { value: 'iztriy', label: 'Изтрий' },
  { value: 'skriy', label: 'Скрий' },
  { value: 'pokazhi', label: 'Покажи' },
  { value: 'v-menyuto', label: 'Добави в менюто' },
  { value: 'ot-menyuto', label: 'Махни от менюто' },
];

/** Глаголът в отчета след всяко от действията. */
const GLAGOLI: Record<KategoriiMasovoDeystvie, string> = {
  iztriy: 'Изтрити',
  skriy: 'Скрити',
  pokazhi: 'Показани',
  'v-menyuto': 'Добавени в менюто',
  'ot-menyuto': 'Махнати от менюто',
};

/**
 * Отчетът на масовото действие, с причината за всеки пропуснат ред.
 * Частичният успех е очакван изход (категория с продукти не се трие) и
 * трябва да се чете като изречение, не като грешка.
 */
function opishiOtcheta(
  deystvie: KategoriiMasovoDeystvie,
  rezultat: CategoryBulkResult,
): string {
  const nachalo = `${GLAGOLI[deystvie]}: ${rezultat.succeeded}.`;

  if (rezultat.skipped.length === 0) {
    return nachalo;
  }

  const redove = rezultat.skipped
    .map((red) => `„${red.name || '—'}“ — ${red.reason}`)
    .join(' ');

  return `${nachalo} Пропуснати ${rezultat.skipped.length}: ${redove}`;
}

/**
 * Колоните с отметка в настройките на изгледа (Р172). „Име“ не е тук: ред
 * без име не казва за коя категория е.
 */
const KOLONI: (TableColumn<CategoryTableRow> & { visible: boolean })[] = [
  {
    key: KOLONA_SNIMKA,
    header: 'Изображение',
    visible: true,
    render: (red) =>
      red.imageMediaAssetId ? (
        <img
          className="prod-plochka"
          src={`/media/${red.imageMediaAssetId}/thumb`}
          alt=""
          width={40}
          height={40}
          loading="lazy"
        />
      ) : (
        <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
      ),
  },
  {
    key: 'opisanie',
    header: 'Описание',
    visible: true,
    render: (red) =>
      red.shortDescription ? <span className="prod-otryazan">{red.shortDescription}</span> : '—',
  },
  {
    key: PODREDBA_KATEGORII.slug,
    header: 'Кратко име',
    visible: true,
    sortable: true,
    render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.slug}</span>,
  },
  {
    key: PODREDBA_KATEGORII.count,
    header: 'Брой',
    visible: true,
    sortable: true,
    align: 'right',
    render: (red) => red.productCount,
  },
];

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(KOLONI, KATEGORII_NA_STRANICA);

interface DeystviyaProps {
  red: CategoryTableRow;
  mozheDaPishe: boolean;
  onIztriy: () => void;
}

/**
 * Редът с действията под името, видим при посочване (Р179). Без „Бързо
 * редактиране“ и „Задаване по подразбиране“ — решение на собственика.
 */
function Deystviya({ red, mozheDaPishe, onIztriy }: DeystviyaProps) {
  return (
    <div className="prod-deystviya">
      {mozheDaPishe && (
        <>
          <Link to={`/kategorii/${red.id}`} aria-label={`Редактиране: ${red.name}`}>
            Редактиране
          </Link>

          <button
            type="button"
            className="prod-deystviya__opasno"
            aria-label={`Изтриване: ${red.name}`}
            onClick={onIztriy}
          >
            Изтриване
          </button>
        </>
      )}

      {red.isActive ? (
        <a
          href={kamKategoriya(red.slug)}
          target="_blank"
          rel="noreferrer"
          aria-label={`Преглед: ${red.name}`}
        >
          Преглед
        </a>
      ) : (
        // `aria-disabled`, не `disabled`: така бутонът получава фокус и
        // причината стига и до човек с клавиатура.
        <button
          type="button"
          aria-disabled="true"
          title="Категорията е скрита"
          aria-label={`Преглед: ${red.name}`}
        >
          Преглед
        </button>
      )}
    </div>
  );
}

/**
 * Колоната „Име“: отстъп по дълбочината (само в реда на дървото), значките
 * на скритото и редът с действията. Кликът върху името отваря редакцията.
 */
function kolonaIme(
  yerarhichno: boolean,
  mozheDaPishe: boolean,
  onIztriy: (red: CategoryTableRow) => void,
): TableColumn<CategoryTableRow> {
  return {
    key: PODREDBA_KATEGORII.name,
    header: 'Име',
    sortable: true,
    render: (red) => (
      <div
        className="prod-ime"
        style={yerarhichno && red.depth > 0 ? { paddingLeft: red.depth * OTSTAP_NA_NIVO } : undefined}
      >
        <span>
          {mozheDaPishe ? (
            <Link to={`/kategorii/${red.id}`} className="tabl__vrazka">
              {red.name}
            </Link>
          ) : (
            red.name
          )}

          {!red.isActive && (
            <span className="darvo__znachka darvo__znachka--skrita">скрита</span>
          )}

          {red.isActive && !red.showInMenu && (
            <span className="darvo__znachka">извън менюто</span>
          )}
        </span>

        <Deystviya red={red} mozheDaPishe={mozheDaPishe} onIztriy={() => onIztriy(red)} />
      </div>
    ),
  };
}

/**
 * Страница „Категории“: таблица на цялата страница в стил WooCommerce.
 * Подредбата на дървото (влаченето) е на свой екран — бутонът „Подредба“.
 */
export function KategoriiPage() {
  const { hasRole, user } = useAuth();
  const kesh = useQueryClient();

  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [tarsene, setTarsene] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);
  const [izgled, setIzgled] = useIzgled('kategorii', user?.id, PODRAZBIRAN_IZGLED);
  const [masovo, setMasovo] = useState<'' | KategoriiMasovoDeystvie>('');
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [pitaMasovoIztrivane, setPitaMasovoIztrivane] = useState(false);
  const [iztrivaneNa, setIztrivaneNa] = useState<CategoryTableRow | null>(null);
  const [dobavyane, setDobavyane] = useState(false);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const otlozhenoTarsene = useOtlozheno(tarsene);

  const klyuch = ['kategorii', 'tablica', otlozhenoTarsene, sort, desc, page, izgled.pageSize];

  // Изборът е за точно този списък: смени ли се той, избраното вече не е
  // пред очите на човека и не бива да се пипа (същото правило като при
  // продуктите, Р174).
  const spisak = JSON.stringify(klyuch);
  const [predishenSpisak, setPredishenSpisak] = useState(spisak);

  if (spisak !== predishenSpisak) {
    setPredishenSpisak(spisak);
    setOtmetnati([]);
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: klyuch,
    queryFn: () =>
      tarsiKategorii({
        search: otlozhenoTarsene,
        sort,
        desc,
        page,
        pageSize: izgled.pageSize,
      }),
    placeholderData: (predishni) => predishni,
  });

  // Изпразнената последна страница вече не съществува (изтрити са всичките ѝ
  // редове). Празният списък е с нула страници, а първата съществува винаги.
  if (data && !isPlaceholderData && page > Math.max(1, data.pages)) {
    setPage(Math.max(1, data.pages));
  }

  const masovoZayavka = useMutation({
    mutationFn: ({ deystvie, ids }: { deystvie: KategoriiMasovoDeystvie; ids: string[] }) =>
      masovoKategorii(deystvie, ids),
    onSuccess: async (rezultat, { deystvie }) => {
      setPitaMasovoIztrivane(false);
      setOtmetnati([]);
      setMasovo('');
      setProblem(null);
      setSaobshtenie(opishiOtcheta(deystvie, rezultat));

      // Префиксът хваща и таблицата, и дървото на „Подредба“.
      await kesh.invalidateQueries({ queryKey: ['kategorii'] });
    },
    onError: (greshka) => {
      setPitaMasovoIztrivane(false);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const iztrivane = useMutation({
    mutationFn: (red: CategoryTableRow) => iztriyKategoriya(red.id),
    onSuccess: async (_nishto, red) => {
      setIztrivaneNa(null);
      setProblem(null);
      setSaobshtenie(`„${red.name}“ е изтрита.`);
      await kesh.invalidateQueries({ queryKey: ['kategorii'] });
    },
    onError: (greshka) => {
      setIztrivaneNa(null);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka, 'Категорията вече я няма.'));
    },
  });

  /** Съобщението стои до следващото действие на човека. */
  function kamStranica(nomer: number) {
    setPage(nomer);
    setSaobshtenie(null);
    setProblem(null);
  }

  /** Подредбата се сменя на сървъра; същият бутон втори път обръща посоката. */
  function podredi(poKoya: string) {
    if (poKoya === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(poKoya);
      setDesc(false);
    }

    kamStranica(1);
  }

  function pokazhiKolona(kolona: string, vidima: boolean) {
    setIzgled({ ...izgled, columns: { ...izgled.columns, [kolona]: vidima } });

    // Подредба по скрита колона изглежда като объркан списък, а бутонът,
    // който я сменя, е скрит заедно с колоната.
    if (!vidima && kolona === sort) {
      setSort(null);
      setDesc(false);
      kamStranica(1);
    }
  }

  function smeniBroya(pageSize: number) {
    setIzgled({ ...izgled, pageSize });
    kamStranica(1);
  }

  const redove = data?.items ?? [];

  // Само каквото човекът вижда: докато новите редове пътуват, на екрана
  // стоят старите, а колега може да е изтрил някой от отметнатите.
  const izbrani = redove
    .filter((red) => otmetnati.includes(red.id))
    .map((red) => red.id);

  function prilozhiMasovo() {
    if (masovo === '' || izbrani.length === 0) {
      return;
    }

    // Изтриването пита първо; флаговете са обратими и минават направо.
    if (masovo === 'iztriy') {
      setPitaMasovoIztrivane(true);
    } else {
      masovoZayavka.mutate({ deystvie: masovo, ids: izbrani });
    }
  }

  // Отстъпите имат смисъл само в реда на дървото: при търсене резултатът е
  // плосък (дете без родителя си), при подредба по колона — също.
  const yerarhichno = sort === null && otlozhenoTarsene.trim() === '';

  const columns: TableColumn<CategoryTableRow>[] = KOLONI.filter(
    (kolona) => izgled.columns[kolona.key],
  );

  // „Име“ стои след снимката, а без нея е първа.
  columns.splice(
    izgled.columns[KOLONA_SNIMKA] ? 1 : 0,
    0,
    kolonaIme(yerarhichno, mozheDaPishe, (red) => setIztrivaneNa(red)),
  );

  let prazno = {
    title: 'Няма категории',
    hint: mozheDaPishe ? 'Добави първата категория.' : '',
  };

  if (error) {
    prazno = {
      title: 'Списъкът не се зареди',
      hint: 'Опресни страницата. Ако пак не стане, провери дали API-то работи.',
    };
  } else if (isPending || isPlaceholderData) {
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (otlozhenoTarsene) {
    prazno = {
      title: `Няма категории по „${otlozhenoTarsene}“.`,
      hint: 'Провери думата или изчисти търсенето.',
    };
  }

  return (
    <>
      <DataTablePage
        settings={
          <NastroykiNaIzgleda
            columns={KOLONI}
            view={izgled}
            pageSizeLabel="Брой категории на страница"
            onColumnToggle={pokazhiKolona}
            onPageSizeChange={smeniBroya}
          />
        }
        title="Категории"
        titleActions={
          // Редът не се пипа от таблицата: влаченето, клавиатурата и
          // „Премести…“ са на своя екран.
          <Link to="/kategorii/podredba" className="tabl__butone">
            Подредба
          </Link>
        }
        filters={
          <>
            {mozheDaPishe && (
              <>
                <ProduktiMenyu
                  label="Масови действия"
                  value={masovo}
                  onChange={(stoynost) => setMasovo(stoynost as '' | KategoriiMasovoDeystvie)}
                  options={MASOVI}
                  wide
                />

                <button
                  type="button"
                  className="tabl__butone"
                  disabled={masovo === '' || izbrani.length === 0 || masovoZayavka.isPending}
                  onClick={prilozhiMasovo}
                >
                  Прилагане
                </button>

                <button
                  type="button"
                  className="tabl__butone"
                  onClick={() => setDobavyane(true)}
                >
                  Добави нова категория
                </button>
              </>
            )}

            {/* Вдясно, по еталона на WooCommerce: действията вляво, търсенето
                в другия край на същия ред. */}
            <input
              type="search"
              className="tabl__tarsene"
              style={{ flex: '0 1 280px', marginLeft: 'auto' }}
              value={tarsene}
              placeholder="Търси по име или кратко име…"
              aria-label="Търси по име или кратко име"
              onChange={(event) => {
                setTarsene(event.target.value);
                kamStranica(1);
              }}
            />
          </>
        }
        resultsNote={
          <div className="prod-belezhki">
            {mozheDaPishe && <Izbrani broy={izbrani.length} onClear={() => setOtmetnati([])} />}

            {otlozhenoTarsene && (
              <p className="prod-rezultati">
                Резултати за „{otlozhenoTarsene}“
                <button
                  type="button"
                  className="prod-tih-but"
                  onClick={() => {
                    setTarsene('');
                    kamStranica(1);
                  }}
                >
                  <span aria-hidden="true">✕</span> Изчисти
                </button>
              </p>
            )}

            {/* Празният елемент стои винаги: екранният четец чете промяна в
                област, която вече е била на страницата. */}
            <p className="prod-saobshtenie" role="status">
              {saobshtenie}
            </p>

            {problem && (
              <p className="forma__greshka" role="alert">
                {problem}
              </p>
            )}
          </div>
        }
        // Докато няма отговор, няма и брой: „0 категории“ би било невярно.
        totalLabel={(broy) => (data ? broyKategorii(broy) : '')}
        columns={columns}
        rows={redove}
        rowId={(red) => red.id}
        rowLabel={(red) => red.name}
        sortKey={sort}
        sortAsc={!desc}
        onSort={podredi}
        selectable={mozheDaPishe}
        selected={izbrani}
        onSelectedChange={(idta) => {
          setOtmetnati(idta);
          setSaobshtenie(null);
          setProblem(null);
        }}
        page={data?.page ?? page}
        pageSize={data?.pageSize ?? izgled.pageSize}
        total={data?.total ?? 0}
        onPageChange={kamStranica}
        emptyTitle={prazno.title}
        emptyHint={prazno.hint}
      />

      {pitaMasovoIztrivane && (
        <Vapros
          title={`Изтриване на ${broyKategorii(izbrani.length)}`}
          text={
            'Изтриването е окончателно. Категория с подкатегории или продукти се'
            + ' пропуска и остава — отчетът после казва коя и защо.'
          }
          confirmLabel="Изтрий"
          busy={masovoZayavka.isPending}
          onConfirm={() => masovoZayavka.mutate({ deystvie: 'iztriy', ids: izbrani })}
          onClose={() => setPitaMasovoIztrivane(false)}
        />
      )}

      <IztriyDialog
        kategoriya={iztrivaneNa ? { name: iztrivaneNa.name } : null}
        raboti={iztrivane.isPending}
        onZatvori={() => setIztrivaneNa(null)}
        onPotvardi={() => iztrivaneNa && iztrivane.mutate(iztrivaneNa)}
      />

      {mozheDaPishe && (
        <NovaKategoriyaProzorec
          otvoren={dobavyane}
          onZatvori={() => setDobavyane(false)}
          onSazdadena={(zapis) => {
            setDobavyane(false);
            setProblem(null);
            setSaobshtenie(`Категорията „${zapis.name}“ е създадена.`);
          }}
        />
      )}
    </>
  );
}
