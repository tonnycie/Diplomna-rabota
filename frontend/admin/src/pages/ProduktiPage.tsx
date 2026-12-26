import { useState } from 'react';
import { Link, useLocation, useNavigate, useNavigationType, useSearchParams } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { napishiAdresa, prochetiAdresa } from '../adresNaProduktite';
import type { ProductLinkState } from '../adresNaProduktite';
import { kogaDen, kogaPalno } from '../api/audit';
import { opishiGreshka } from '../api/greshki';
import { splesni, vzemiDarvoto } from '../api/kategorii';
import { MARKITE_NE_SE_ZAREDIHA, tarsiMarki } from '../api/marki';
import {
  bukvaNaVid,
  cenoviObhvat,
  imeNaSastoyanie,
  imeNaSeoSastoyanie,
  imeNaVidProdukt,
  PO_SHABLON,
  PODREDBA_PRODUKTI,
  SASTOYANIYA_PRODUKTI,
  tarsiProdukti,
  V_KOSHCHETO,
  VIDOVE_PRODUKTI,
  vzemiBroyachite,
} from '../api/produkti';
import type { ProductCounts, ProductListItem } from '../api/produkti';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { NastroykiNaIzgleda } from '../components/NastroykiNaIzgleda';
import { TarsachkaNaProdukti } from '../components/TarsachkaNaProdukti';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useIzgled } from '../hooks/useIzgled';
import { useVrashtane } from '../hooks/useVrashtane';
import { podrazbiranIzgled } from '../izgledNaTablica';
import './Produkti.css';

/** Колко продукта има на страница, преди служителят да е избрал (Р172). */
const PRODUKTI_NA_STRANICA = 100;

/** Етикети в реда, преди „+N“. Останалите са в подсказката (Р172). */
const ETIKETI_V_REDA = 3;

/** Състоянията, които адресът може да носи. Всяко друго се чете като празно. */
const POZNATI_SASTOYANIYA = [...SASTOYANIYA_PRODUKTI.map((edno) => edno.kod), V_KOSHCHETO];

/** Редът под заглавието (Р175). Други няма: до черновите се стига от менюто. */
const SASTOYANIYA_V_REDA: { status: string; ime: string; broyach: keyof ProductCounts }[] = [
  { status: '', ime: 'Всички продукти', broyach: 'all' },
  { status: 'Published', ime: 'Публикувани', broyach: 'published' },
  { status: V_KOSHCHETO, ime: 'Кошче', broyach: 'trashed' },
];

/**
 * Пътува със самата навигация, вместо да чисти филтрите при клика: рутерът
 * сменя адреса малко след него и помежду им тръгва излишна заявка — без
 * филтри, но още със старото търсене.
 */
const BEZ_FILTRI = { resetFilters: true };

/** Дълъг текст с многоточие; целият е в подсказката. */
function Otryazan({ tekst }: { tekst: string }) {
  return (
    <span className="prod-otryazan" title={tekst}>
      {tekst}
    </span>
  );
}

/** Останалите след показаното. Стои извън отрязания текст, за да се вижда. */
function Oshte({ broy }: { broy: number }) {
  return broy > 0 ? <span className="prod-varianti"> +{broy}</span> : null;
}

const KOLONA_SNIMKA = 'snimka';
const KOLONA_MARKA = 'brand';

/**
 * Колоните с отметка (Р172). Един списък за двете: редът тук е редът на
 * отметките в настройките и на колоните в таблицата. `visible` е
 * подразбирането, преди служителят да е избирал.
 *
 * „Продукт“ не е тук: ред без име не казва за кой продукт е.
 */
