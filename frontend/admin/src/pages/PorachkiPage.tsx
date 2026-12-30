import { useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import {
  broyPorachki,
  CVYAT_NA_SASTOYANIE,
  IMENA_NA_PLASHTANIYA,
  IMENA_NA_SASTOYANIYA,
  kogaTochno,
  kupuval,
  PLASHTANIYA,
  pari,
  SASTOYANIYA,
  svaliTovaritelnica,
  vzemiBroyachiPorachki,
  vzemiPorachki,
} from '../api/porachki';
import type { OrderCounts, OrderRow } from '../api/porachki';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { Ikona } from '../components/Ikona';
import { KalendarObhvat } from '../components/KalendarObhvat';
import { KlientFiltar } from '../components/KlientFiltar';
import type { IzbranKlient } from '../components/KlientFiltar';
import { NastroykiNaIzgleda } from '../components/NastroykiNaIzgleda';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useIzgled } from '../hooks/useIzgled';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { podrazbiranIzgled } from '../izgledNaTablica';
import { opishiMasovoto, PorachkiMasovo } from './PorachkiMasovo';
import type { PorachkiBulkAction } from './PorachkiMasovo';
import { PregledNaPorachka } from './PregledNaPorachka';

// Таблицата повтаря шаблоните на продуктите и марките (Р172–Р179) и носи
// техния лист със стилове: реда със състоянията, менютата, бележките.
import '../components/templates/FormPage.css';
import './Produkti.css';
import './Porachki.css';

/** Колко поръчки има на страница, преди служителят да е избрал (решение 12). */
const PORACHKI_NA_STRANICA = 25;

/** Табът „Кошче“ не е състояние на поръчката — затова е свой код (Р232). */
const KOSHCHETO = 'koshche';

/**
 * Табовете над лентата (решение 1): по един за всяко състояние на СТОКАТА
 * плюс „Всички“ и „Кошче“. „Изчаква плащане“ и „Провалена“ са оста на
 * ПЛАЩАНЕТО — те са си в менюто „Всяко плащане“.
 */
const TABOVE: { kod: string; ime: string; broyach: keyof OrderCounts }[] = [
  { kod: '', ime: 'Всички', broyach: 'all' },
  { kod: SASTOYANIYA.nova, ime: 'Нова', broyach: 'new' },
  { kod: SASTOYANIYA.prieta, ime: 'Приета', broyach: 'accepted' },
  { kod: SASTOYANIYA.izpratena, ime: 'Изпратена', broyach: 'shipped' },
  { kod: SASTOYANIYA.dostavena, ime: 'Доставена', broyach: 'delivered' },
  { kod: SASTOYANIYA.otkazana, ime: 'Отказана', broyach: 'cancelled' },
  { kod: SASTOYANIYA.vrasteno, ime: 'Върната', broyach: 'returned' },
  { kod: KOSHCHETO, ime: 'Кошче', broyach: 'trashed' },
];

/** Иконката-око на колоната „Преглед“. */
const OKO =
  'M2.1 12s3.4-6.5 9.9-6.5S21.9 12 21.9 12s-3.4 6.5-9.9 6.5S2.1 12 2.1 12Z'
  + 'M12 9.5a2.5 2.5 0 1 0 0 5 2.5 2.5 0 0 0 0-5Z';

/** Иконката-документ на колоната „Документи“. */
const DOKUMENT =
  'M14 2H6a2 2 0 0 0-2 2v16a2 2 0 0 0 2 2h12a2 2 0 0 0 2-2V8Z'
  + 'M14 2v6h6M16 13H8M16 17H8';

/** Връзката на реда: там се връща фокусът след затворен преглед. */
function idNaPregleda(porachka: string): string {
  return `por-pregled-${porachka}`;
}

