import { useEffect, useRef, useState } from 'react';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { kogaTochno } from '../api/porachki';
import {
  IMENA_NA_DVIZHENIYA,
  korigiray,
  otpishi,
  vzemiDvizheniya,
  vzemiSklada,
} from '../api/sklad';
import type { StockRow } from '../api/sklad';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';

import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';
import './Porachki.css';

const GOLEMINA = 50;

export function SkladPage() {
  const opashka = useQueryClient();

  const [tarsene, setTarsene] = useState('');
  const [igla, setIgla] = useState('');
  const [filtar, setFiltar] = useState<'' | 'low' | 'out'>('');
  const [stranica, setStranica] = useState(1);
  const [problem, setProblem] = useState<string | null>(null);
  const [dialog, setDialog] = useState<{ red: StockRow; vid: 'korekciya' | 'otpisvane' } | null>(
    null,
  );
  const [istoriya, setIstoriya] = useState<StockRow | null>(null);

  useEffect(() => {
    const chasovnik = window.setTimeout(() => {
      setIgla(tarsene.trim());
      setStranica(1);
    }, 300);

    return () => window.clearTimeout(chasovnik);
  }, [tarsene]);

  const { data, isPending, error } = useQuery({
    queryKey: ['sklad', igla, filtar, stranica],
    queryFn: () =>
      vzemiSklada({
        q: igla || undefined,
        lowStock: filtar === 'low',
        outOfStock: filtar === 'out',
        page: stranica,
        pageSize: GOLEMINA,
      }),
    placeholderData: keepPreviousData,
  });

  const columns: TableColumn<StockRow>[] = [
    {
      key: 'product',
      header: 'Продукт',
      render: (red) => (
        <div>
          <div>{red.productName}</div>
          {red.variantLabel !== null && <div className="por-sp__drebno">{red.variantLabel}</div>}
        </div>
      ),
    },
    {
      key: 'sku',
      header: 'Артикулен номер',
      render: (red) => red.sku ?? <span className="por-sp__drebno">няма</span>,
    },
    {
      key: 'stock',
      header: 'Наличност',
      align: 'right',
      render: (red) => <strong>{red.stock}</strong>,
    },
    {
      key: 'threshold',
      header: 'Праг',
      align: 'right',
      render: (red) =>
        red.lowStockThreshold === null ? (
          // Вариант без праг НЕ се следи (Р150) — и това се казва, вместо да
          // се показва нула, която изглежда като праг.
          <span className="por-sp__drebno">не се следи</span>
        ) : (
          red.lowStockThreshold
        ),
    },
    {
      key: 'state',
      header: 'Състояние',
      render: (red) => <SkladZnak red={red} />,
    },
    {
      key: 'deystviya',
      header: '',
      align: 'right',
      render: (red) => (
        <>
          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => setDialog({ red, vid: 'korekciya' })}
          >
            Коригирай
          </button>{' '}
          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => setDialog({ red, vid: 'otpisvane' })}
          >
            Отпиши
          </button>{' '}
          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => setIstoriya(red)}
          >
            Движения
          </button>
        </>
      ),
    },
  ];

  return (
    <>
      {problem && (
        <p className="por-deyst__problem" role="alert">
          {problem}
        </p>
      )}

      <DataTablePage
        title="Склад"
        description="Наличността по вариант. Всяко число тук може да бъде обяснено с ред от книгата на движенията — затова корекцията иска причина."
        filters={
          <select
            className="por-sp__filtar"
            aria-label="Кои варианти да се показват"
            value={filtar}
            onChange={(sabitie) => {
              setFiltar(sabitie.target.value as '' | 'low' | 'out');
              setStranica(1);
            }}
          >
            <option value="">Всички варианти</option>
            <option value="low">Под прага</option>
            <option value="out">Изчерпани</option>
          </select>
        }
        search={tarsene}
        onSearchChange={setTarsene}
        searchPlaceholder="Продукт или артикулен номер…"
        columns={columns}
        rows={data?.items ?? []}
        rowId={(red) => red.productVariantId}
        sortKey={null}
        sortAsc={false}
        onSort={() => undefined}
        selectable={false}
        page={data?.page ?? stranica}
        pageSize={data?.pageSize ?? GOLEMINA}
        total={data?.total ?? 0}
        onPageChange={setStranica}
        emptyTitle={
          error ? 'Складът не се зареди' : isPending ? 'Зареждане…' : 'Няма такива варианти'
        }
        emptyHint={
          error
            ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
            : 'Промени търсенето или филтъра.'
        }
      />

      {dialog !== null && (
        <DvizhenieDialog
          red={dialog.red}
          vid={dialog.vid}
          onOtkaz={() => setDialog(null)}
          onGotovo={() => {
            setDialog(null);
            setProblem(null);
            void opashka.invalidateQueries({ queryKey: ['sklad'] });
          }}
          onProblem={setProblem}
        />
      )}

      {istoriya !== null && (
        <IstoriyaDialog red={istoriya} onZatvori={() => setIstoriya(null)} />
      )}
    </>
  );
}

