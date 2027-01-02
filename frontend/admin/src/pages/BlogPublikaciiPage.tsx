import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaVIzrechenie } from '../api/audit';
import {
  IME_NA_STATUSA,
  iztriyZavinagi,
  opishiOtcheta,
  otKoshcheto,
  tarsiPublikacii,
  vKoshcheto,
  vzemiBroyachite,
  zashtoBezPregled,
} from '../api/blog';
import type { BlogPostCounts, BlogPostRow, BulkResult } from '../api/blog';
import { opishiGreshka } from '../api/greshki';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { imaStranicaVMagazina, kamStatiya } from '../vitrina';
import { ProduktiMenyu } from './ProduktiMenyu';
import { Izbrani } from './ProduktiMasovo';

// Таблицата повтаря шаблоните на продуктите: редът с действията, менютата, табовете.
import './Produkti.css';
import './Blog.css';

const NA_STRANICA = 20;

type Tab = '' | 'Published' | 'Draft' | 'PendingReview' | 'Scheduled' | 'Private' | 'Trashed';

// „Лични“ е между „Чернови“ и „Кошче“ и винаги се вижда (довършване, 2.2).
const TABOVE: { status: Tab; ime: string; broyach: keyof BlogPostCounts; samoAkoIma?: boolean }[] = [
  { status: '', ime: 'Всички', broyach: 'all' },
  { status: 'Published', ime: 'Публикувани', broyach: 'published' },
  { status: 'Draft', ime: 'Чернови', broyach: 'drafts' },
  { status: 'PendingReview', ime: 'Очакващи преглед', broyach: 'pendingReview', samoAkoIma: true },
  { status: 'Scheduled', ime: 'Насрочени', broyach: 'scheduled', samoAkoIma: true },
  { status: 'Private', ime: 'Лични', broyach: 'private' },
  { status: 'Trashed', ime: 'Кошче', broyach: 'trashed' },
];

type Masovo = '' | 'koshche' | 'vrashtane' | 'iztrivane';

function broyPublikacii(broy: number): string {
  return broy === 1 ? '1 публикация' : `${broy} публикации`;
}

/** „Публикувана“, „Насрочена за“ или „Последна промяна“ — с датата (4.1). */
function Data({ red }: { red: BlogPostRow }) {
  if (red.status === 'Scheduled' && red.scheduledFor) {
    return (
      <>
        <span className="blog-drebno">Насрочена за</span>
        <br />
        {kogaVIzrechenie(red.scheduledFor)}
      </>
    );
  }

  if (red.status === 'Published' && red.publishedAt) {
    return (
      <>
        <span className="blog-drebno">Публикувана</span>
        <br />
        {kogaVIzrechenie(red.publishedAt)}
      </>
    );
  }

  return (
    <>
      <span className="blog-drebno">Последна промяна</span>
      <br />
      {kogaVIzrechenie(red.updatedAt)}
    </>
  );
}

/**
 * „Блог публикации“ (задача „Блог“, 4.1): табовете с броячите, търсенето по
 * заглавие, 20 на страница, масовите действия с отчет.
 */
