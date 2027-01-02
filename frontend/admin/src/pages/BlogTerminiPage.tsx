import { useState } from 'react';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import {
  iztriyEtiketi,
  iztriyKategorii,
  opishiOtcheta,
  tarsiEtiketi,
  vzemiKategoriite,
} from '../api/blog';
import type { BlogCategoryRow, BlogTagRow, BulkResult } from '../api/blog';
import { opishiGreshka } from '../api/greshki';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { BlogTerminProzorec } from './BlogTerminProzorec';
import type { BlogTermin } from './BlogTerminProzorec';
import { ProduktiMenyu } from './ProduktiMenyu';
import { Izbrani } from './ProduktiMasovo';

// Таблицата повтаря шаблоните на продуктите и категориите (Р172–Р179).
import './Produkti.css';
import './Blog.css';

/** Блоговите категории са десетки: една страница ги побира. */
const KATEGORII_NA_STRANICA = 100;

const ETIKETI_NA_STRANICA = 20;

/** Отстъпът на едно ниво в колоната „Име“, както в „Категории“ на каталога. */
const OTSTAP_NA_NIVO = 18;

const MASOVI = [{ value: 'iztriy', label: 'Изтрий' }];

type Termin = BlogCategoryRow | BlogTagRow;

function broyPublikacii(broy: number): string {
  return broy === 1 ? '1 публикация' : `${broy} публикации`;
}

/**
 * Какво става при изтриване (решение 11): минава винаги, разкача се от
 * публикациите, подкатегориите се качват едно ниво нагоре.
 */
export function tekstZaIztrivane(publikacii: number, imaPodkategorii: boolean, nyakolko = false): string {
  // При няколко термина сборът може да брои една публикация два пъти (в две от
  // избраните категории), затова е „до N“.
  const chasti = [
    publikacii > 0
      ? `Ще се махне от ${nyakolko ? 'до ' : ''}${broyPublikacii(publikacii)}. Самите публикации остават.`
      : nyakolko ? 'Не са в нито една публикация.' : 'Не е в нито една публикация.',
  ];

  if (imaPodkategorii) {
    chasti.push('Подкатегориите се качват едно ниво нагоре.');
  }

  return chasti.join(' ');
}

interface KoloniOptions<T extends Termin> {
  otstap: (red: T) => number;
  onRedaktirai: (red: T) => void;
  onIztriy: (red: T) => void;
}

/** Колоните на двете таблици: Име (с отстъп по ниво), Описание, Кратко име, Публикации. */
function koloni<T extends Termin>({ otstap, onRedaktirai, onIztriy }: KoloniOptions<T>): TableColumn<T>[] {
  return [
    {
      key: 'ime',
      header: 'Име',
      render: (red) => (
        <div
          className="prod-ime"
          style={otstap(red) > 0 ? { paddingLeft: otstap(red) * OTSTAP_NA_NIVO } : undefined}
        >
          <span>
            <button type="button" className="tabl__vrazka prod-tih-but" onClick={() => onRedaktirai(red)}>
              {red.name}
            </button>
          </span>

          <div className="prod-deystviya">
            <button type="button" aria-label={`Редактиране: ${red.name}`} onClick={() => onRedaktirai(red)}>
              Редактиране
            </button>
            <button
              type="button"
              className="prod-deystviya__opasno"
              aria-label={`Изтриване: ${red.name}`}
              onClick={() => onIztriy(red)}
            >
              Изтриване
            </button>
          </div>
        </div>
      ),
    },
    {
      key: 'opisanie',
      header: 'Описание',
      render: (red) =>
        red.description ? <span className="prod-otryazan blog-termin-opisanie">{red.description}</span> : '—',
    },
    {
      key: 'kratko',
      header: 'Кратко име',
      render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.slug}</span>,
    },
    {
      key: 'publikacii',
      header: 'Публикации',
      align: 'right',
      render: (red) => red.postsCount,
    },
  ];
}

interface TerminiStranicaProps<T extends Termin> {
  zaglavie: string;
  dobavi: string;
  tarsenePodskazka: string;
  redove: T[];
  total: number;
  page: number;
  pageSize: number;
  zarezhda: boolean;
  greshka: unknown;
  tarsene: string;
  otlozheno: string;
  onTarsene: (tekst: string) => void;
  onPage: (nomer: number) => void;
  otstap: (red: T) => number;
  /** Подкатегориите на изтриваните: за изречението в `Vapros`. */
  imaPodkategorii: (ids: string[]) => boolean;
  iztriy: (ids: string[]) => Promise<BulkResult>;
  /** Думите за съобщенията: категорията е „изтрита“, етикетът — „изтрит“. */
  dumi: { iztrit: string; dobaven: string; zapisan: string };
  novTermin: () => BlogTermin;
  stTermin: (red: T) => BlogTermin;
  broyNaRedove: (broy: number) => string;
  prazno: string;
}