const KOLONI: (TableColumn<ProductListItem> & { visible: boolean })[] = [
  {
    key: KOLONA_SNIMKA,
    header: 'Изображение',
    visible: true,
    render: (red) =>
      red.mainImageMediaAssetId ? (
        <img
          className="prod-plochka"
          src={`/media/${red.mainImageMediaAssetId}/thumb`}
          alt=""
          width={40}
          height={40}
          loading="lazy"
        />
      ) : (
        // Квадратче на мястото на снимката: ред без изображение иначе
        // мести съседните колони и таблицата подскача.
        <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
      ),
  },
  {
    key: 'sku',
    header: 'Код',
    visible: true,
    render: (red) =>
      red.firstSku === null ? (
        '—'
      ) : (
        <>
          <Otryazan tekst={red.firstSku} />
          <Oshte broy={red.skuCount - 1} />
        </>
      ),
  },
  {
    key: PODREDBA_PRODUKTI.stock,
    header: 'Наличност',
    visible: true,
    sortable: true,
    align: 'right',
    render: (red) => (
      <span className={red.belowThreshold ? 'prod-nalichnost--nisko' : undefined}>
        {red.totalStock}
        {/* Броят варианти стои до наличността, а не в своя колона: „12 в 6
            варианта“ е едно изречение, което редакторът чете наведнъж. */}
        {red.variantCount > 1 && (
          <span className="prod-varianti"> в {red.variantCount} варианта</span>
        )}
      </span>
    ),
  },
  {
    key: PODREDBA_PRODUKTI.price,
    header: 'Цена',
    visible: true,
    sortable: true,
    align: 'right',
    render: (red) => cenoviObhvat(red),
  },
  {
    key: 'categoryName',
    header: 'Категория',
    visible: true,
    render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.categoryName}</span>,
  },
  {
    key: 'tags',
    header: 'Етикети',
    visible: true,
    render: (red) =>
      red.tagNames.length === 0 ? (
        '—'
      ) : (
        <span title={red.tagNames.join(', ')}>
          <span className="prod-otryazan">
            {red.tagNames.slice(0, ETIKETI_V_REDA).join(', ')}
          </span>
          <Oshte broy={red.tagNames.length - ETIKETI_V_REDA} />
        </span>
      ),
  },
  {
    key: PODREDBA_PRODUKTI.createdAt,
    header: 'Дата',
    visible: true,
    sortable: true,
    render: (red) => <span title={kogaPalno(red.createdAt)}>{kogaDen(red.createdAt)}</span>,
  },
  {
    key: 'seoStatus',
    header: 'SEO състояние',
    visible: true,
    render: (red) => imeNaSeoSastoyanie(red),
  },
  {
    key: KOLONA_MARKA,
    header: 'Марка',
    visible: true,
    render: (red) => <Otryazan tekst={red.brandName} />,
  },
  {
    key: 'kind',
    header: 'Тип',
    visible: true,
    render: (red) => (
      <abbr className="prod-vid" title={imeNaVidProdukt(red.kind)}>
        {bukvaNaVid(red.kind)}
      </abbr>
    ),
  },
  {
    key: PODREDBA_PRODUKTI.status,
    header: 'Състояние',
    visible: true,
    sortable: true,
    render: (red) => (
      <span className={`prod-sastoyanie prod-sastoyanie--${red.status.toLowerCase()}`}>
        {imeNaSastoyanie(red.status)}
      </span>
    ),
  },
  {
    key: 'seoTitle',
    header: 'SEO заглавие',
    visible: false,
    render: (red) => <Otryazan tekst={red.metaTitle || PO_SHABLON} />,
  },
  {
    key: 'seoDescription',
    header: 'SEO описание',
    visible: false,
    render: (red) => <Otryazan tekst={red.metaDescription || PO_SHABLON} />,
  },
];

const PODRAZBIRAN_IZGLED = podrazbiranIzgled(KOLONI, PRODUKTI_NA_STRANICA);

/** Името. Марката под него стои само докато няма своя колона. */
function kolonaProdukt(
  markataEVKolona: boolean,
  sastoyanieNaVrazkata: ProductLinkState,
): TableColumn<ProductListItem> {
  return {
    key: PODREDBA_PRODUKTI.name,
    header: 'Продукт',
    sortable: true,
    render: (red) => {
      const podImeto = (markataEVKolona ? [red.seriesName] : [red.brandName, red.seriesName])
        .filter(Boolean)
        .join(' · ');

      return (
        <span className="prod-ime">
          <Link
            to={`/produkti/${red.id}`}
            state={sastoyanieNaVrazkata}
            className="tabl__vrazka"
          >
            {red.name}
          </Link>
          {podImeto && <span className="prod-ime__red">{podImeto}</span>}
        </span>
      );
    },
  };
}

