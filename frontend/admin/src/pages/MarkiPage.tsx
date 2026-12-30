import { useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { broyMarki, iztriyMarka, masovoMarki, PODREDBA_MARKI, tarsiMarki } from '../api/marki';
import type { BrandBulkResult, BrandListItem, MarkiMasovoDeystvie } from '../api/marki';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { NastroykiNaIzgleda } from '../components/NastroykiNaIzgleda';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useIzgled } from '../hooks/useIzgled';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { kamMarka } from '../vitrina';
import { NovaMarkaProzorec } from './NovaMarkaProzorec';
import { ProduktiMenyu } from './ProduktiMenyu';
import { Izbrani } from './ProduktiMasovo';

// Таблицата повтаря шаблоните на продуктите и категориите (Р172–Р179) и носи
// техния лист със стилове: плочката, реда с действията, менютата.
import './Produkti.css';

/** Марките са десетки: една страница ги побира всичките. */
const MARKI_NA_STRANICA = 100;

/** Отстъпът на подмарката в колоната „Име“, в пиксели (като категориите). */
const OTSTAP_NA_NIVO = 18;

const KOLONA_SNIMKA = 'snimka';

/**
 * Трите масови действия, в реда на менюто. Изтриването е първо като при
 * WooCommerce; марките нямат меню-флаг, затова действията са три, не пет.
 */
const MASOVI: { value: MarkiMasovoDeystvie; label: string }[] = [
  { value: 'iztriy', label: 'Изтрий' },
  { value: 'skriy', label: 'Скрий' },
  { value: 'pokazhi', label: 'Покажи' },
];

/** Глаголът в отчета след всяко от действията. */
const GLAGOLI: Record<MarkiMasovoDeystvie, string> = {
  iztriy: 'Изтрити',
  skriy: 'Скрити',
  pokazhi: 'Показани',
};

/**
 * Отчетът на масовото действие, с причината за всеки пропуснат ред.
 * Частичният успех е очакван изход (марка с подмарки, серии или продукти не
 * се трие) и трябва да се чете като изречение, не като грешка.
 */
