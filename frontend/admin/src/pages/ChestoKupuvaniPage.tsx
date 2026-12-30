import { useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { BANDAL_SASTOYANIYA, iztriyBandal, vzemiBandali } from '../api/bandali';
import type { BundleListItem, BundleProductRef } from '../api/bandali';
import { opishiGreshka } from '../api/greshki';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { denZaHora } from '../denZaHora';
import { useOtlozheno } from '../hooks/useOtlozheno';

// Редът с действията при посочване (Р179) е стилът от таблиците на
// продуктите/категориите/марките — същият лист, без близнак.
import './Produkti.css';
import './ChestoKupuvani.css';

const PAGE_SIZE = 25;

/**
 * Списъчна колона с имена: броят отпред, имената на един ред — „3 — Писалка,
 * Пълнител, Мастило“. Дългото се отрязва с многоточие от CSS, а пълният
 * списък стои в подсказката.
 */
function BroySImena({ spisak }: { spisak: BundleProductRef[] }) {
  if (spisak.length === 0) {
    return <span className="chk-prazno">—</span>;
  }

  const imena = spisak.map((produkt) => produkt.name).join(', ');

  return (
    <span className="chk-spisak" title={imena}>
      {spisak.length} — {imena}
    </span>
  );
}

/**
 * Мениджърът на бъндълите „Често купувани заедно“ (Р218, И1–И2): списъкът с
 * лентата на състоянията, търсене по заглавие, двете подредби и „Изтрий“ с
 * въпрос. Колоните са си разширени — „Настройки на изгледа“ за този екран
 * няма (И2).
 */
export function ChestoKupuvaniPage() {
  const kesh = useQueryClient();

  const [tarsene, setTarsene] = useState('');
  const [sastoyanie, setSastoyanie] = useState('');
  const [sort, setSort] = useState('date');
  const [desc, setDesc] = useState(true);
  const [page, setPage] = useState(1);
  const [zaIztrivane, setZaIztrivane] = useState<BundleListItem | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const otlozhenoTarsene = useOtlozheno(tarsene);

  const { data, isPending, error } = useQuery({
    // Префиксът „bandali“ е общ за мениджъра: попъпът „Редактирай“ в таба
    // обезсилва по него, за да не показва този екран старото заглавие.
    queryKey: ['bandali', 'spisak', otlozhenoTarsene, sastoyanie, sort, desc, page],
    queryFn: () =>
      vzemiBandali({
        search: otlozhenoTarsene,
        status: sastoyanie,
        sort,
        desc,
        page,
        pageSize: PAGE_SIZE,
      }),
    placeholderData: (predishni) => predishni,
  });

  const iztrivane = useMutation({
    mutationFn: (id: string) => iztriyBandal(id),
    onSuccess: () => {
      setProblem(null);
      setZaIztrivane(null);

      // По префикс, не точка по точка: бъндълът се вижда в списъка, в `all`
      // на попъпа и в таба на всеки продукт, който го съдържаше.
      void kesh.invalidateQueries({ queryKey: ['bandali'] });
      void kesh.invalidateQueries({ queryKey: ['produkt-bandali'] });
    },
    onError: (greshka) => {
      setZaIztrivane(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  /** Същият бутон втори път обръща посоката, както при марките. */
  function podredi(klyuch: string) {
    if (klyuch === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(klyuch);

      // Подразбирането на полето: датата отзад напред, заглавието по азбучен ред.
      setDesc(klyuch === 'date');
    }

    setPage(1);
  }

  const broyachi = data?.counts;

  const tabove = [
    { status: '', ime: 'Всички', broy: broyachi?.all },
    { status: BANDAL_SASTOYANIYA.publikuvan, ime: 'Публикувани', broy: broyachi?.published },
    { status: BANDAL_SASTOYANIYA.chernova, ime: 'Чернови', broy: broyachi?.draft },
  ];

  const columns: TableColumn<BundleListItem>[] = [
    {
      key: 'title',
      header: 'Заглавие',
      sortable: true,
      render: (bandal) => (
        <div className="prod-ime">
          <span>
            <Link to={`/chesto-kupuvani/${bandal.id}`} className="tabl__vrazka">
              <strong>{bandal.title}</strong>
            </Link>
            {bandal.status === BANDAL_SASTOYANIYA.chernova && (
              <span className="chk-chernova"> — Чернова</span>
            )}
          </span>

          {/* Редът с действията, видим при посочване и с Tab (Р179), както
              при категориите и марките. */}
          <div className="prod-deystviya">
            <Link
              to={`/chesto-kupuvani/${bandal.id}`}
              aria-label={`Редактиране: ${bandal.title}`}
            >
              Редактиране
            </Link>

            <button
              type="button"
              className="prod-deystviya__opasno"
              aria-label={`Изтриване: ${bandal.title}`}
              onClick={() => setZaIztrivane(bandal)}
            >
              Изтриване
            </button>
          </div>
        </div>
      ),
    },
    {
      key: 'includes',
      header: 'Бъндълът включва',
      render: (bandal) => <BroySImena spisak={bandal.includes} />,
    },
    {
      key: 'containing',
      header: 'Закачен към',
      render: (bandal) => <BroySImena spisak={bandal.containing} />,
    },
    {
      key: 'discount',
      header: 'Намаление',
      align: 'right',
      render: (bandal) =>
        bandal.primaryDiscountPercent === 0 ? (
          <span className="chk-prazno">—</span>
        ) : (
          `${bandal.primaryDiscountPercent} %`
        ),
    },
    {
      key: 'date',
      header: 'Дата',
      sortable: true,
      align: 'right',
      render: (bandal) => denZaHora(bandal.createdAt.slice(0, 10)),
    },
  ];

  return (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <DataTablePage
        title="Често купувани заедно"
        description="Глобални бъндъли: правиш бъндъла веднъж, после го закачаш към много продукти от таба „Често купувани“."
        primaryAction={
          <Link to="/chesto-kupuvani/nov" className="tabl__butone">
            Добави нов
          </Link>
        }
        statusBar={
          <nav className="chk-lenta" aria-label="Бъндъли по състояние">
            {tabove.map((tab) => (
              <button
                key={tab.ime}
                type="button"
                className="chk-vrazka"
                aria-current={tab.status === sastoyanie ? 'page' : undefined}
                onClick={() => {
                  setSastoyanie(tab.status);
                  setPage(1);
                }}
              >
                {tab.ime}
                {tab.broy !== undefined && ` (${tab.broy})`}
              </button>
            ))}
          </nav>
        }
        search={tarsene}
        onSearchChange={(stoynost) => {
          setTarsene(stoynost);
          setPage(1);
        }}
        searchPlaceholder="Търси по заглавие…"
        columns={columns}
        rows={data?.items ?? []}
        rowId={(bandal) => bandal.id}
        sortKey={sort}
        sortAsc={!desc}
        onSort={podredi}
        selectable={false}
        page={page}
        pageSize={PAGE_SIZE}
        total={data?.total ?? 0}
        onPageChange={setPage}
        emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма бъндъли.'}
        emptyHint={
          error
            ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
            : 'Добави първия с „Добави нов“.'
        }
      />

      {zaIztrivane !== null && (
        <Vapros
          title="Изтриване на бъндъл"
          text={`Да изтрия ли „${zaIztrivane.title}“? Бъндълът ще изчезне и от продуктите, които го съдържат. Връщане няма.`}
          confirmLabel="Изтрий"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate(zaIztrivane.id)}
          onClose={() => setZaIztrivane(null)}
        />
      )}
    </>
  );
}