/** Подразбиранията на изгледа: колоните от решение 8 и 25 на страница. */
const PODRAZBIRAN_IZGLED = podrazbiranIzgled(
  [
    { key: 'pregled', visible: true },
    { key: 'createdAt', visible: true },
    { key: 'status', visible: true },
    { key: 'dokumenti', visible: true },
    { key: 'fakturirane', visible: true },
    { key: 'dostavkaDo', visible: true },
    { key: 'kupuval', visible: true },
    { key: 'total', visible: true },
    { key: 'customer', visible: false },
    { key: 'payment', visible: false },
    { key: 'shipping', visible: false },
    { key: 'items', visible: false },
  ],
  PORACHKI_NA_STRANICA,
);

/** „Име, Град · начин на плащане“ — колоната „Фактуриране“ (решение 8). */
function fakturirane(red: OrderRow): string {
  const kade = [red.customerName, red.city].filter(Boolean).join(', ');

  return `${kade} · ${red.paymentName}`;
}

/** Офис етикетът или „улица, пощ. код град“ — колоната „Доставка до“. */
function dostavkaDo(red: OrderRow): string {
  if (red.officeLabel) {
    return red.officeLabel;
  }

  return [red.street, [red.postalCode, red.city].filter(Boolean).join(' ')]
    .filter(Boolean)
    .join(', ') || '—';
}

