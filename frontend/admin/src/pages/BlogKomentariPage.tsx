import { useEffect, useRef, useState } from 'react';
import { Link, useSearchParams } from 'react-router';
import { keepPreviousData, useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { kogaVIzrechenie } from '../api/audit';
import {
  iztriyKomentari,
  opishiOtcheta,
  otgovoriNaKomentar,
  smeniKomentari,
  tarsiKomentari,
  vzemiBroyachiteNaKomentarite,
} from '../api/blog';
import type { BroyachiNaKomentarite, BulkResult, KomentarRed, StatusNaKomentar } from '../api/blog';
import { api } from '../api/client';
import { opishiGreshka } from '../api/greshki';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { ProduktiMenyu } from './ProduktiMenyu';
import { Izbrani } from './ProduktiMasovo';

import './Produkti.css';
import './Blog.css';

const NA_STRANICA = 20;

/** Колко знака се виждат, преди „Покажи целия“ (6.3). */
const KRATAK = 220;

type Tab = '' | StatusNaKomentar;

const TABOVE: { status: Tab; ime: string; broyach: keyof BroyachiNaKomentarite }[] = [
  { status: '', ime: 'Всички', broyach: 'all' },
  { status: 'Pending', ime: 'Чакащи', broyach: 'pending' },
  { status: 'Approved', ime: 'Одобрени', broyach: 'approved' },
  { status: 'Spam', ime: 'Спам', broyach: 'spam' },
  { status: 'Trashed', ime: 'Кошче', broyach: 'trashed' },
];

/** Действие на реда и в масовото меню: към кое състояние води, или изтриване. */
type Deystvie = { vid: 'status'; kam: StatusNaKomentar } | { vid: 'iztrivane' } | { vid: 'otgovor' };

const IMENA: Record<string, string> = {
  Approved: 'Одобри',
  Pending: 'Оттегли',
  Spam: 'Спам',
  Trashed: 'Кошче',
};

/** Действията на реда по състоянието (6.3). „Редактиране“ няма (решение 13). */
function deystviyaZa(status: StatusNaKomentar): { etiket: string; deystvie: Deystvie; opasno?: boolean }[] {
  switch (status) {
    case 'Pending':
      return [
        { etiket: 'Одобри', deystvie: { vid: 'status', kam: 'Approved' } },
        { etiket: 'Отговор', deystvie: { vid: 'otgovor' } },
        { etiket: 'Спам', deystvie: { vid: 'status', kam: 'Spam' }, opasno: true },
        { etiket: 'Кошче', deystvie: { vid: 'status', kam: 'Trashed' }, opasno: true },
      ];
    case 'Approved':
      return [
        { etiket: 'Оттегли', deystvie: { vid: 'status', kam: 'Pending' } },
        { etiket: 'Отговор', deystvie: { vid: 'otgovor' } },
        { etiket: 'Спам', deystvie: { vid: 'status', kam: 'Spam' }, opasno: true },
        { etiket: 'Кошче', deystvie: { vid: 'status', kam: 'Trashed' }, opasno: true },
      ];
    case 'Spam':
      return [
        { etiket: 'Не е спам', deystvie: { vid: 'status', kam: 'Pending' } },
        { etiket: 'Изтриване завинаги', deystvie: { vid: 'iztrivane' }, opasno: true },
      ];
    default:
      return [
        { etiket: 'Възстановяване', deystvie: { vid: 'status', kam: 'Pending' } },
        { etiket: 'Изтриване завинаги', deystvie: { vid: 'iztrivane' }, opasno: true },
      ];
  }
}

/** Масовите — същите без „Отговор“, по таба. */
function masoviZa(tab: Tab): { value: string; label: string }[] {
  const kam = (status: StatusNaKomentar) => ({ value: status, label: IMENA[status]! });

  switch (tab) {
    case 'Pending':
      return [kam('Approved'), kam('Spam'), kam('Trashed')];
    case 'Approved':
      return [kam('Pending'), kam('Spam'), kam('Trashed')];
    case 'Spam':
      return [{ value: 'Pending', label: 'Не е спам' }, { value: 'iztrivane', label: 'Изтриване завинаги' }];
    case 'Trashed':
      return [{ value: 'Pending', label: 'Възстановяване' }, { value: 'iztrivane', label: 'Изтриване завинаги' }];
    default:
      return [kam('Approved'), kam('Pending'), kam('Spam'), kam('Trashed')];
  }
}

const broyKomentari = (broy: number) => (broy === 1 ? '1 коментар' : `${broy} коментара`);

/**
 * „Блог публикации → Коментари“ (задача „Блог“, 6.3): табовете с броячите,
 * филтърът по публикация от адреса, търсенето, действията по реда и масово.
 */
export function BlogKomentariPage() {
  const kesh = useQueryClient();
  const [adres, setAdres] = useSearchParams();
  const tab = (adres.get('sastoyanie') ?? '') as Tab;
  // Само ид във вид на GUID: друго от адреса би дало 400 и празен екран.
  const publikaciya = /^[0-9a-f]{8}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{4}-[0-9a-f]{12}$/i.test(adres.get('publikaciya') ?? '')
    ? adres.get('publikaciya')!
    : '';
  const [tarsene, setTarsene] = useState('');
  const [page, setPage] = useState(1);
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [masovo, setMasovo] = useState('');
  const [iztrivaneNa, setIztrivaneNa] = useState<KomentarRed[] | null>(null);
  const [otgovorNa, setOtgovorNa] = useState<string | null>(null);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const otlozheno = useOtlozheno(tarsene);

  const broyachi = useQuery({
    queryKey: ['blog', 'komentari', 'broyachi', publikaciya],
    queryFn: () => vzemiBroyachiteNaKomentarite(publikaciya),
  });

  // Отваря се на „Чакащи“, ако има такива (6.3) — веднъж, при отварянето.
  const pitan = useRef(false);

  useEffect(() => {
    if (pitan.current || !broyachi.data) {
      return;
    }

    pitan.current = true;

    if (!adres.has('sastoyanie') && broyachi.data.pending > 0) {
      setAdres((sega) => {
        const novo = new URLSearchParams(sega);

        novo.set('sastoyanie', 'Pending');

        return novo;
      }, { replace: true });
    }
  }, [broyachi.data, adres, setAdres]);

  const klyuch = ['blog', 'komentari', 'spisak', tab, publikaciya, otlozheno, page];
  const spisak = JSON.stringify(klyuch);
  const [predishen, setPredishen] = useState(spisak);

  if (spisak !== predishen) {
    setPredishen(spisak);
    setOtmetnati([]);
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: klyuch,
    queryFn: () => tarsiKomentari({ status: tab, postId: publikaciya, search: otlozheno, page, pageSize: NA_STRANICA }),
    placeholderData: keepPreviousData,
  });

  const imeNaMagazina = useQuery({
    queryKey: ['nastroyki', 'publichni'],
    queryFn: () => api.get<{ name: string }>('/api/settings/public'),
    staleTime: 5 * 60 * 1000,
  });

  async function opresni() {
    // Префиксът хваща списъка, броячите и менюто.
    await kesh.invalidateQueries({ queryKey: ['blog', 'komentari'] });
    await kesh.invalidateQueries({ queryKey: ['blog', 'publikacii'] });
  }

  const deystvie = useMutation({
    mutationFn: ({ kam, ids }: { kam: StatusNaKomentar | 'iztrivane'; ids: string[] }): Promise<BulkResult> =>
      kam === 'iztrivane' ? iztriyKomentari(ids) : smeniKomentari(ids, kam),
    onSuccess: async (otchet) => {
      setIztrivaneNa(null);
      setOtmetnati([]);
      setMasovo('');
      setProblem(null);
      setSaobshtenie(opishiOtcheta(otchet));
      await opresni();
    },
    onError: (greshka) => {
      setIztrivaneNa(null);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  function izchisti() {
    setSaobshtenie(null);
    setProblem(null);
  }

  function kamTab(nov: Tab) {
    setAdres((sega) => {
      const novo = new URLSearchParams(sega);

      if (nov) {
        novo.set('sastoyanie', nov);
      } else {
        novo.delete('sastoyanie');
      }

      return novo;
    });
    setPage(1);
    izchisti();
  }

  function napravi(izbor: Deystvie, redove: KomentarRed[]) {
    izchisti();

    if (izbor.vid === 'otgovor') {
      setOtgovorNa(redove[0]?.id ?? null);
    } else if (izbor.vid === 'iztrivane') {
      setIztrivaneNa(redove);
    } else {
      deystvie.mutate({ kam: izbor.kam, ids: redove.map((red) => red.id) });
    }
  }

  const redove = data?.items ?? [];
  const izbrani = redove.filter((red) => otmetnati.includes(red.id));
  const magazin = imeNaMagazina.data?.name ?? 'Перо';

  const columns: TableColumn<KomentarRed>[] = [
    {
      key: 'avtor',
      header: 'Автор',
      render: (red) => (
        <span className="blog-avtor">
          <span>{red.authorName}</span>
          {/* Знакът е по `isShop`, не по името (6.2). */}
          {red.isShop && <span className="blog-znak-magazin">{magazin}</span>}
        </span>
      ),
    },
    {
      key: 'komentar',
      header: 'Коментар',
      render: (red) => (
        <div className="prod-ime">
          {red.replyTo && <span className="blog-drebno">В отговор на {red.replyTo}</span>}
          <Tekst tekst={red.body} />

          <div className="prod-deystviya">
            {deystviyaZa(red.status).map(({ etiket, deystvie: izbor, opasno }) => (
              <button
                key={etiket}
                type="button"
                className={opasno ? 'prod-deystviya__opasno' : undefined}
                aria-label={`${etiket}: коментар от ${red.authorName}`}
                onClick={() => napravi(izbor, [red])}
              >
                {etiket}
              </button>
            ))}
          </div>

          {otgovorNa === red.id && (
            <Otgovor
              red={red}
              onZatvori={() => setOtgovorNa(null)}
              onGotovo={async () => {
                setOtgovorNa(null);
                setSaobshtenie(red.status === 'Pending' ? 'Коментарът е одобрен и отговорът е публикуван.' : 'Отговорът е публикуван.');
                await opresni();
              }}
            />
          )}
        </div>
      ),
    },
    {
      key: 'publikaciya',
      header: 'Публикация',
      render: (red) => (
        <Link to={`/publikacii/${red.postId}`} className="tabl__vrazka">
          {red.postTitle}
        </Link>
      ),
    },
    { key: 'data', header: 'Дата', render: (red) => kogaVIzrechenie(red.createdAt) },
  ];

  let prazno = { title: 'Няма коментари тук.', hint: '' };

  if (error) {
    prazno = { title: 'Списъкът не се зареди', hint: 'Опресни страницата.' };
  } else if (isPending || isPlaceholderData) {
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (otlozheno) {
    prazno = { title: `Няма коментари по „${otlozheno}“.`, hint: 'Провери думата или изчисти търсенето.' };
  }

  // Отговорите под избраните горни — без тези, които и сами са избрани (иначе
  // един отговор би се броил два пъти).
  const izbraniIdta = new Set(iztrivaneNa?.map((red) => red.id) ?? []);
  const otgovoriZaTriene = (iztrivaneNa ?? []).reduce((sbor, red) => sbor + red.repliesCount, 0)
    - (iztrivaneNa ?? []).filter((red) => red.parentId !== null && izbraniIdta.has(red.parentId)).length;

  return (
    <>
      <DataTablePage
        title="Коментари"
        statusBar={
          <div className="prod-red blog-red">
            <nav className="prod-red__sastoyaniya" aria-label="Коментари по състояние">
              {TABOVE.map((red) => (
                <Link
                  key={red.ime}
                  to={red.status ? `?sastoyanie=${red.status}` : '.'}
                  onClick={(event) => {
                    event.preventDefault();
                    kamTab(red.status);
                  }}
                  className="prod-red__vrazka"
                  aria-current={tab === red.status ? 'page' : undefined}
                >
                  {red.ime}
                  {broyachi.data && ` (${broyachi.data[red.broyach]})`}
                </Link>
              ))}
            </nav>

            <input
              type="search"
              className="tabl__tarsene blog-red__tarsene"
              value={tarsene}
              placeholder="Търси в текста и името…"
              aria-label="Търси в текста и името"
              onChange={(event) => {
                setTarsene(event.target.value);
                setPage(1);
              }}
            />
          </div>
        }
        filters={
          <div className="prod-menyuta">
            <ProduktiMenyu label="Масови действия" value={masovo} onChange={setMasovo} options={masoviZa(tab)} wide />
            <button
              type="button"
              className="tabl__butone"
              disabled={masovo === '' || izbrani.length === 0 || deystvie.isPending}
              onClick={() =>
                napravi(
                  masovo === 'iztrivane' ? { vid: 'iztrivane' } : { vid: 'status', kam: masovo as StatusNaKomentar },
                  izbrani,
                )}
            >
              Прилагане
            </button>
          </div>
        }
        resultsNote={
          <div className="prod-belezhki">
            {publikaciya && (
              <p className="prod-rezultati">
                {/* Заглавието е от редовете: екранът не чете подробностите на публикацията (там е ид на автора). */}
                Публикация: „{redove[0]?.postTitle ?? 'избраната публикация'}“
                <button
                  type="button"
                  className="prod-tih-but"
                  onClick={() => {
                    setAdres((sega) => {
                      const novo = new URLSearchParams(sega);

                      novo.delete('publikaciya');

                      return novo;
                    });
                    setPage(1);
                    izchisti();
                  }}
                >
                  <span aria-hidden="true">✕</span> Махни филтъра
                </button>
              </p>
            )}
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
        totalLabel={(broy) => (data ? broyKomentari(broy) : '')}
        columns={columns}
        rows={redove}
        rowId={(red) => red.id}
        rowLabel={(red) => `Коментар от ${red.authorName}`}
        sortKey={null}
        sortAsc
        onSort={() => undefined}
        selected={izbrani.map((red) => red.id)}
        onSelectedChange={(idta) => {
          setOtmetnati(idta);
          izchisti();
        }}
        page={data?.page ?? page}
        pageSize={data?.pageSize ?? NA_STRANICA}
        total={data?.total ?? 0}
        onPageChange={(nomer) => {
          setPage(nomer);
          izchisti();
        }}
        emptyTitle={prazno.title}
        emptyHint={prazno.hint}
      />

      {iztrivaneNa && (
        <Vapros
          title={`Изтриване завинаги на ${broyKomentari(iztrivaneNa.length)}`}
          text={`Изтриването е окончателно. ${
            otgovoriZaTriene > 0
              ? `С тях се трият и ${otgovoriZaTriene === 1 ? '1 отговор' : `${otgovoriZaTriene} отговора`} под тях.`
              : 'Отговори под тях няма.'
          }`}
          confirmLabel="Изтрий завинаги"
          busy={deystvie.isPending}
          onConfirm={() => deystvie.mutate({ kam: 'iztrivane', ids: iztrivaneNa.map((red) => red.id) })}
          onClose={() => setIztrivaneNa(null)}
        />
      )}
    </>
  );
}

/** Дългият коментар се разгъва (6.3). Чист текст: новите редове остават. */
function Tekst({ tekst }: { tekst: string }) {
  const [cyal, setCyal] = useState(false);
  const dalag = tekst.length > KRATAK;

  return (
    <>
      <span className="blog-komentar-tekst">{dalag && !cyal ? `${tekst.slice(0, KRATAK).trimEnd()}…` : tekst}</span>
      {dalag && (
        <button type="button" className="prod-tih-but" aria-expanded={cyal} onClick={() => setCyal((sega) => !sega)}>
          {cyal ? 'Скрий' : 'Покажи целия'}
        </button>
      )}
    </>
  );
}

/**
 * Отговорът от магазина, под реда. Одобрен е веднага; ако коментарът чака,
 * отговорът го одобрява — затова бутонът тогава казва „Одобри и отговори“.
 */
function Otgovor({ red, onZatvori, onGotovo }: { red: KomentarRed; onZatvori: () => void; onGotovo: () => Promise<void> }) {
  const [tekst, setTekst] = useState('');
  const izprashtane = useMutation({
    mutationFn: () => otgovoriNaKomentar(red.id, tekst),
    onSuccess: () => onGotovo(),
  });

  return (
    <form
      className="blog-otgovor"
      onSubmit={(event) => {
        event.preventDefault();
        izprashtane.mutate();
      }}
    >
      <label className="forma__etiket" htmlFor={`otgovor-${red.id}`}>
        Отговор до {red.authorName}
      </label>
      <textarea
        id={`otgovor-${red.id}`}
        className="forma__vhod"
        rows={4}
        maxLength={2000}
        value={tekst}
        autoFocus
        onChange={(event) => setTekst(event.target.value)}
      />
      {izprashtane.error && <p className="forma__greshka">{opishiGreshka(izprashtane.error)}</p>}
      <div className="blog-otgovor__butoni">
        <button type="submit" className="forma__but forma__but--glaven" disabled={izprashtane.isPending || tekst.trim().length < 2}>
          {red.status === 'Pending' ? 'Одобри и отговори' : 'Отговори'}
        </button>
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Отказ
        </button>
      </div>
    </form>
  );
}
