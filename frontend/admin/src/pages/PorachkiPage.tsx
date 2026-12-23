import { useEffect, useState } from 'react';
import { useNavigate } from 'react-router';
import { keepPreviousData, useQuery } from '@tanstack/react-query';

import {
  CVYAT_NA_SASTOYANIE,
  IMENA_NA_PLASHTANIYA,
  IMENA_NA_SASTOYANIYA,
  PLASHTANIYA,
  SASTOYANIYA,
  kogaTochno,
  pari,
  vzemiPorachki,
} from '../api/porachki';
import type { OrderRow } from '../api/porachki';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';

import '../components/templates/FormPage.css';
import './Porachki.css';

const GOLEMINA = 25;

export function PorachkiPage() {
  const kam = useNavigate();

  const [tarsene, setTarsene] = useState('');
  const [igla, setIgla] = useState('');
  const [sastoyanie, setSastoyanie] = useState('');
  const [plashtane, setPlashtane] = useState('');
  const [ot, setOt] = useState('');
  const [doKoga, setDoKoga] = useState('');
  const [stranica, setStranica] = useState(1);

  // Търсенето е НА СЪРВЪРА: поръчките растат с всеки ден, а четирите полета
  // (номер, имейл, име, телефон) не се претърсват в паметта на браузъра.
  // Изчакването от 300 ms пази заявка на всяка буква.
  useEffect(() => {
    const chasovnik = window.setTimeout(() => {
      setIgla(tarsene.trim());
      setStranica(1);
    }, 300);

    return () => window.clearTimeout(chasovnik);
  }, [tarsene]);

  const { data, isPending, error } = useQuery({
    queryKey: ['porachki', igla, sastoyanie, plashtane, ot, doKoga, stranica],
    queryFn: () =>
      vzemiPorachki({
        q: igla || undefined,
        status: sastoyanie || undefined,
        paymentState: plashtane || undefined,
        from: ot || undefined,
        to: doKoga || undefined,
        page: stranica,
        pageSize: GOLEMINA,
      }),
    // Старата страница остава на екрана, докато новата пътува: таблица, която
    // мига в празно при всяка смяна на филтър, кара човека да мисли, че е
    // счупил нещо.
    placeholderData: keepPreviousData,
  });

  const columns: TableColumn<OrderRow>[] = [
    {
      key: 'number',
      header: 'Номер',
      render: (red) => (
        <div>
          <strong>{red.number}</strong>
          <div className="por-sp__drebno">{kogaTochno(red.createdAt)}</div>
        </div>
      ),
    },
    {
      key: 'customer',
      header: 'Клиент',
      render: (red) => (
        <div>
          <div>{red.customerName}</div>
          <div className="por-sp__drebno">{red.email}</div>
        </div>
      ),
    },
    {
      key: 'status',
      header: 'Състояние',
      render: (red) => <Znak sastoyanie={red.status} />,
    },
    {
      key: 'payment',
      header: 'Плащане',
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
      align: 'right',
      render: (red) => red.items,
    },
    {
      key: 'total',
      header: 'Сума',
      align: 'right',
      render: (red) => <strong>{pari(red.total)}</strong>,
    },
    {
      key: 'deystviya',
      header: '',
      align: 'right',
      render: (red) => (
        <button
          type="button"
          className="forma__but forma__but--tih"
          onClick={() => kam(`/porachki/${red.id}`)}
        >
          Отвори
        </button>
      ),
    },
  ];

  return (
    <DataTablePage
      title="Поръчки"
      description="Търсенето минава през номер, имейл, име и телефон наведнъж: човекът на телефона има едно нещо в ръцете си и не знае в кое поле да го търси."
      filters={
        <>
          <select
            className="por-sp__filtar"
            aria-label="Състояние на поръчката"
            value={sastoyanie}
            onChange={(sabitie) => {
              setSastoyanie(sabitie.target.value);
              setStranica(1);
            }}
          >
            <option value="">Всички състояния</option>
            {Object.values(SASTOYANIYA).map((stoynost) => (
              <option key={stoynost} value={stoynost}>
                {IMENA_NA_SASTOYANIYA[stoynost]}
              </option>
            ))}
          </select>

          <select
            className="por-sp__filtar"
            aria-label="Състояние на плащането"
            value={plashtane}
            onChange={(sabitie) => {
              setPlashtane(sabitie.target.value);
              setStranica(1);
            }}
          >
            <option value="">Всяко плащане</option>
            {Object.values(PLASHTANIYA).map((stoynost) => (
              <option key={stoynost} value={stoynost}>
                {IMENA_NA_PLASHTANIYA[stoynost]}
              </option>
            ))}
          </select>

          <label className="por-sp__period">
            <span className="sr">Поръчки от дата</span>
            <input
              type="date"
              className="por-sp__filtar"
              value={ot}
              max={doKoga || undefined}
              onChange={(sabitie) => {
                setOt(sabitie.target.value);
                setStranica(1);
              }}
            />
          </label>

          <label className="por-sp__period">
            <span className="sr">Поръчки до дата</span>
            <input
              type="date"
              className="por-sp__filtar"
              value={doKoga}
              min={ot || undefined}
              onChange={(sabitie) => {
                setDoKoga(sabitie.target.value);
                setStranica(1);
              }}
            />
          </label>
        </>
      }
      search={tarsene}
      onSearchChange={setTarsene}
      searchPlaceholder="Номер, имейл, име или телефон…"
      columns={columns}
      rows={data?.items ?? []}
      rowId={(red) => red.id}
      sortKey={null}
      sortAsc={false}
      onSort={() => undefined}
      selectable={false}
      page={data?.page ?? stranica}
      pageSize={data?.pageSize ?? GOLEMINA}
      total={data?.total ?? 0}
      onPageChange={setStranica}
      emptyTitle={
        error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма такива поръчки'
      }
      emptyHint={
        error
          ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
          : 'Промени търсенето или филтрите.'
      }
    />
  );
}

/**
 * Състоянието е ЦВЕТЕН ЗНАК, не дума в сиво.
 *
 * Търговец, който гледа трийсет реда, намира спешните по цвят и чете само тях.
 * Думата остава до знака: цвят без дума е загадка за човек, който вижда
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