/** Общата страница на „Категории“ и „Етикети“ (4.3). */
function TerminiStranica<T extends Termin>(props: TerminiStranicaProps<T>) {
  const kesh = useQueryClient();
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [masovo, setMasovo] = useState('');
  const [pita, setPita] = useState<T[] | null>(null);
  const [termin, setTermin] = useState<BlogTermin | null>(null);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const spisak = JSON.stringify([props.otlozheno, props.page]);
  const [predishen, setPredishen] = useState(spisak);

  if (spisak !== predishen) {
    setPredishen(spisak);
    setOtmetnati([]);
  }

  const iztrivane = useMutation({
    mutationFn: (redove: T[]) => props.iztriy(redove.map((red) => red.id)),
    onSuccess: async (otchet, redove) => {
      setPita(null);
      setOtmetnati([]);
      setMasovo('');
      setProblem(null);
      setSaobshtenie(
        redove.length === 1 && otchet.succeeded === 1
          ? `„${redove[0]!.name}“ е ${props.dumi.iztrit}.`
          : opishiOtcheta(otchet),
      );

      // Публикациите и лентата им виждат термините: префиксът хваща всичко.
      await kesh.invalidateQueries({ queryKey: ['blog'] });
    },
    onError: (greshka) => {
      setPita(null);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  function izchisti() {
    setSaobshtenie(null);
    setProblem(null);
  }

  const izbrani = props.redove.filter((red) => otmetnati.includes(red.id));

  const columns = koloni<T>({
    otstap: props.otstap,
    onRedaktirai: (red) => {
      izchisti();
      setTermin(props.stTermin(red));
    },
    onIztriy: (red) => {
      izchisti();
      setPita([red]);
    },
  });

  let prazno = { title: props.prazno, hint: '' };

  if (props.greshka) {
    prazno = { title: 'Списъкът не се зареди', hint: 'Опресни страницата.' };
  } else if (props.zarezhda) {
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (props.otlozheno) {
    prazno = { title: `Няма резултати за „${props.otlozheno}“.`, hint: 'Провери думата или изчисти търсенето.' };
  }

  return (
    <>
      <DataTablePage
        title={props.zaglavie}
        filters={
          // Менютата искат реда си: мерките на полето са на него (Produkti.css).
          <div className="prod-menyuta">
            <ProduktiMenyu label="Масови действия" value={masovo} onChange={setMasovo} options={MASOVI} wide />

            <button
              type="button"
              className="tabl__butone"
              disabled={masovo === '' || izbrani.length === 0 || iztrivane.isPending}
              onClick={() => {
                izchisti();
                setPita(izbrani);
              }}
            >
              Прилагане
            </button>

            <button
              type="button"
              className="tabl__butone"
              onClick={() => {
                izchisti();
                setTermin(props.novTermin());
              }}
            >
              {props.dobavi}
            </button>

            <input
              type="search"
              className="tabl__tarsene"
              style={{ flex: '0 1 280px', marginLeft: 'auto' }}
              value={props.tarsene}
              placeholder={`${props.tarsenePodskazka}…`}
              aria-label={props.tarsenePodskazka}
              onChange={(event) => {
                props.onTarsene(event.target.value);
                izchisti();
              }}
            />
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
        totalLabel={(broy) => (props.zarezhda ? '' : props.broyNaRedove(broy))}
        columns={columns}
        rows={props.redove}
        rowId={(red) => red.id}
        rowLabel={(red) => red.name}
        sortKey={null}
        sortAsc
        onSort={() => undefined}
        selected={izbrani.map((red) => red.id)}
        onSelectedChange={(idta) => {
          setOtmetnati(idta);
          izchisti();
        }}
        page={props.page}
        pageSize={props.pageSize}
        total={props.total}
        onPageChange={(nomer) => {
          props.onPage(nomer);
          izchisti();
        }}
        emptyTitle={prazno.title}
        emptyHint={prazno.hint}
      />

      {pita && (
        <Vapros
          title={pita.length === 1 ? `Изтриване на „${pita[0]!.name}“` : `Изтриване на ${props.broyNaRedove(pita.length)}`}
          text={tekstZaIztrivane(
            pita.reduce((sbor, red) => sbor + red.postsCount, 0),
            props.imaPodkategorii(pita.map((red) => red.id)),
            pita.length > 1,
          )}
          confirmLabel="Изтрий"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate(pita)}
          onClose={() => setPita(null)}
        />
      )}

      <BlogTerminProzorec
        termin={termin}
        onZatvori={() => setTermin(null)}
        onZapisan={async (ime, nov) => {
          setTermin(null);
          setSaobshtenie(`„${ime}“ е ${nov ? props.dumi.dobaven : props.dumi.zapisan}.`);
          await kesh.invalidateQueries({ queryKey: ['blog'] });
        }}
      />
    </>
  );
}

/** „Блог публикации → Категории“: цялото дърво, с отстъп по ниво, когато няма търсене. */
export function BlogKategoriiPage() {
  const [tarsene, setTarsene] = useState('');
  const [page, setPage] = useState(1);
  const otlozheno = useOtlozheno(tarsene);

  const kategorii = useQuery({
    queryKey: ['blog', 'kategorii', otlozheno],
    queryFn: () => vzemiKategoriite(otlozheno),
    placeholderData: keepPreviousData,
  });

  // Дървото е за подкатегориите при изтриване: търсенето го реже.
  const darvo = useQuery({ queryKey: ['blog', 'kategorii', ''], queryFn: () => vzemiKategoriite() });

  const vsichki = kategorii.data ?? [];
  const stranici = Math.max(1, Math.ceil(vsichki.length / KATEGORII_NA_STRANICA));
  const tekushta = Math.min(page, stranici);
  const redove = vsichki.slice((tekushta - 1) * KATEGORII_NA_STRANICA, tekushta * KATEGORII_NA_STRANICA);
  const yerarhichno = otlozheno.trim() === '';

  return (
    <TerminiStranica<BlogCategoryRow>
      zaglavie="Категории"
      dobavi="Добави нова категория"
      tarsenePodskazka="Търси по име"
      redove={redove}
      total={vsichki.length}
      page={tekushta}
      pageSize={KATEGORII_NA_STRANICA}
      zarezhda={kategorii.isPending || kategorii.isPlaceholderData}
      greshka={kategorii.error}
      tarsene={tarsene}
      otlozheno={otlozheno}
      onTarsene={(tekst) => {
        setTarsene(tekst);
        setPage(1);
      }}
      onPage={setPage}
      otstap={(red) => (yerarhichno ? red.depth : 0)}
      imaPodkategorii={(ids) => (darvo.data ?? []).some((red) => red.parentId !== null && ids.includes(red.parentId))}
      iztriy={iztriyKategorii}
      dumi={{ iztrit: 'изтрита', dobaven: 'добавена', zapisan: 'записана' }}
      novTermin={() => ({ vid: 'kategoriya', zapis: null })}
      stTermin={(red) => ({ vid: 'kategoriya', zapis: red })}
      broyNaRedove={(broy) => (broy === 1 ? '1 категория' : `${broy} категории`)}
      prazno="Още няма категории."
    />
  );
}

/** „Блог публикации → Етикети“: плосък списък, 20 на страница. */
export function BlogEtiketiPage() {
  const [tarsene, setTarsene] = useState('');
  const [page, setPage] = useState(1);
  const otlozheno = useOtlozheno(tarsene);

  const etiketi = useQuery({
    queryKey: ['blog', 'etiketi', 'tablica', otlozheno, page],
    queryFn: () => tarsiEtiketi(otlozheno, page, ETIKETI_NA_STRANICA),
    placeholderData: keepPreviousData,
  });

  // Изпразнената последна страница вече не съществува (изтрити са редовете ѝ).
  if (etiketi.data && !etiketi.isPlaceholderData && page > Math.max(1, etiketi.data.pages)) {
    setPage(Math.max(1, etiketi.data.pages));
  }

  return (
    <TerminiStranica<BlogTagRow>
      zaglavie="Етикети"
      dobavi="Добави нов етикет"
      tarsenePodskazka="Търси по име"
      redove={etiketi.data?.items ?? []}
      total={etiketi.data?.total ?? 0}
      page={etiketi.data?.page ?? page}
      pageSize={ETIKETI_NA_STRANICA}
      zarezhda={etiketi.isPending || etiketi.isPlaceholderData}
      greshka={etiketi.error}
      tarsene={tarsene}
      otlozheno={otlozheno}
      onTarsene={(tekst) => {
        setTarsene(tekst);
        setPage(1);
      }}
      onPage={setPage}
      otstap={() => 0}
      imaPodkategorii={() => false}
      iztriy={iztriyEtiketi}
      dumi={{ iztrit: 'изтрит', dobaven: 'добавен', zapisan: 'записан' }}
      novTermin={() => ({ vid: 'etiket', zapis: null })}
      stTermin={(red) => ({ vid: 'etiket', zapis: red })}
      broyNaRedove={(broy) => (broy === 1 ? '1 етикет' : `${broy} етикета`)}
      prazno="Още няма етикети."
    />
  );
}
