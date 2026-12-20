import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaPalno } from '../api/audit';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import {
  iztriyPrenasochvane,
  prichinaPaleno,
  sazdayPrenasochvane,
  tarsiPrenasochvaniya,
} from '../api/prenasochvaniya';
import type { Prenasochvane } from '../api/prenasochvaniya';
import { Pole } from '../components/Pole';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';

// ЕТАП 11: двата чужди листа липсваха от Етап 6 насам.
//
// Диалогът носи `taks-forma__dialog`, а полетата му — `forma__*` от `Pole`.
// Нито един от двата класа не живее в `Nastroyki.css`, затова екранът
// изглеждаше цял само когато човек идваше от друг екран, който вече е заредил
// листа: Vite дели CSS-а по откъси, и откъсът на този маршрут не носеше нито
// единия.
//
// Намери се с очи при проверката на Етап 11, не с тест: екранът отваряше
// диалога и записваше — счупено беше само оформлението.
import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';

import './Nastroyki.css';

const PAGE_SIZE = 25;

export function PrenasochvaniyaPage() {
  const opashka = useQueryClient();

  const [search, setSearch] = useState('');
  const [manual, setManual] = useState('');
  const [page, setPage] = useState(1);
  const [otvoren, setOtvoren] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);

  const otlozhenoTarsene = useOtlozheno(search);

  const { data, isPending, error } = useQuery({
    queryKey: ['prenasochvaniya', otlozhenoTarsene, manual, page],
    queryFn: () =>
      tarsiPrenasochvaniya({
        search: otlozhenoTarsene,
        manual,
        page,
        pageSize: PAGE_SIZE,
      }),
    placeholderData: (predishni) => predishni,
  });

  const iztrivane = useMutation({
    mutationFn: (id: string) => iztriyPrenasochvane(id),
    onSuccess: () => {
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['prenasochvaniya'] });
    },
    onError: (greshka) => {
      setProblem(opishiGreshka(greshka, 'Редът го няма — някой го е изтрил междувременно.'));
    },
  });

  function iztriy(red: Prenasochvane) {
    const vapros = red.manual
      ? `Да изтрия ли ръчния ред от „${red.fromPath}“? Няма да се върне сам.`
      : `Да изтрия ли реда от „${red.fromPath}“? Ще се върне при следваща смяна на адрес.`;

    if (window.confirm(vapros)) {
      iztrivane.mutate(red.id);
    }
  }

  const columns: TableColumn<Prenasochvane>[] = [
    {
      key: 'fromPath',
      header: 'От',
      render: (red) => <span className="tabl__vrazka">{red.fromPath}</span>,
    },
    {
      key: 'toPath',
      header: 'Към',
      render: (red) => (
        <a href={red.toPath} target="_blank" rel="noreferrer">
          {red.toPath}
        </a>
      ),
    },
    {
      key: 'statusCode',
      header: 'Код',
      render: (red) => red.statusCode,
    },
    {
      key: 'reason',
      header: 'Откъде',
      render: (red) => (
        <span style={{ color: 'var(--ink2)' }}>{prichinaPaleno(red.reason)}</span>
      ),
    },
    {
      key: 'createdAt',
      header: 'Създаден',
      align: 'right',
      render: (red) => kogaPalno(red.createdAt),
    },
    {
      key: 'deystviya',
      header: '',
      align: 'right',
      render: (red) => (
        <button
          type="button"
          className="forma__but forma__but--tih"
          disabled={iztrivane.isPending}
          onClick={() => iztriy(red)}
        >
          Изтрий
        </button>
      ),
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
        title="Пренасочвания"
        description="Старите адреси и къде отиват. Магазинът пише ред при всяка смяна на адрес, за да не остане 404; пренесен сайт си носи своите на ръка."
        primaryAction={
          <button type="button" className="tabl__butone" onClick={() => setOtvoren(true)}>
            Ново пренасочване
          </button>
        }
        filters={
          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 190px', minWidth: 0 }}
            value={manual}
            aria-label="Откъде е редът"
            onChange={(event) => {
              setManual(event.target.value);
              setPage(1);
            }}
          >
            <option value="">Ръчни и автоматични</option>
            <option value="true">Само ръчните</option>
            <option value="false">Само автоматичните</option>
          </select>
        }
        search={search}
        onSearchChange={(stoynost) => {
          setSearch(stoynost);
          setPage(1);
        }}
        searchPlaceholder="Търси в двата адреса…"
        columns={columns}
        rows={data?.items ?? []}
        rowId={(red) => red.id}
        sortKey={null}
        sortAsc={false}
        onSort={() => undefined}
        selectable={false}
        page={data?.page ?? page}
        pageSize={PAGE_SIZE}
        total={data?.total ?? 0}
        onPageChange={setPage}
        emptyTitle={
          error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма пренасочвания'
        }
        emptyHint={
          error
            ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
            : 'Редовете се появяват сами при смяна на адрес. Ръчен ред се добавя с бутона горе.'
        }
      />

      <PrenasochvaneDialog
        otvoren={otvoren}
        onZatvori={() => setOtvoren(false)}
        onZapisano={() => {
          setOtvoren(false);
          void opashka.invalidateQueries({ queryKey: ['prenasochvaniya'] });
        }}
      />
    </>
  );
}

