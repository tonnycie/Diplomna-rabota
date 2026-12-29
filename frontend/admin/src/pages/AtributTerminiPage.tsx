import { useState } from 'react';
import type { ReactNode } from 'react';
import { Link, useParams } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import {
  broyTermini,
  iztriyStoynost,
  masovoTermini,
  PODREDBA_TERMINI,
  tarsiTermini,
  vzemiAtribut,
} from '../api/atributi';
import type { AttributeValueBulkResult, AttributeValueRow } from '../api/atributi';
import { opishiGreshka } from '../api/greshki';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { ProduktiMenyu } from './ProduktiMenyu';
import { Izbrani } from './ProduktiMasovo';
import { StoynostProzorec } from './StoynostProzorec';

// Таблицата повтаря шаблоните на продуктите и категориите и носи техния лист
// със стилове; мострата и значките са на атрибутите.
import './Produkti.css';
import './Atributi.css';

/** Речникът е десетки редове: една страница обикновено го побира. */
const TERMINI_NA_STRANICA = 50;

/** Единственото масово действие — скриването е една отметка в поп-ъпа. */
const MASOVI: { value: 'iztriy'; label: string }[] = [{ value: 'iztriy', label: 'Изтриване' }];

/**
 * Отчетът на масовото изтриване, с причината за всеки пропуснат ред.
 * Частичният успех е очакван изход (термин в употреба не се трие) и трябва
 * да се чете като изречение, не като грешка.
 */
function opishiOtcheta(rezultat: AttributeValueBulkResult): string {
  const nachalo = `Изтрити: ${rezultat.succeeded}.`;

  if (rezultat.skipped.length === 0) {
    return nachalo;
  }

  const redove = rezultat.skipped
    .map((red) => `„${red.name || '—'}“ — ${red.reason}`)
    .join(' ');

  return `${nachalo} Пропуснати ${rezultat.skipped.length}: ${redove}`;
}

/** Описанието за реда: до 120 знака, с многоточие; цялото е в подсказката. */
function otkas(opisanie: string | null): string | null {
  if (!opisanie || opisanie.trim().length === 0) {
    return null;
  }

  const tekst = opisanie.trim();

  return tekst.length <= 120 ? tekst : tekst.slice(0, 120).trimEnd() + '…';
}

/**
 * Страница „Конфигуриране на термини“ — таблицата на стойностите на един
 * атрибут, в стила на категориите: търсене, подредба по име и брой, масово
 * изтриване с отчет, добавяне и редакция през поп-ъп.
 *
 * Подредбата (влаченето) НЕ е тук — тя си остава в редактора на атрибута;
 * редът на редовете е редът на речника (SortOrder).
 */