export function BlogPublikaciiPage() {
  const kesh = useQueryClient();
  const [adres, setAdres] = useSearchParams();
  const status = (adres.get('sastoyanie') ?? '') as Tab;
  const [tarsene, setTarsene] = useState('');
  const [page, setPage] = useState(1);
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [masovo, setMasovo] = useState<Masovo>('');
  const [pita, setPita] = useState<{ deystvie: Masovo; redove: BlogPostRow[] } | null>(null);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const otlozheno = useOtlozheno(tarsene);
  const klyuch = ['blog', 'publikacii', status, otlozheno, page];

  const spisak = JSON.stringify(klyuch);
  const [predishen, setPredishen] = useState(spisak);

  if (spisak !== predishen) {
    setPredishen(spisak);
    setOtmetnati([]);
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: klyuch,
    queryFn: () => tarsiPublikacii({ status, search: otlozheno, page, pageSize: NA_STRANICA }),
    placeholderData: keepPreviousData,
  });

  const broyachi = useQuery({ queryKey: ['blog', 'broyachi'], queryFn: vzemiBroyachite });

  const deystvie = useMutation({
    mutationFn: ({ vid, ids }: { vid: Masovo; ids: string[] }): Promise<BulkResult> =>
      vid === 'koshche' ? vKoshcheto(ids) : vid === 'vrashtane' ? otKoshcheto(ids) : iztriyZavinagi(ids),
    onSuccess: async (otchet) => {
      setPita(null);
      setOtmetnati([]);
      setMasovo('');
      setProblem(null);
      setSaobshtenie(opishiOtcheta(otchet));
      await kesh.invalidateQueries({ queryKey: ['blog'] });
    },
    onError: (greshka) => {
      setPita(null);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  function kamTab(nov: Tab) {
    setAdres(nov ? { sastoyanie: nov } : {});
    setPage(1);
    setSaobshtenie(null);
    setProblem(null);
  }

  /** Едно действие: от реда — списък с едно ид (Р174). Изтриването и кошчето питат. */
  function napravi(vid: Masovo, redove: BlogPostRow[]) {
    if (redove.length === 0 || vid === '') {
      return;
    }

    if (vid === 'vrashtane') {
      deystvie.mutate({ vid, ids: redove.map((red) => red.id) });
    } else {
      setPita({ deystvie: vid, redove });
    }
  }

  const redove = data?.items ?? [];
  const izbrani = redove.filter((red) => otmetnati.includes(red.id));
  const vKosh = status === 'Trashed';

  const columns: TableColumn<BlogPostRow>[] = [
    {
      key: 'zaglavie',
      header: 'Заглавие',
      render: (red) => (
        <div className="prod-ime blog-kol-zaglavie">
          <span>
            {vKosh ? (
              red.title
            ) : (
              <Link to={`/publikacii/${red.id}`} className="tabl__vrazka">
                {red.title}
              </Link>
            )}
            {red.status !== 'Published' && (
              <span className="blog-drebno"> — {IME_NA_STATUSA[red.status]}</span>
            )}
          </span>
          <Deystviya red={red} onDeystvie={(vid) => napravi(vid, [red])} />
        </div>
      ),
    },
    { key: 'avtor', header: 'Автор', render: (red) => red.authorName },
    {
      key: 'kategorii',
      header: 'Категории',
      render: (red) => <span className="blog-prenos">{red.categories.length > 0 ? red.categories.join(', ') : '—'}</span>,
    },
    {
      key: 'etiketi',
      header: 'Етикети',
      render: (red) => <span className="blog-prenos">{red.tags.length > 0 ? red.tags.join(', ') : '—'}</span>,
    },
    {
      key: 'komentari',
      header: 'Коментари',
      render: (red) => (
        <Link to={`/publikacii/komentari?publikaciya=${red.id}`} className="tabl__vrazka">
          {red.approvedComments}
          {red.pendingComments > 0 && ` · ${red.pendingComments} чака`}
        </Link>
      ),
    },
    { key: 'data', header: 'Дата', render: (red) => <Data red={red} /> },
  ];

  const opcii = vKosh
    ? [
        { value: 'vrashtane', label: 'Възстановяване' },
        { value: 'iztrivane', label: 'Изтриване завинаги' },
      ]
    : [{ value: 'koshche', label: 'Преместване в кошчето' }];

  const broyKomentari = pita ? pita.redove.reduce((sbor, red) => sbor + red.totalComments, 0) : 0;

  let prazno = { title: 'Още няма публикации', hint: 'Добави първата публикация.' };

  if (error) {
    prazno = { title: 'Списъкът не се зареди', hint: 'Опресни страницата.' };
  } else if (isPending || isPlaceholderData) {
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (otlozheno) {
    prazno = { title: `Няма публикации по „${otlozheno}“.`, hint: 'Провери думата или изчисти търсенето.' };
  } else if (status) {
    prazno = { title: 'Няма публикации тук.', hint: '' };
  }

  return (
    <>
      <DataTablePage
        title="Блог публикации"
        titleActions={
          <Link to="/publikacii/nova" className="tabl__butone">
            Добавяне на публикация
          </Link>
        }
        statusBar={
          <div className="prod-red blog-red">
            <nav className="prod-red__sastoyaniya" aria-label="Публикации по състояние">
              {TABOVE.filter((tab) =>
                !tab.samoAkoIma || status === tab.status || (broyachi.data?.[tab.broyach] ?? 0) > 0)
                .map((tab) => (
                  <Link
                    key={tab.ime}
                    to={tab.status ? `?sastoyanie=${tab.status}` : '.'}
                    onClick={(event) => {
                      event.preventDefault();
                      kamTab(tab.status);
                    }}
                    className="prod-red__vrazka"
                    aria-current={status === tab.status ? 'page' : undefined}
                  >
                    {tab.ime}
                    {broyachi.data && ` (${broyachi.data[tab.broyach]})`}
                  </Link>
                ))}
            </nav>

            {/* Търсенето е на реда със състоянията, както при продуктите (Р175). */}
            <input
              type="search"
              className="tabl__tarsene blog-red__tarsene"
              value={tarsene}
              placeholder="Търси по заглавие…"
              aria-label="Търси по заглавие"
              onChange={(event) => {
                setTarsene(event.target.value);
                setPage(1);
              }}
            />
          </div>
        }
        filters={
          <div className="prod-menyuta">
            <ProduktiMenyu
              label="Масови действия"
              value={masovo}
              onChange={(stoynost) => setMasovo(stoynost as Masovo)}
              options={opcii}
              wide
            />
            <button
              type="button"
              className="tabl__butone"
              disabled={masovo === '' || izbrani.length === 0 || deystvie.isPending}
              onClick={() => napravi(masovo, izbrani)}
            >
              Прилагане
            </button>
          </div>
        }
        resultsNote={
          <div className="prod-belezhki">
            <Izbrani broy={izbrani.length} onClear={() => setOtmetnati([])} />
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
        totalLabel={(broy) => (data ? broyPublikacii(broy) : '')}
        columns={columns}
        rows={redove}
        rowId={(red) => red.id}
        rowLabel={(red) => red.title}
        sortKey={null}
        sortAsc
        onSort={() => undefined}
        selected={izbrani.map((red) => red.id)}
        onSelectedChange={(idta) => {
          setOtmetnati(idta);
          setSaobshtenie(null);
          setProblem(null);
        }}
        page={data?.page ?? page}
        pageSize={data?.pageSize ?? NA_STRANICA}
        total={data?.total ?? 0}
        onPageChange={(nomer) => {
          setPage(nomer);
          setSaobshtenie(null);
          setProblem(null);
        }}
        emptyTitle={prazno.title}
        emptyHint={prazno.hint}
      />

      {pita && (
        <Vapros
          title={
            pita.deystvie === 'iztrivane'
              ? `Изтриване завинаги на ${broyPublikacii(pita.redove.length)}`
              : `Преместване на ${broyPublikacii(pita.redove.length)} в кошчето`
          }
          text={
            pita.deystvie === 'iztrivane'
              ? `Изтриването е окончателно. С публикациите се трият и ${
                  broyKomentari === 1 ? '1 коментар' : `${broyKomentari} коментара`
                } под тях.`
              : 'Спират да се виждат в блога. Можеш да ги върнеш от „Кошче“, като чернови.'
          }
          confirmLabel={pita.deystvie === 'iztrivane' ? 'Изтрий завинаги' : 'Премести'}
          busy={deystvie.isPending}
          onConfirm={() => deystvie.mutate({ vid: pita.deystvie, ids: pita.redove.map((red) => red.id) })}
          onClose={() => setPita(null)}
        />
      )}
    </>
  );
}

/**
 * Редът с действията под заглавието (Р179): „Редактиране | Преглед | Преместване в
 * кошчето“; в кошчето — „Възстановяване | Изтриване завинаги“. Без „Бързо редактиране“.
 */
function Deystviya({ red, onDeystvie }: { red: BlogPostRow; onDeystvie: (vid: Masovo) => void }) {
  if (red.status === 'Trashed') {
    return (
      <div className="prod-deystviya">
        <button type="button" aria-label={`Възстановяване: ${red.title}`} onClick={() => onDeystvie('vrashtane')}>
          Възстановяване
        </button>
        <button
          type="button"
          className="prod-deystviya__opasno"
          aria-label={`Изтриване завинаги: ${red.title}`}
          onClick={() => onDeystvie('iztrivane')}
        >
          Изтриване завинаги
        </button>
      </div>
    );
  }

  return (
    <div className="prod-deystviya">
      <Link to={`/publikacii/${red.id}`} aria-label={`Редактиране: ${red.title}`}>
        Редактиране
      </Link>

      {imaStranicaVMagazina(red.status) ? (
        <a href={kamStatiya(red.slug)} target="_blank" rel="noreferrer" aria-label={`Преглед: ${red.title}`}>
          Преглед
        </a>
      ) : (
        <button
          type="button"
          aria-disabled="true"
          title={zashtoBezPregled(red.status)}
          aria-label={`Преглед: ${red.title}`}
        >
          Преглед
        </button>
      )}

      <button
        type="button"
        className="prod-deystviya__opasno"
        aria-label={`Преместване в кошчето: ${red.title}`}
        onClick={() => onDeystvie('koshche')}
      >
        Преместване в кошчето
      </button>
    </div>
  );
}
