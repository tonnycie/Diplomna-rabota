import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { kogaDen, kogaPalno } from '../api/audit';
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
  VIDOVE_PRODUKTI,
} from '../api/produkti';
import type { ProductListItem } from '../api/produkti';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { NastroykiNaIzgleda } from '../components/NastroykiNaIzgleda';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useIzgled } from '../hooks/useIzgled';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { podrazbiranIzgled } from '../izgledNaTablica';
import './Produkti.css';

/** Колко продукта има на страница, преди служителят да е избрал (Р172). */
const PRODUKTI_NA_STRANICA = 100;

/** Етикети в реда, преди „+N“. Останалите са в подсказката (Р172). */
const ETIKETI_V_REDA = 3;

const PARI = new Intl.NumberFormat('bg-BG', {
  style: 'currency',
  currency: 'BGN',
  maximumFractionDigits: 2,
});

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
    render: (red) => cenoviObhvat(red, PARI),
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
function kolonaProdukt(markataEVKolona: boolean): TableColumn<ProductListItem> {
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
          <Link to={`/produkti/${red.id}`} className="tabl__vrazka">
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

  const [search, setSearch] = useState('');
  const [kategoriya, setKategoriya] = useState('');
  const [sPoddarvoto, setSPoddarvoto] = useState(true);
  const [marka, setMarka] = useState('');
  const [vid, setVid] = useState('');
  const [sastoyanie, setSastoyanie] = useState('');
  const [podPraga, setPodPraga] = useState(false);
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);
  const [izgled, setIzgled] = useIzgled('produkti', user?.id, PODRAZBIRAN_IZGLED);

  const otlozhenoTarsene = useOtlozheno(search);

  const { data, isPending, error } = useQuery({
    queryKey: [
      'produkti',
      otlozhenoTarsene,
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
        search: otlozhenoTarsene,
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
    kolonaProdukt(izgled.columns[KOLONA_MARKA] ?? false),
  );

  const redoveNaDarvoto = darvo ? splesni(darvo) : [];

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
      description="Чернова, докато не е пълен: правните полета и цената са условие за публикуване, не проверка след него."
      primaryAction={
        mozheDaPishe && (
          <Link to="/produkti/nov" className="tabl__butone">
            Нов продукт
          </Link>
        )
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
            value={sastoyanie}
            aria-label="Състояние"
            onChange={(event) => {
              setSastoyanie(event.target.value);
              setPage(1);
            }}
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
      search={search}
      onSearchChange={(stoynost) => {
        setSearch(stoynost);
        setPage(1);
      }}
      searchPlaceholder="Търси по име, адрес или артикулен номер…"
      columns={columns}
      rows={data?.items ?? []}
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
      emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма продукти'}
      emptyHint={
        error
          ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
          : 'Изчисти филтрите или добави първия продукт.'
      }
    />
  );
}
