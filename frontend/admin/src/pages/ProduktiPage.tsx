import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { splesni, vzemiDarvoto } from '../api/kategorii';
import { MARKITE_NE_SE_ZAREDIHA, tarsiMarki } from '../api/marki';
import {
  bukvaNaVid,
  cenoviObhvat,
  imeNaSastoyanie,
  imeNaVidProdukt,
  PODREDBA_PRODUKTI,
  SASTOYANIYA_PRODUKTI,
  tarsiProdukti,
  VIDOVE_PRODUKTI,
} from '../api/produkti';
import type { ProductListItem } from '../api/produkti';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';
import './Produkti.css';

const PAGE_SIZE = 25;

const PARI = new Intl.NumberFormat('bg-BG', {
  style: 'currency',
  currency: 'BGN',
  maximumFractionDigits: 2,
});

export function ProduktiPage() {
  const { hasRole } = useAuth();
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
        pageSize: PAGE_SIZE,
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

  const columns: TableColumn<ProductListItem>[] = [
    {
      key: 'snimka',
      header: '',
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
      key: PODREDBA_PRODUKTI.name,
      header: 'Продукт',
      sortable: true,
      render: (red) => (
        <span className="prod-ime">
          <Link to={`/produkti/${red.id}`} className="tabl__vrazka">
            {red.name}
          </Link>
          <span className="prod-ime__red">
            {red.brandName}
            {red.seriesName ? ` · ${red.seriesName}` : ''}
          </span>
        </span>
      ),
    },
    {
      key: 'kind',
      header: 'Тип',
      render: (red) => (
        <abbr className="prod-vid" title={imeNaVidProdukt(red.kind)}>
          {bukvaNaVid(red.kind)}
        </abbr>
      ),
    },
    {
      key: 'categoryName',
      header: 'Категория',
      render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.categoryName}</span>,
    },
    {
      key: PODREDBA_PRODUKTI.price,
      header: 'Цена',
      sortable: true,
      align: 'right',
      render: (red) => cenoviObhvat(red, PARI),
    },
    {
      key: PODREDBA_PRODUKTI.stock,
      header: 'Наличност',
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
      key: PODREDBA_PRODUKTI.status,
      header: 'Състояние',
      sortable: true,
      render: (red) => (
        <span className={`prod-sastoyanie prod-sastoyanie--${red.status.toLowerCase()}`}>
          {imeNaSastoyanie(red.status)}
        </span>
      ),
    },
  ];

  const redoveNaDarvoto = darvo ? splesni(darvo) : [];

  return (
    <DataTablePage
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
      page={data?.page ?? page}
      pageSize={PAGE_SIZE}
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