export function ProduktiPage() {
  const { hasRole, user } = useAuth();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const navigirai = useNavigate();
  const adres = useLocation();
  const vidNaNavigaciyata = useNavigationType();
  const [parametri] = useSearchParams();

  // Търсеното и състоянието са в адреса (Р175), останалото е в паметта.
  const { search: tarsene, status: sastoyanie } = prochetiAdresa(parametri, POZNATI_SASTOYANIYA);

  const [kategoriya, setKategoriya] = useState('');
  const [sPoddarvoto, setSPoddarvoto] = useState(true);
  const [marka, setMarka] = useState('');
  const [vid, setVid] = useState('');
  const [podPraga, setPodPraga] = useState(false);
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);
  const [izgled, setIzgled] = useIzgled('produkti', user?.id, PODRAZBIRAN_IZGLED);
  const [varnat, setVarnat] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [predishen, setPredishen] = useState({ klyuch: adres.key, tarsene, sastoyanie });

  // При рендирането, не в `useEffect`: той се изпълнява след първата заявка,
  // тоест тя тръгва със старата страница и старите филтри. Сравнява се ключът
  // на навигацията, защото клик върху вече избраното състояние не сменя адреса,
  // а трябва да изчисти филтрите.
  if (adres.key !== predishen.klyuch) {
    // „Назад“ не чисти: човекът се връща, не избира наново.
    const chisti = vidNaNavigaciyata !== 'POP' && adres.state?.resetFilters === true;

    setPredishen({ klyuch: adres.key, tarsene, sastoyanie });
    setVarnat(null);
    setProblem(null);

    if (chisti) {
      setKategoriya('');
      setSPoddarvoto(true);
      setMarka('');
      setVid('');
      setPodPraga(false);
    }

    if (chisti || tarsene !== predishen.tarsene || sastoyanie !== predishen.sastoyanie) {
      setPage(1);
    }
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: [
      'produkti',
      tarsene,
      kategoriya,
      sPoddarvoto,
      marka,
      vid,
      sastoyanie,
      podPraga,
      sort,
      desc,
      page,
      // Видимите колони ги няма тук нарочно: полетата им идват винаги и
      // отметката не праща заявка (Р172).
      izgled.pageSize,
    ],
    queryFn: () =>
      tarsiProdukti({
        search: tarsene,
        categoryId: kategoriya,
        includeSubcategories: sPoddarvoto,
        brandId: marka,
        tagId: '',
        kind: vid,
        status: sastoyanie,
        lowStock: podPraga ? 'true' : '',
        sort,
        desc,
        page,
        pageSize: izgled.pageSize,
      }),
    placeholderData: (predishni) => predishni,
  });

  // Не зависят от търсенето и филтрите. Ключът започва с „produkti“, за да се
  // обновят заедно със списъка след всеки запис.
  const { data: broyachi } = useQuery({
    queryKey: ['produkti', 'broyachi'],
    queryFn: vzemiBroyachite,
  });

  const varni = useVrashtane({
    onSuccess: (produkt) => {
      setProblem(null);
      setVarnat(produkt.name);
    },
    onError: (greshka) => {
      setVarnat(null);
      setProblem(opishiGreshka(greshka, 'Продуктът го няма.'));
    },
  });

  // Върнат ли е последният ред от последната страница, тя вече не съществува:
  // без това кошче с още сто продукта би казало, че е празно.
  if (data && !isPlaceholderData && data.total > 0 && page > data.pages) {
    setPage(data.pages);
  }

  // Дървото и марките се четат веднъж и стоят: двата падащи списъка се
  // отварят при всяко филтриране, а дървото е десетки възела.
  const { data: darvo } = useQuery({
    queryKey: ['kategorii', 'darvo'],
    queryFn: vzemiDarvoto,
    staleTime: 5 * 60 * 1000,
  });

  const { data: marki, isLoadingError: markiteGiNyama } = useQuery({
    queryKey: ['marki', 'spisak-za-filtar'],
    queryFn: () =>
      tarsiMarki({
        search: '',
        isActive: '',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: 200,
      }),
    staleTime: 5 * 60 * 1000,
  });

  /** Подредбата се сменя на сървъра; същият бутон втори път обръща посоката. */
  function podredi(klyuch: string) {
    if (klyuch === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(klyuch);
      setDesc(false);
    }

    setPage(1);
  }

  /** Към адрес на списъка. Същият адрес не става втори запис в историята. */
  function kamAdres(nov: string, state?: typeof BEZ_FILTRI) {
    navigirai(nov, { state, replace: nov === `${adres.pathname}${adres.search}` });
  }

  function pokazhiKolona(klyuch: string, vidima: boolean) {
    setIzgled({ ...izgled, columns: { ...izgled.columns, [klyuch]: vidima } });

    // Подредба по колона, която я няма, изглежда като объркан списък, а
    // бутонът, който я сменя, е скрит заедно с колоната.
    if (!vidima && klyuch === sort) {
      setSort(null);
      setDesc(false);
      setPage(1);
    }
  }

  function smeniBroya(pageSize: number) {
    setIzgled({ ...izgled, pageSize });
    setPage(1);
  }

  const columns: TableColumn<ProductListItem>[] = KOLONI.filter(
    (kolona) => izgled.columns[kolona.key],
  );

  // „Продукт“ стои след снимката, а без нея е първа.
  columns.splice(
    izgled.columns[KOLONA_SNIMKA] ? 1 : 0,
    0,
    kolonaProdukt(izgled.columns[KOLONA_MARKA] ?? false, {
      list: `${adres.pathname}${adres.search}`,
    }),
  );

  const redove = data?.items ?? [];

  // По реда, не по избраното състояние: докато новите редове пътуват, на екрана
  // стоят старите. Не е в `KOLONI` — там са колоните с отметка.
  if (mozheDaPishe && redove.some((red) => red.status === V_KOSHCHETO)) {
    columns.push({
      key: 'vrashtane',
      header: '',
      align: 'right',
      render: (red) =>
        red.status === V_KOSHCHETO && (
          <button
            type="button"
            className="tabl__butone"
            aria-label={`Върни ${red.name}`}
            disabled={varni.isPending && varni.variables === red.id}
            onClick={() => varni.mutate(red.id)}
          >
            Върни
          </button>
        ),
    });
  }

  const redoveNaDarvoto = darvo ? splesni(darvo) : [];
  const imaFiltri = kategoriya !== '' || marka !== '' || vid !== '' || podPraga;

  let prazno = {
    title: 'Няма продукти',
    hint: 'Изчисти филтрите или добави първия продукт.',
  };

  if (error) {
    prazno = {
      title: 'Списъкът не се зареди',
      hint: 'Опресни страницата. Ако пак не стане, провери дали API-то работи.',
    };
  } else if (isPending || isPlaceholderData) {
    // И при стар празен списък: „Няма продукти“ за дума, чийто отговор още
    // пътува, е невярно.
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (tarsene) {
    prazno = {
      title: `Няма продукти по „${tarsene}“.`,
      hint: 'Провери думата или изчисти търсенето и филтрите.',
    };
  } else if (sastoyanie === V_KOSHCHETO && !imaFiltri) {
    prazno = {
      title: 'Кошчето е празно',
      hint: 'Преместените тук продукти не се виждат в магазина и могат да се върнат.',
    };
  }

  return (
    <DataTablePage
      settings={
        <NastroykiNaIzgleda
          columns={KOLONI}
          view={izgled}
          pageSizeLabel="Брой продукти на страница"
          onColumnToggle={pokazhiKolona}
          onPageSizeChange={smeniBroya}
        />
      }
      title="Продукти"
      titleActions={
        mozheDaPishe && (
          <>
            <Link to="/produkti/nov" className="tabl__butone">
              Добавяне на нов продукт
            </Link>

            {/* Двата още не работят. `aria-disabled`, не `disabled`: такъв
                бутон не получава фокус и подсказката не стига до човек с
                клавиатура. */}
            <button type="button" className="tabl__butone" aria-disabled="true" title="Предстои">
              Импортиране
            </button>
            <button type="button" className="tabl__butone" aria-disabled="true" title="Предстои">
              Експортиране
            </button>
          </>
        )
      }
      statusBar={
        <div className="prod-red">
          <nav className="prod-red__sastoyaniya" aria-label="Продукти по състояние">
            {SASTOYANIYA_V_REDA.map(({ status, ime, broyach }) => (
              // Чисти и търсенето, и филтрите: иначе „Всички продукти (300)“
              // отваря двайсет реда и числото лъже.
              <Link
                key={ime}
                to={napishiAdresa({ search: '', status })}
                state={BEZ_FILTRI}
                className="prod-red__vrazka"
                aria-current={status === sastoyanie ? 'page' : undefined}
              >
                {ime}
                {broyachi && ` (${broyachi[broyach]})`}
              </Link>
            ))}
          </nav>

          <TarsachkaNaProdukti
            sort={sort}
            desc={desc}
            list={`${adres.pathname}${adres.search}`}
            onLoadAll={(duma) => kamAdres(napishiAdresa({ search: duma, status: '' }), BEZ_FILTRI)}
          />
        </div>
      }
      filters={
        <>
          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 230px', minWidth: 0 }}
            value={kategoriya}
            aria-label="Категория"
            onChange={(event) => {
              setKategoriya(event.target.value);
              setPage(1);
            }}
          >
            <option value="">Всички категории</option>
            {redoveNaDarvoto.map((red) => (
              <option key={red.vazel.id} value={red.vazel.id}>
                {/* Отстъпът показва нивото: „Lamy“ под „Писалки с перо“ е
                    различно от „Lamy“ като корен. */}
                {' '.repeat(red.roditeli.length * 2)}
                {red.vazel.name}
              </option>
            ))}
          </select>

          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 180px', minWidth: 0 }}
            value={marka}
            aria-label="Марка"
            onChange={(event) => {
              setMarka(event.target.value);
              setPage(1);
            }}
          >
            <option value="">{markiteGiNyama ? MARKITE_NE_SE_ZAREDIHA : 'Всички марки'}</option>
            {(marki?.items ?? []).map((edna) => (
              <option key={edna.id} value={edna.id}>
                {edna.name}
              </option>
            ))}
          </select>

          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 200px', minWidth: 0 }}
            value={vid}
            aria-label="Тип продукт"
            onChange={(event) => {
              setVid(event.target.value);
              setPage(1);
            }}
          >
            <option value="">Всички типове</option>
            {VIDOVE_PRODUKTI.map((edin) => (
              <option key={edin.kod} value={edin.kod}>
                {edin.etiket}
              </option>
            ))}
          </select>

          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 160px', minWidth: 0 }}
            // Кошчето не е в менюто, затова там то стои на „без филтър“.
            value={sastoyanie === V_KOSHCHETO ? '' : sastoyanie}
            aria-label="Състояние"
            onChange={(event) =>
              kamAdres(napishiAdresa({ search: tarsene, status: event.target.value }))
            }
          >
            <option value="">Всички състояния</option>
            {SASTOYANIYA_PRODUKTI.map((edno) => (
              <option key={edno.kod} value={edno.kod}>
                {edno.etiket}
              </option>
            ))}
          </select>

          <label className="prod-otmetka">
            <input
              type="checkbox"
              checked={sPoddarvoto}
              disabled={kategoriya === ''}
              onChange={(event) => {
                setSPoddarvoto(event.target.checked);
                setPage(1);
              }}
            />
            {/* Включено по подразбиране: филтър по „Писалки“, който не показва
                онова в „Писалки / Lamy“, лъже всеки път, когато дървото има
                повече от едно ниво. */}
            с подкатегориите
          </label>

          <label className="prod-otmetka">
            <input
              type="checkbox"
              checked={podPraga}
              onChange={(event) => {
                setPodPraga(event.target.checked);
                setPage(1);
              }}
            />
            под прага
          </label>
        </>
      }
      resultsNote={
        <>
          {tarsene && (
            <p className="prod-rezultati">
              Резултати за „{tarsene}“
              <button
                type="button"
                className="prod-rezultati__izchisti"
                onClick={() => kamAdres(napishiAdresa({ search: '', status: sastoyanie }))}
              >
                <span aria-hidden="true">✕</span> Изчисти
              </button>
            </p>
          )}

          {/* Празният елемент стои винаги: екранният четец чете промяна в
              област, която вече е била на страницата. */}
          <p className="prod-saobshtenie" role="status">
            {varnat !== null && `„${varnat}“ е върнат като чернова.`}
          </p>

          {problem && (
            <p className="forma__greshka" role="alert">
              {problem}
            </p>
          )}
        </>
      }
      columns={columns}
      rows={redove}
      rowId={(red) => red.id}
      sortKey={sort}
      sortAsc={!desc}
      onSort={podredi}
      selectable={false}
      // Числата под таблицата са на отговора, който се вижда: докато новата
      // страница пътува, старите редове стоят със своята големина.
      page={data?.page ?? page}
      pageSize={data?.pageSize ?? izgled.pageSize}
      total={data?.total ?? 0}
      onPageChange={setPage}
      emptyTitle={prazno.title}
      emptyHint={prazno.hint}
    />
  );
}