interface DialogProps {
  otvoren: boolean;
  onZatvori: () => void;
  onZapisano: () => void;
}

const PRAZNO = { fromPath: '', toPath: '', statusCode: '301' };

/**
 * Ръчният ред. Диалогът, а не отделен екран: един ред е два адреса и един
 * код, а човекът е дошъл със списък, който ще въвежда един след друг.
 */
function PrenasochvaneDialog({ otvoren, onZatvori, onZapisano }: DialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [stoynosti, setStoynosti] = useState(PRAZNO);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  // <dialog> дава капан за фокуса и затваряне с Esc наготово.
  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  // Чист лист при всяко отваряне: иначе последният ред остава в полетата и
  // изглежда, че диалогът предлага да го създаде пак.
  useEffect(() => {
    if (otvoren) {
      setStoynosti(PRAZNO);
      setPoPoleta({});
      setProblem(null);
    }
  }, [otvoren]);

  const zapis = useMutation({
    mutationFn: () =>
      sazdayPrenasochvane({
        fromPath: stoynosti.fromPath.trim(),
        toPath: stoynosti.toPath.trim(),
        statusCode: Number(stoynosti.statusCode),
      }),
    onSuccess: () => {
      onZapisano();
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka));
    },
  });

  function postavi(chast: Partial<typeof PRAZNO>) {
    setStoynosti((predishni) => ({ ...predishni, ...chast }));
  }

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label="Ново пренасочване"
    >
      <h2>Ново пренасочване</h2>

      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <Pole
        id="pren-ot"
        label="От"
        required
        hint="Относителен адрес, без домейн и без параметри: /stara-stranica"
        error={poPoleta.fromPath}
      >
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.fromPath}
            onChange={(event) => postavi({ fromPath: event.target.value })}
            maxLength={400}
            placeholder="/stara-stranica"
          />
        )}
      </Pole>

      <Pole id="pren-kam" label="Към" required error={poPoleta.toPath}>
        {(rekviziti) => (
          <input
            {...rekviziti}
            className="forma__vhod"
            type="text"
            value={stoynosti.toPath}
            onChange={(event) => postavi({ toPath: event.target.value })}
            maxLength={400}
            placeholder="/kategoriya/pisalki"
          />
        )}
      </Pole>

      <Pole
        id="pren-kod"
        label="Код"
        hint="301 казва на търсачката да забрави стария адрес. 302 е за временните случаи."
        error={poPoleta.statusCode}
      >
        {(rekviziti) => (
          <select
            {...rekviziti}
            className="forma__vhod"
            value={stoynosti.statusCode}
            onChange={(event) => postavi({ statusCode: event.target.value })}
          >
            <option value="301">301 — постоянно</option>
            <option value="302">302 — временно</option>
          </select>
        )}
      </Pole>

      <div className="taks-forma__dialog-butoni">
        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={zapis.isPending}
          onClick={() => zapis.mutate()}
        >
          {zapis.isPending ? 'Записване…' : 'Добави'}
        </button>

        <button
          type="button"
          className="forma__but forma__but--tih"
          disabled={zapis.isPending}
          onClick={onZatvori}
        >
          Отказ
        </button>
      </div>
    </dialog>
  );
}