/**
 * Състоянието на наличността — три думи, не число.
 *
 * „12“ не казва нищо без прага до него; „на привършване“ казва всичко, което
 * търговецът търси, докато превърта списъка.
 */
function SkladZnak({ red }: { red: StockRow }) {
  if (red.izcherpan) {
    return (
      <span className="por-znak por-znak--spryana">
        <span className="por-znak__tochka" aria-hidden="true" />
        изчерпан
      </span>
    );
  }

  if (red.podPraga) {
    return (
      <span className="por-znak por-znak--nova">
        <span className="por-znak__tochka" aria-hidden="true" />
        на привършване
      </span>
    );
  }

  return (
    <span className="por-znak por-znak--gotova">
      <span className="por-znak__tochka" aria-hidden="true" />
      наличен
    </span>
  );
}

/**
 * Диалогът за ръчно движение.
 *
 * Корекцията иска ЖЕЛАНАТА наличност (Р144): човек, който брои склада, знае
 * колко е преброил, не колко е разликата. Отписването иска брой — то е друг
 * въпрос: „стоката я няма“, не „сбъркали сме броенето“.
 *
 * И двете искат ПРИЧИНА. Причина, която не е задължителна, не се попълва — а
 * корекция без причина е загадка след месец.
 */
function DvizhenieDialog({
  red,
  vid,
  onOtkaz,
  onGotovo,
  onProblem,
}: {
  red: StockRow;
  vid: 'korekciya' | 'otpisvane';
  onOtkaz: () => void;
  onGotovo: () => void;
  onProblem: (tekst: string) => void;
}) {
  const [chislo, setChislo] = useState(vid === 'korekciya' ? red.stock : 1);
  const [prichina, setPrichina] = useState('');

  const zapis = useMutation({
    mutationFn: () =>
      vid === 'korekciya'
        ? korigiray(red.productVariantId, chislo, prichina.trim())
        : otpishi(red.productVariantId, chislo, prichina.trim()),
    onSuccess: onGotovo,
    onError: (greshka) => {
      onProblem(opishiGreshka(greshka));
      onOtkaz();
    },
  });

  const dialogRef = useRef<HTMLDialogElement>(null);

  // `<dialog>` + `showModal()` дава капан за фокуса, затъмнен фон и затваряне
  // с Esc наготово — същото като при купоните. Обикновен `div` изглежда като
  // диалог само докато някой не натисне Tab.
  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const imeto =
    red.variantLabel === null ? red.productName : `${red.productName} · ${red.variantLabel}`;

  return (
    <dialog className="taks-forma__dialog" ref={dialogRef} onClose={onOtkaz} aria-label={imeto}>
      <div>
        <h2 className="forma__zaglavie">
          {vid === 'korekciya' ? 'Корекция на наличността' : 'Отписване'}
        </h2>

        <p className="forma__opisanie">
          {imeto} — сега {red.stock} бр.
        </p>

        <label className="forma__pole">
          <span className="forma__etiket">
            {vid === 'korekciya' ? 'Преброена наличност' : 'Колко бройки се отписват'}
          </span>
          <input
            type="number"
            className="forma__vhod"
            min={vid === 'korekciya' ? 0 : 1}
            value={chislo}
            onChange={(sabitie) => setChislo(Number(sabitie.target.value))}
          />
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Причина</span>
          <input
            type="text"
            className="forma__vhod"
            value={prichina}
            placeholder={
              vid === 'korekciya' ? 'Преброено в склада' : 'Повредена опаковка'
            }
            onChange={(sabitie) => setPrichina(sabitie.target.value)}
          />
          <span className="forma__pomosht">
            Причината влиза в книгата завинаги — пиши я така, както ще я четеш
            след година.
          </span>
        </label>

        <div className="por-deyst">
          <button
            type="button"
            className="forma__but"
            disabled={zapis.isPending || prichina.trim() === ''}
            onClick={() => zapis.mutate()}
          >
            Запиши
          </button>

          <button type="button" className="forma__but forma__but--tih" onClick={onOtkaz}>
            Откажи
          </button>
        </div>
      </div>
    </dialog>
  );
}