export function PorachkiPage() {
  const { hasRole, user } = useAuth();
  const kesh = useQueryClient();

  // Маршрутът пуска само администратор и управител; проверката тук пази
  // бутоните, ако утре някой отвори страницата за четене на трета роля.
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [tab, setTab] = useState('');
  const [tarsene, setTarsene] = useState('');
  const [plashtane, setPlashtane] = useState('');
  const [klient, setKlient] = useState<IzbranKlient | null>(null);
  const [ot, setOt] = useState('');
  const [doKoga, setDoKoga] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [stranica, setStranica] = useState(1);
  const [izgled, setIzgled] = useIzgled('porachki', user?.id, PODRAZBIRAN_IZGLED);
  const [masovo, setMasovo] = useState<PorachkiBulkAction>('');
  const [cel, setCel] = useState('');
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [pregled, setPregled] = useState<string | null>(null);

  // Търсенето е НА СЪРВЪРА (номер, имейл, име, телефон наведнъж), с 300 ms
  // изчакване: заявка на всяка буква е шест заявки за „Иванов“.
  const igla = useOtlozheno(tarsene.trim());

  const vKoshcheto = tab === KOSHCHETO;

  // Всичко, от което зависи списъкът. Видимите колони ги няма нарочно:
  // полетата идват винаги и отметката в настройките не праща заявка (Р172).
  const klyuch = [
    'porachki',
    'spisak',
    igla,
    tab,
    plashtane,
    klient?.email ?? '',
    ot,
    doKoga,
    sort,
    desc,
    stranica,
    izgled.pageSize,
  ];

  // Изборът е за точно този списък (Р174): смени ли се той по какъвто и да е
  // път, избраното вече не е пред очите на човека и не бива да се мести.
  const spisak = JSON.stringify(klyuch);
  const [predishenSpisak, setPredishenSpisak] = useState(spisak);

  if (spisak !== predishenSpisak) {
    setPredishenSpisak(spisak);
    setOtmetnati([]);
    setMasovo('');
    setCel('');
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: klyuch,
    queryFn: () =>
      vzemiPorachki({
        q: igla || undefined,
        status: vKoshcheto ? undefined : tab || undefined,
        paymentState: plashtane || undefined,
        email: klient?.email,
        trashed: vKoshcheto,
        from: ot || undefined,
        to: doKoga || undefined,
        sort,
        desc,
        page: stranica,
        pageSize: izgled.pageSize,
      }),
    // Старата страница остава на екрана, докато новата пътува: таблица, която
    // мига в празно при всяка смяна на филтър, изглежда счупена.
    placeholderData: (predishni) => predishni,
  });

  // Броячите не зависят от филтрите. Ключът започва с „porachki“, за да се
  // опреснят заедно със списъка след всяко действие (решение 1).
  const { data: broyachi } = useQuery({
    queryKey: ['porachki', 'broyachi'],
    queryFn: vzemiBroyachiPorachki,
  });

  // Изпразнената последна страница вече не съществува — преместени са
  // всичките ѝ редове. Празният списък е с нула страници, а първата я има.
  const stranici = data ? Math.max(1, Math.ceil(data.total / data.pageSize)) : 1;

  if (data && !isPlaceholderData && stranica > stranici) {
    setStranica(stranici);
  }

  /** Съобщението стои до следващото действие на човека. */
  function kamStranica(nomer: number) {
    setStranica(nomer);
    setSaobshtenie(null);
    setProblem(null);
  }

  /** Подредбата се сменя на сървъра; същият бутон втори път обръща посоката. */
  function podredi(poKoya: string) {
    if (poKoya === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(poKoya);

      // Датата тръгва от най-новите: това е и подразбирането на сървъра.
      setDesc(poKoya === 'createdAt');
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

  const svalyane = useMutation({
    mutationFn: (id: string) => svaliTovaritelnica(id),
    onSuccess: () => setProblem(null),
    onError: (greshka) => {
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka, 'Поръчката вече я няма.'));
    },
  });

  const redove = data?.items ?? [];

  // Само каквото човекът вижда: докато новите редове пътуват, на екрана стоят
  // старите, а колега може да е преместил някой от отметнатите.
  const izbrani = redove.filter((red) => otmetnati.includes(red.id));

  let prazno = {
    title: 'Няма такива поръчки',
    hint: 'Промени търсенето или филтрите.',
  };

  if (error) {
    prazno = {
      title: 'Списъкът не се зареди',
      hint: 'Опресни страницата. Ако пак не стане, провери дали API-то работи.',
    };
  } else if (isPending || isPlaceholderData) {
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (vKoshcheto && !igla && !plashtane && !klient && !ot) {
    prazno = {
      title: 'Кошчето е празно',
      hint: 'Преместените тук поръчки не се виждат никъде другаде и могат да се върнат.',
    };
  } else if (igla) {
    prazno = {
      title: `Няма поръчки по „${igla}“.`,
      hint: 'Провери написаното или изчисти търсенето и филтрите.',
    };
  }

  /** Колоната „Поръчка“: № + името, връзка към детайла. Винаги се вижда. */
  function kolonaPorachka(): TableColumn<OrderRow> {
    return {
      key: 'order',
      header: 'Поръчка',
      render: (red) => (
        <Link to={`/porachki/${red.id}`} className="tabl__vrazka por-sp__porachka">
          <strong>{red.number}</strong> {red.customerName}
        </Link>
      ),
    };
  }

  /** Колоните с отметка в настройките (Р172), в реда на таблицата. */
  const KOLONI: (TableColumn<OrderRow> & { visible: boolean })[] = [
    {
      key: 'pregled',
      header: 'Преглед',
      visible: true,
      render: (red) => (
        <button
          type="button"
          id={idNaPregleda(red.id)}
          className="por-ikonka"
          aria-haspopup="dialog"
          aria-label={`Преглед на поръчка ${red.number}`}
          onClick={() => setPregled(red.id)}
        >
          <Ikona path={OKO} />
        </button>
      ),
    },
    {
      key: 'createdAt',
      header: 'Дата',
      visible: true,
      sortable: true,
      render: (red) => kogaTochno(red.createdAt),
    },
    {
      key: 'status',
      header: 'Статус',
      visible: true,
      render: (red) => <Znak sastoyanie={red.status} />,
    },
    {
      key: 'dokumenti',
      header: 'Документи',
      visible: true,
      render: (red) => (
        <button
          type="button"
          className="por-ikonka"
          disabled={svalyane.isPending}
          aria-label={`Товарителница на поръчка ${red.number} (PDF)`}
          title="Товарителница (PDF)"
          onClick={() => svalyane.mutate(red.id)}
        >
          <Ikona path={DOKUMENT} />
        </button>
      ),
    },
    {
      key: 'fakturirane',
      header: 'Фактуриране',
      visible: true,
      render: (red) => fakturirane(red),
    },
    {
      key: 'dostavkaDo',
      header: 'Доставка до',
      visible: true,
      render: (red) => dostavkaDo(red),
    },
    {
      // „Купувал“, не „Клиент“: да не се бърка със скритата колона с името и
      // имейла (решение 8).
      key: 'kupuval',
      header: 'Купувал',
      visible: true,
      render: (red) => kupuval(red.customerOrdersCount),
    },
    {
      key: 'total',
      header: 'Общо',
      visible: true,
      sortable: true,
      align: 'right',
      render: (red) => <strong>{pari(red.total)}</strong>,
    },

    // Старите колони остават, скрити по подразбиране (решение 8): включват
    // се от настройките на изгледа.
    {
      key: 'customer',
      header: 'Клиент',
      visible: false,
      render: (red) => (
        <div>
          <div>{red.customerName}</div>
          <div className="por-sp__drebno">{red.email}</div>
        </div>
      ),
    },
    {
      key: 'payment',
      header: 'Плащане',
      visible: false,
      render: (red) => (
        <div>
          <div>{IMENA_NA_PLASHTANIYA[red.paymentState] ?? red.paymentState}</div>
          <div className="por-sp__drebno">{red.paymentName}</div>
        </div>
      ),
    },
    {
      key: 'shipping',
      header: 'Доставка',
      visible: false,
      render: (red) => (
        <div>
          <div>{red.shippingName}</div>
          {red.trackingNumber !== null && (
            <div className="por-sp__drebno">№ {red.trackingNumber}</div>
          )}
        </div>
      ),
    },
    {
      key: 'items',
      header: 'Позиции',
      visible: false,
      align: 'right',
      render: (red) => red.items,
    },
  ];

  // „Поръчка“ е винаги първа: ред без номер и име не казва за какво е.
  const columns: TableColumn<OrderRow>[] = [
    kolonaPorachka(),
    ...KOLONI.filter((kolona) => izgled.columns[kolona.key]),
  ];

  return (
    <>
      <DataTablePage
        settings={
          <NastroykiNaIzgleda
            columns={KOLONI}
            view={izgled}
            pageSizeLabel="Брой поръчки на страница"
            onColumnToggle={pokazhiKolona}
            onPageSizeChange={smeniBroya}
          />
        }
        title="Поръчки"
        statusBar={
          <div className="prod-red">
            <nav className="prod-red__sastoyaniya" aria-label="Поръчки по състояние">
              {TABOVE.map(({ kod, ime, broyach }) => (
                // Бутони, не връзки: състоянието на страницата е в паметта,
                // не в адреса (извън обхвата на задачата).
                <button
                  key={ime}
                  type="button"
                  className="prod-red__vrazka por-tab"
                  aria-current={kod === tab ? 'page' : undefined}
                  onClick={() => {
                    setTab(kod);
                    setSaobshtenie(null);
                    setProblem(null);
                    setStranica(1);
                  }}
                >
                  {ime}
                  {broyachi && ` (${broyachi[broyach]})`}
                </button>
              ))}
            </nav>
          </div>
        }
        filters={
          <div className="prod-menyuta">
            {mozheDaPishe && (
              <PorachkiMasovo
                vKoshcheto={vKoshcheto}
                action={masovo}
                onActionChange={setMasovo}
                target={cel}
                onTargetChange={setCel}
                selected={izbrani}
                onDone={async (rezultat) => {
                  setOtmetnati([]);
                  setMasovo('');
                  setCel('');
                  setProblem(null);
                  setSaobshtenie(opishiMasovoto(rezultat));

                  // Префиксът хваща списъка, броячите и отворения детайл.
                  await kesh.invalidateQueries({ queryKey: ['porachki'] });
                }}
                onError={(greshka) => {
                  setSaobshtenie(null);
                  setProblem(opishiGreshka(greshka));
                }}
              />
            )}

            <select
              className="por-sp__filtar"
              aria-label="Състояние на плащането"
              value={plashtane}
              onChange={(sabitie) => {
                setPlashtane(sabitie.target.value);
                kamStranica(1);
              }}
            >
              <option value="">Всяко плащане</option>
              {Object.values(PLASHTANIYA).map((stoynost) => (
                <option key={stoynost} value={stoynost}>
                  {IMENA_NA_PLASHTANIYA[stoynost]}
                </option>
              ))}
            </select>

            <KalendarObhvat
              ot={ot}
              doKoga={doKoga}
              onChange={(novoOt, novoDo) => {
                setOt(novoOt);
                setDoKoga(novoDo);
                kamStranica(1);
              }}
            />

            <KlientFiltar
              izbran={klient}
              onPick={(nov) => {
                setKlient(nov);
                kamStranica(1);
              }}
            />

            {/* Търсенето остава сегашното поле (решение 7), вдясно като при
                WooCommerce: действията вляво, търсенето в другия край. */}
            <input
              type="search"
              className="tabl__tarsene por-sp__tarsene"
              value={tarsene}
              placeholder="Номер, имейл, име или телефон…"
              aria-label="Търсене по номер, имейл, име или телефон"
              onChange={(sabitie) => {
                setTarsene(sabitie.target.value);
                kamStranica(1);
              }}
            />
          </div>
        }
        resultsNote={
          <div className="prod-belezhki">
            {mozheDaPishe && (
              <IzbraniPorachki broy={izbrani.length} onClear={() => setOtmetnati([])} />
            )}

            {igla && (
              <p className="prod-rezultati">
                Резултати за „{igla}“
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
        // Докато няма отговор, няма и брой: „0 поръчки“ би било невярно.
        totalLabel={(broy) => (data ? broyPorachki(broy) : '')}
        columns={columns}
        rows={redove}
        rowId={(red) => red.id}
        rowLabel={(red) => `поръчка ${red.number}`}
        sortKey={sort}
        sortAsc={!desc}
        onSort={podredi}
        selectable={mozheDaPishe}
        selected={izbrani.map((red) => red.id)}
        onSelectedChange={(idta) => {
          setOtmetnati(idta);
          setSaobshtenie(null);
          setProblem(null);
        }}
        page={data?.page ?? stranica}
        pageSize={data?.pageSize ?? izgled.pageSize}
        total={data?.total ?? 0}
        onPageChange={kamStranica}
        emptyTitle={prazno.title}
        emptyHint={prazno.hint}
      />

      {/* Рисува се само докато е отворен: затворен преглед не държи заявка.
          Фокусът се връща на иконката, която го е отворила. */}
      {pregled !== null && (
        <PregledNaPorachka
          id={pregled}
          onClose={() => {
            setPregled(null);
            document.getElementById(idNaPregleda(pregled))?.focus();
          }}
        />
      )}
    </>
  );
}

/** Колко са избраните — на реда с бележките, както при продуктите. */
function IzbraniPorachki({ broy, onClear }: { broy: number; onClear: () => void }) {
  return (
    <>
      <span className="prod-izbrani" role="status">
        {broy > 0 && `Избрани: ${broy}`}
      </span>

      {broy > 0 && (
        <>
          <span aria-hidden="true">·</span>
          <button type="button" className="prod-tih-but" onClick={onClear}>
            Откажи избора
          </button>
        </>
      )}
    </>
  );
}

/**
 * Състоянието е ЦВЕТЕН ЗНАК, не дума в сиво.
 *
 * Търговец, който гледа трийсет реда, намира спешните по цвят и чете само
 * тях. Думата остава до знака: цвят без дума е загадка за човек, който вижда
 * екрана за пръв път — и за човек, който не различава цветове.
 */
export function Znak({ sastoyanie }: { sastoyanie: string }) {
  const vid = CVYAT_NA_SASTOYANIE[sastoyanie] ?? 'nova';

  return (
    <span className={`por-znak por-znak--${vid}`}>
      <span className="por-znak__tochka" aria-hidden="true" />
      {IMENA_NA_SASTOYANIYA[sastoyanie] ?? sastoyanie}
    </span>
  );
}