function opishiOtcheta(deystvie: MarkiMasovoDeystvie, rezultat: BrandBulkResult): string {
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
 * без име не казва за коя марка е. „Серии“ е скрита по подразбиране —
 * решение на собственика, колоната остава достъпна оттук.
 */
const KOLONI: (TableColumn<BrandListItem> & { visible: boolean })[] = [
  {
    key: KOLONA_SNIMKA,
    header: 'Изображение',
    visible: true,
    render: (red) =>
      red.logoMediaAssetId ? (
        <img
          className="prod-plochka"
          src={`/media/${red.logoMediaAssetId}/thumb`}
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
    key: PODREDBA_MARKI.slug,
    header: 'Кратко име',
    visible: true,
    sortable: true,
    render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.slug}</span>,
  },
  {
    key: PODREDBA_MARKI.count,
    header: 'Брой',
    visible: true,
    sortable: true,
    align: 'right',
    render: (red) => red.productCount,
  },
  {
    key: PODREDBA_MARKI.series,
    header: 'Серии',
    visible: false,
    sortable: true,
    align: 'right',
    render: (red) => red.seriesCount,
  },
  {
    key: 'sastoyanie',
    header: 'Състояние',
    visible: true,
    render: (red) =>
      red.isActive ? 'активна' : <span style={{ color: 'var(--error)' }}>скрита</span>,
  },
];

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(KOLONI, MARKI_NA_STRANICA);

interface DeystviyaProps {
  red: BrandListItem;
  mozheDaPishe: boolean;
  onIztriy: () => void;
}

/**
 * Редът с действията под името, видим при посочване (Р179). Без „Бързо
 * редактиране“ — решение на собственика.
 */
function Deystviya({ red, mozheDaPishe, onIztriy }: DeystviyaProps) {
  return (
    <div className="prod-deystviya">
      {mozheDaPishe && (
        <>
          <Link to={`/marki/${red.id}`} aria-label={`Редактиране: ${red.name}`}>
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
          href={kamMarka(red.slug)}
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
          title="Марката е скрита"
          aria-label={`Преглед: ${red.name}`}
        >
          Преглед
        </button>
      )}
    </div>
  );
}

/**
 * Колоната „Име“: отстъп на подмарките (само в реда на дървото) и редът с
 * действията. Кликът върху името отваря редакцията.
 */
function kolonaIme(
  yerarhichno: boolean,
  mozheDaPishe: boolean,
  onIztriy: (red: BrandListItem) => void,
): TableColumn<BrandListItem> {
  return {
    key: PODREDBA_MARKI.name,
    header: 'Име',
    sortable: true,
    render: (red) => (
      <div
        className="prod-ime"
        style={yerarhichno && red.depth > 0 ? { paddingLeft: red.depth * OTSTAP_NA_NIVO } : undefined}
      >
        <span>
          {mozheDaPishe ? (
            <Link to={`/marki/${red.id}`} className="tabl__vrazka">
              {red.name}
            </Link>
          ) : (
            red.name
          )}
        </span>

        <Deystviya red={red} mozheDaPishe={mozheDaPishe} onIztriy={() => onIztriy(red)} />
      </div>
    ),
  };
}

/**
 * Страница „Марки“: таблица на цялата страница в стил WooCommerce, по
 * шаблона на категорийната. Подмарките стоят с отстъп под родителя си.
 */
export function MarkiPage() {
  const { hasRole, user } = useAuth();
  const kesh = useQueryClient();

  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [tarsene, setTarsene] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);
  const [izgled, setIzgled] = useIzgled('marki', user?.id, PODRAZBIRAN_IZGLED);
  const [masovo, setMasovo] = useState<'' | MarkiMasovoDeystvie>('');
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [pitaMasovoIztrivane, setPitaMasovoIztrivane] = useState(false);
  const [iztrivaneNa, setIztrivaneNa] = useState<BrandListItem | null>(null);
  const [dobavyane, setDobavyane] = useState(false);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const otlozhenoTarsene = useOtlozheno(tarsene);

  const klyuch = ['marki', 'tablica', otlozhenoTarsene, sort, desc, page, izgled.pageSize];

  // Изборът е за точно този списък: смени ли се той, избраното вече не е
  // пред очите на човека и не бива да се пипа (Р174).
  const spisak = JSON.stringify(klyuch);
  const [predishenSpisak, setPredishenSpisak] = useState(spisak);

  if (spisak !== predishenSpisak) {
    setPredishenSpisak(spisak);
    setOtmetnati([]);
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: klyuch,
    queryFn: () =>
      tarsiMarki({
        search: otlozhenoTarsene,
        isActive: '',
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
    mutationFn: ({ deystvie, ids }: { deystvie: MarkiMasovoDeystvie; ids: string[] }) =>
      masovoMarki(deystvie, ids),
    onSuccess: async (rezultat, { deystvie }) => {
      setPitaMasovoIztrivane(false);
      setOtmetnati([]);
      setMasovo('');
      setProblem(null);
      setSaobshtenie(opishiOtcheta(deystvie, rezultat));

      // Префиксът хваща и таблицата, и падащите списъци с марки.
      await kesh.invalidateQueries({ queryKey: ['marki'] });
    },
    onError: (greshka) => {
      setPitaMasovoIztrivane(false);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const iztrivane = useMutation({
    mutationFn: (red: BrandListItem) => iztriyMarka(red.id),
    onSuccess: async (_nishto, red) => {
      setIztrivaneNa(null);
      setProblem(null);
      setSaobshtenie(`„${red.name}“ е изтрита.`);
      await kesh.invalidateQueries({ queryKey: ['marki'] });
    },
    onError: (greshka) => {
      setIztrivaneNa(null);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka, 'Марката вече я няма.'));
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

  // Отстъпът има смисъл само в реда на дървото: при търсене резултатът е
  // плосък (подмарка без родителя си), при подредба по колона — също.
  const yerarhichno = sort === null && otlozhenoTarsene.trim() === '';

  const columns: TableColumn<BrandListItem>[] = KOLONI.filter(
    (kolona) => izgled.columns[kolona.key],
  );

  // „Име“ стои след снимката, а без нея е първа.
  columns.splice(
    izgled.columns[KOLONA_SNIMKA] ? 1 : 0,
    0,
    kolonaIme(yerarhichno, mozheDaPishe, (red) => setIztrivaneNa(red)),
  );

  let prazno = {
    title: 'Няма марки',
    hint: mozheDaPishe ? 'Добави първата марка.' : '',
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
      title: `Няма марки по „${otlozhenoTarsene}“.`,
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
            pageSizeLabel="Брой марки на страница"
            onColumnToggle={pokazhiKolona}
            onPageSizeChange={smeniBroya}
          />
        }
        title="Марки"
        filters={
          <>
            {mozheDaPishe && (
              <>
                <ProduktiMenyu
                  label="Масови действия"
                  value={masovo}
                  onChange={(stoynost) => setMasovo(stoynost as '' | MarkiMasovoDeystvie)}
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
                  Добави търговска марка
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
        // Докато няма отговор, няма и брой: „0 марки“ би било невярно.
        totalLabel={(broy) => (data ? broyMarki(broy) : '')}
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
          title={`Изтриване на ${broyMarki(izbrani.length)}`}
          text={
            'Изтриването е окончателно. Марка с подмарки, серии или продукти се'
            + ' пропуска и остава — отчетът после казва коя и защо.'
          }
          confirmLabel="Изтрий"
          busy={masovoZayavka.isPending}
          onConfirm={() => masovoZayavka.mutate({ deystvie: 'iztriy', ids: izbrani })}
          onClose={() => setPitaMasovoIztrivane(false)}
        />
      )}

      {iztrivaneNa && (
        <Vapros
          title={`Изтриване на „${iztrivaneNa.name}“`}
          text={
            'Изтриването е окончателно. Марка с подмарки, серии или продукти не'
            + ' се трие — сървърът отказва и казва защо.'
          }
          confirmLabel="Изтрий"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate(iztrivaneNa)}
          onClose={() => setIztrivaneNa(null)}
        />
      )}

      {mozheDaPishe && (
        <NovaMarkaProzorec
          otvoren={dobavyane}
          onZatvori={() => setDobavyane(false)}
          onSazdadena={(zapis) => {
            setDobavyane(false);
            setProblem(null);
            setSaobshtenie(`Марката „${zapis.name}“ е създадена.`);
          }}
        />
      )}
    </>
  );
}