/** Историята на ЕДИН вариант — книгата, прочетена отзад напред. */
function IstoriyaDialog({ red, onZatvori }: { red: StockRow; onZatvori: () => void }) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const { data, isPending, error } = useQuery({
    queryKey: ['dvizheniya', red.productVariantId],
    queryFn: () => vzemiDvizheniya(red.productVariantId),
  });

  const imeto =
    red.variantLabel === null ? red.productName : `${red.productName} · ${red.variantLabel}`;

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onClose={onZatvori}
      aria-label={`Движения — ${imeto}`}
    >
      <div>
        <h2 className="forma__zaglavie">Движения</h2>
        <p className="forma__opisanie">{imeto}</p>

        {isPending && <p className="por-sp__drebno">Зареждане…</p>}

        {error && (
          <p className="por-deyst__problem" role="alert">
            {opishiGreshka(error)}
          </p>
        )}

        {data !== undefined && data.length === 0 && (
          <p className="por-sp__drebno">Няма движения по този вариант.</p>
        )}

        {data !== undefined && data.length > 0 && (
          <table className="por-det__redove">
            <thead>
              <tr>
                <th>Какво</th>
                <th>Защо</th>
                <th className="por-det__dyasno">Промяна</th>
                <th className="por-det__dyasno">След</th>
              </tr>
            </thead>
            <tbody>
              {data.map((dvizhenie) => (
                <tr key={dvizhenie.id}>
                  <td>
                    <div>{IMENA_NA_DVIZHENIYA[dvizhenie.kind] ?? dvizhenie.kind}</div>
                    <div className="por-sp__drebno">{kogaTochno(dvizhenie.createdAt)}</div>
                  </td>
                  <td>
                    {dvizhenie.orderNumber !== null && <div>{dvizhenie.orderNumber}</div>}
                    {dvizhenie.reason !== null && (
                      <div className="por-sp__drebno">{dvizhenie.reason}</div>
                    )}
                    {dvizhenie.userEmail !== null && (
                      <div className="por-sp__drebno">{dvizhenie.userEmail}</div>
                    )}
                  </td>
                  <td className="por-det__dyasno">
                    {dvizhenie.quantity > 0 ? `+${dvizhenie.quantity}` : dvizhenie.quantity}
                  </td>
                  <td className="por-det__dyasno">{dvizhenie.stockAfter}</td>
                </tr>
              ))}
            </tbody>
          </table>
        )}

        <div className="por-deyst">
          <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
            Затвори
          </button>
        </div>
      </div>
    </dialog>
  );
}