export function AtributTerminiPage() {
  const { id } = useParams();
  const { hasRole } = useAuth();
  const kesh = useQueryClient();

  const atributId = id ?? '';
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [tarsene, setTarsene] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);
  const [masovo, setMasovo] = useState<'' | 'iztriy'>('');
  const [otmetnati, setOtmetnati] = useState<string[]>([]);
  const [pitaMasovoIztrivane, setPitaMasovoIztrivane] = useState(false);
  const [iztrivaneNa, setIztrivaneNa] = useState<AttributeValueRow | null>(null);
  const [vDialog, setVDialog] = useState<{ otvoren: boolean; id: string | null }>({
    otvoren: false,
    id: null,
  });
  const [saobshtenie, setSaobshtenie] = useState<ReactNode>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const otlozhenoTarsene = useOtlozheno(tarsene);

  // Същият ключ като в AtributForm: двата екрана делят записа на атрибута.
  const atribut = useQuery({
    queryKey: ['atribut', atributId],
    queryFn: () => vzemiAtribut(atributId),
    enabled: atributId !== '',
  });

  const klyuch = ['atribut-termini', atributId, otlozhenoTarsene, sort, desc, page];

  // Изборът е за точно този списък: смени ли се той, избраното вече не е
  // пред очите на човека и не бива да се пипа (Р174).
  const spisak = JSON.stringify(klyuch);
  const [predishenSpisak, setPredishenSpisak] = useState(spisak);

  if (spisak !== predishenSpisak) {
    setPredishenSpisak(spisak);
    setOtmetnati([]);
  }

  const { data, isPending, isPlaceholderData, error } = useQuery({
    queryKey: klyuch,
    queryFn: () =>
      tarsiTermini(atributId, {
        search: otlozhenoTarsene,
        sort,
        desc,
        page,
        pageSize: TERMINI_NA_STRANICA,
      }),
    enabled: atributId !== '',
    placeholderData: (predishni) => predishni,
  });

  // Изпразнената последна страница вече не съществува (изтрити са всичките ѝ
  // редове). Празният списък е с нула страници, а първата съществува винаги.
  if (data && !isPlaceholderData && page > Math.max(1, data.pages)) {
    setPage(Math.max(1, data.pages));
  }

  /** Опреснява и двата екрана: термините тук, речника в редакцията, списъка. */
  async function opresni() {
    await kesh.invalidateQueries({ queryKey: ['atribut-termini', atributId] });
    await kesh.invalidateQueries({ queryKey: ['atribut', atributId] });
    await kesh.invalidateQueries({ queryKey: ['atributi'] });
  }

  const masovoZayavka = useMutation({
    mutationFn: (ids: string[]) => masovoTermini('iztriy', ids),
    onSuccess: async (rezultat) => {
      setPitaMasovoIztrivane(false);
      setOtmetnati([]);
      setMasovo('');
      setProblem(null);
      setSaobshtenie(opishiOtcheta(rezultat));
      await opresni();
    },
    onError: (greshka) => {
      setPitaMasovoIztrivane(false);
      setSaobshtenie(null);
      setProblem(opishiGreshka(greshka));
    },
  });

  const iztrivane = useMutation({
    mutationFn: (red: AttributeValueRow) => iztriyStoynost(red.id),
    onSuccess: async (_nishto, red) => {
      setIztrivaneNa(null);
      setProblem(null);
      setSaobshtenie(`„${red.name}“ е изтрита.`);
      await opresni();
    },
    onError: (greshka) => {
      setIztrivaneNa(null);
      setSaobshtenie(null);

      // Термин в употреба: сървърът отказва с 409 и казва колко варианта и
      // спецификации го носят — съобщението му се показва, както е.
      setProblem(opishiGreshka(greshka, 'Стойността вече я няма.'));
    },
  });

  /** Съобщението стои до следващото действие на човека. */
  function kamStranica(nomer: number) {
    setPage(nomer);
    setSaobshtenie(null);
    setProblem(null);
  }

  /** Подредбата се сменя на сървъра; същият бутон втори път обръща посоката. */
  function podredi(poKoya: string) {
    if (poKoya === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(poKoya);
      setDesc(false);
    }

    kamStranica(1);
  }

  const redove = data?.items ?? [];

  // Само каквото човекът вижда: докато новите редове пътуват, на екрана
  // стоят старите, а колега може да е изтрил някой от отметнатите.
  const izbrani = redove
    .filter((red) => otmetnati.includes(red.id))
    .map((red) => red.id);

  function prilozhiMasovo() {
    if (masovo !== 'iztriy' || izbrani.length === 0) {
      return;
    }

    setPitaMasovoIztrivane(true);
  }

  const mostra = atribut.data?.inputKind === 'Swatch';

  const columns: TableColumn<AttributeValueRow>[] = [
    {
      key: PODREDBA_TERMINI.name,
      header: 'Име',
      sortable: true,
      render: (red) => (
        <div className="prod-ime">
          <span>
            {mozheDaPishe ? (
              <button
                type="button"
                className="tabl__vrazka prod-tih-but"
                onClick={() => setVDialog({ otvoren: true, id: red.id })}
              >
                {red.name}
              </button>
            ) : (
              red.name
            )}
          </span>

          {/* Редът с действията под името, видим при посочване (Р179).
              Без „Бързо редактиране“ — решение на собственика. */}
          {mozheDaPishe && (
            <div className="prod-deystviya">
              <button
                type="button"
                aria-label={`Редактиране: ${red.name}`}
                onClick={() => setVDialog({ otvoren: true, id: red.id })}
              >
                Редактиране
              </button>

              <button
                type="button"
                className="prod-deystviya__opasno"
                aria-label={`Изтриване: ${red.name}`}
                onClick={() => setIztrivaneNa(red)}
              >
                Изтриване
              </button>
            </div>
          )}
        </div>
      ),
    },
    {
      key: 'shortLabel',
      header: 'Кратък етикет',
      render: (red) =>
        red.shortLabel ? <span className="atr-znak atr-znak--os">{red.shortLabel}</span> : '—',
    },
    {
      key: 'slug',
      header: 'Кратко име',
      render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.slug}</span>,
    },
    {
      key: 'opisanie',
      header: 'Описание',
      render: (red) => {
        const tekst = otkas(red.description);

        return tekst ? (
          <span className="prod-otryazan" title={red.description ?? undefined}>
            {tekst}
          </span>
        ) : (
          '—'
        );
      },
    },
    {
      key: PODREDBA_TERMINI.count,
      header: 'Брой',
      sortable: true,
      align: 'right',
      render: (red) => (red.productCount > 0 ? red.productCount : '—'),
    },
    {
      key: 'isActive',
      header: 'Състояние',
      render: (red) =>
        red.isActive ? 'активна' : <span style={{ color: 'var(--error)' }}>скрита</span>,
    },
  ];

  // Мострата има смисъл само при вид „мостра“ — колоната стои след името.
  if (mostra) {
    columns.splice(1, 0, {
      key: 'mostra',
      header: 'Мостра',
      render: (red) =>
        red.swatchMediaAssetId ? (
          <img
            className="prod-plochka"
            src={`/media/${red.swatchMediaAssetId}/thumb`}
            alt=""
            width={40}
            height={40}
            loading="lazy"
          />
        ) : (
          <span
            className="atr-mostra"
            aria-hidden="true"
            style={
              red.swatchHex
                ? {
                    background: red.swatchHex2
                      ? `linear-gradient(135deg, ${red.swatchHex} 50%, ${red.swatchHex2} 50%)`
                      : red.swatchHex,
                  }
                : undefined
            }
          />
        ),
    });
  }

  let prazno = {
    title: 'Още няма термини',
    hint: mozheDaPishe
      ? 'Добави първия термин. При перата редът е смисъл, не азбука: EF · F · M · B · BB.'
      : '',
  };

  if (error || atribut.error) {
    prazno = {
      title: 'Списъкът не се зареди',
      hint: atribut.error
        ? 'Такъв атрибут няма. Може да е изтрит, докато екранът е бил отворен.'
        : 'Опресни страницата. Ако пак не стане, провери дали API-то работи.',
    };
  } else if (isPending || isPlaceholderData || atribut.isPending) {
    prazno = { title: 'Зареждане…', hint: '' };
  } else if (otlozhenoTarsene) {
    prazno = {
      title: `Няма термини по „${otlozhenoTarsene}“.`,
      hint: 'Провери думата или изчисти търсенето.',
    };
  }

  const imeNaAtributa = atribut.data?.name ?? '…';

  return (
    <>
      <DataTablePage
        title={`Термини на „${imeNaAtributa}“`}
        titleActions={
          <Link to={`/atributi/${atributId}`} className="tabl__vrazka">
            Редакция на атрибута
          </Link>
        }
        description="Редът е редът на речника; подредбата се влачи в редакцията на атрибута."
        filters={
          <>
            {mozheDaPishe && (
              <>
                <ProduktiMenyu
                  label="Масови действия"
                  value={masovo}
                  onChange={(stoynost) => setMasovo(stoynost as '' | 'iztriy')}
                  options={MASOVI}
                  wide
                />

                <button
                  type="button"
                  className="tabl__butone"
                  disabled={masovo === '' || izbrani.length === 0 || masovoZayavka.isPending}
                  onClick={prilozhiMasovo}
                >
                  Прилагане
                </button>

                <button
                  type="button"
                  className="tabl__butone"
                  onClick={() => setVDialog({ otvoren: true, id: null })}
                >
                  Добави термин
                </button>
              </>
            )}

            {/* Вдясно, по еталона на WooCommerce: действията вляво, търсенето
                в другия край на същия ред — обикновено поле, търси при писане. */}
            <input
              type="search"
              className="tabl__tarsene"
              style={{ flex: '0 1 280px', marginLeft: 'auto' }}
              value={tarsene}
              placeholder="Търси по име, етикет или кратко име…"
              aria-label="Търси по име, етикет или кратко име"
              onChange={(event) => {
                setTarsene(event.target.value);
                kamStranica(1);
              }}
            />
          </>
        }
        resultsNote={
          <div className="prod-belezhki">
            {mozheDaPishe && <Izbrani broy={izbrani.length} onClear={() => setOtmetnati([])} />}

            {otlozhenoTarsene && (
              <p className="prod-rezultati">
                Резултати за „{otlozhenoTarsene}“
                <button
                  type="button"
                  className="prod-tih-but"
                  onClick={() => {
                    setTarsene('');
                    kamStranica(1);
                  }}
                >
                  <span aria-hidden="true">✕</span> Изчисти
                </button>
              </p>
            )}

            {/* Празният елемент стои винаги: екранният четец чете промяна в
                област, която вече е била на страницата. */}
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
        // Докато няма отговор, няма и брой: „0 термина“ би било невярно.
        totalLabel={(broy) => (data ? broyTermini(broy) : '')}
        columns={columns}
        rows={redove}
        rowId={(red) => red.id}
        rowLabel={(red) => red.name}
        sortKey={sort}
        sortAsc={!desc}
        onSort={podredi}
        selectable={mozheDaPishe}
        selected={izbrani}
        onSelectedChange={(idta) => {
          setOtmetnati(idta);
          setSaobshtenie(null);
          setProblem(null);
        }}
        page={data?.page ?? page}
        pageSize={data?.pageSize ?? TERMINI_NA_STRANICA}
        total={data?.total ?? 0}
        onPageChange={kamStranica}
        emptyTitle={prazno.title}
        emptyHint={prazno.hint}
      />

      {pitaMasovoIztrivane && (
        <Vapros
          title={`Изтриване на ${broyTermini(izbrani.length)}`}
          text={
            'Изтриването е окончателно. Термин, който продукти носят, се'
            + ' пропуска и остава — отчетът после казва кой и защо.'
          }
          confirmLabel="Изтрий"
          busy={masovoZayavka.isPending}
          onConfirm={() => masovoZayavka.mutate(izbrani)}
          onClose={() => setPitaMasovoIztrivane(false)}
        />
      )}

      {iztrivaneNa && (
        <Vapros
          title={`Изтриване на „${iztrivaneNa.name}“`}
          text="Изтриването е окончателно. Термин, който продукти носят, сървърът отказва."
          confirmLabel="Изтрий"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate(iztrivaneNa)}
          onClose={() => setIztrivaneNa(null)}
        />
      )}

      {mozheDaPishe && (
        <StoynostProzorec
          atributId={atributId}
          stoynostId={vDialog.id}
          mostra={mostra}
          otvoren={vDialog.otvoren}
          nachalna={redove.find((red) => red.id === vDialog.id) ?? null}
          onZatvori={() => setVDialog({ otvoren: false, id: null })}
          onZapisana={(zapis) => {
            setVDialog({ otvoren: false, id: null });
            setProblem(null);
            setSaobshtenie(
              vDialog.id === null
                ? `Терминът „${zapis.name}“ е добавен.`
                : `Терминът „${zapis.name}“ е записан.`,
            );
          }}
        />
      )}
    </>
  );
}
