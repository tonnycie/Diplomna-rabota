import { useState } from 'react';
import type { ReactNode } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import {
  imeNaVid,
  iztriyAtribut,
  PODREDBA_ATRIBUTI,
  tarsiAtributi,
  VIDOVE,
  vidSpored,
} from '../api/atributi';
import type { AttributeListItem } from '../api/atributi';
import { opishiGreshka } from '../api/greshki';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';
import { NovAtributProzorec } from './NovAtributProzorec';

// Ховър действията под името и съобщенията носят листа на продуктите (Р179),
// както при категориите. Свои стилове за това няма.
import './Produkti.css';

const PAGE_SIZE = 25;

export function AtributiPage() {
  const { hasRole } = useAuth();
  const kesh = useQueryClient();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [search, setSearch] = useState('');
  const [vid, setVid] = useState('');
  const [rolya, setRolya] = useState('');
  const [isActive, setIsActive] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);
  const [iztrivaneNa, setIztrivaneNa] = useState<AttributeListItem | null>(null);
  const [dobavyane, setDobavyane] = useState(false);
  const [saobshtenie, setSaobshtenie] = useState<ReactNode>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const otlozhenoTarsene = useOtlozheno(search);

  const { data, isPending, error } = useQuery({
    queryKey: ['atributi', otlozhenoTarsene, vid, rolya, isActive, sort, desc, page],
    queryFn: () =>
      tarsiAtributi({
        search: otlozhenoTarsene,
        kind: vid,
        groupId: '',
        isVariantAxis: '',
        isFilterable: rolya === 'filtar' ? 'true' : '',
        isActive,
        sort,
        desc,
        page,
        pageSize: PAGE_SIZE,
      }),
    placeholderData: (predishni) => predishni,
  });

  const iztrivane = useMutation({
    mutationFn: (red: AttributeListItem) => iztriyAtribut(red.id),
    onSuccess: async (broyStoynosti, red) => {
      setIztrivaneNa(null);
      setProblem(null);

      // Броят идва от DELETE отговора — чак СЛЕД изтриването, за успешното
      // съобщение. Преди него диалогът пита с valueCount на реда.
      setSaobshtenie(
        broyStoynosti > 0
          ? `„${red.name}“ е изтрит заедно с ${
              broyStoynosti === 1 ? '1 стойност' : `${broyStoynosti} стойности`
            }.`
          : `„${red.name}“ е изтрит.`,
      );

      await kesh.invalidateQueries({ queryKey: ['atributi'] });
    },
    onError: (greshka) => {
      setIztrivaneNa(null);
      setSaobshtenie(null);

      // Атрибут в употреба: сървърът отказва с 409 и казва колко варианта и
      // спецификации го носят — съобщението му се показва, както е.
      setProblem(opishiGreshka(greshka, 'Атрибутът вече го няма.'));
    },
  });

  /** Съобщението стои до следващото действие на човека. */
  function kamStranica(nomer: number) {
    setPage(nomer);
    setSaobshtenie(null);
    setProblem(null);
  }

  /**
   * Подредбата се сменя на сървъра, не в браузъра. Същият бутон втори път
   * обръща посоката — иначе няма как да се стигне до низходящо.
   */
  function podredi(klyuch: string) {
    if (klyuch === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(klyuch);
      setDesc(false);
    }

    kamStranica(1);
  }

  const columns: TableColumn<AttributeListItem>[] = [
    {
      key: PODREDBA_ATRIBUTI.name,
      header: 'Атрибут',
      sortable: true,
      render: (red) => (
        <div className="prod-ime">
          <span>
            <Link to={`/atributi/${red.id}`} className="tabl__vrazka">
              {red.name}
            </Link>
          </span>

          {/* Редът с действията под името, видим при посочване (Р179). */}
          {mozheDaPishe && (
            <div className="prod-deystviya">
              <Link to={`/atributi/${red.id}`} aria-label={`Редактиране: ${red.name}`}>
                Редактиране
              </Link>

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
      key: PODREDBA_ATRIBUTI.slug,
      header: 'Адрес',
      sortable: true,
      render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.slug}</span>,
    },
    {
      key: PODREDBA_ATRIBUTI.kind,
      header: 'Вид',
      sortable: true,
      render: (red) => imeNaVid(red.inputKind),
    },
    {
      key: 'groupName',
      header: 'Група',
      render: (red) =>
        red.groupName ?? <span style={{ color: 'var(--line)' }}>без група</span>,
    },
    {
      key: 'rolya',
      header: 'Роля',
      render: (red) => (
        <span className="atr-rolya">
          {red.isFilterable ? (
            <span className="atr-znak">филтър</span>
          ) : (
            <span style={{ color: 'var(--line)' }}>спецификация</span>
          )}
        </span>
      ),
    },
    {
      // Броят и прегледът в една колона: „12 — EF, F, M…“. Подредбата е
      // старата, по броя. Под прегледа, при посочване — вратата към новата
      // страница с термините.
      key: PODREDBA_ATRIBUTI.values,
      header: 'Термини',
      sortable: true,
      render: (red) => {
        const nosiRechnik = vidSpored(red.inputKind)?.rechnik === true;

        return (
          <div className="prod-ime">
            <span>
              {red.valueCount > 0 ? (
                <>
                  {red.valueCount} —{' '}
                  <span className="prod-otryazan" title={red.valuesPreview ?? undefined}>
                    {red.valuesPreview}
                  </span>
                  {red.valuesPreviewMore && '…'}
                </>
              ) : (
                '—'
              )}
            </span>

            {/* Видът без речник няма какво да конфигурира — там връзка няма. */}
            {nosiRechnik && (
              <div className="prod-deystviya">
                <Link
                  to={`/atributi/${red.id}/termini`}
                  aria-label={`Конфигуриране на термини: ${red.name}`}
                >
                  Конфигуриране на термини
                </Link>
              </div>
            )}
          </div>
        );
      },
    },
    {
      key: 'isActive',
      header: 'Състояние',
      render: (red) =>
        red.isActive ? 'активен' : <span style={{ color: 'var(--error)' }}>скрит</span>,
    },
  ];

  return (
    <>
      <DataTablePage
        title="Атрибути"
        description="Свойствата на продуктите: филтрите в магазина и спецификациите."
        primaryAction={
          <>
            <Link to="/atributi/grupi" className="tabl__vrazka">
              Групи
            </Link>

            {/* Бутонът отваря поп-ъпа; прекият адрес /atributi/nov остава жив
                за отметки и споделени връзки. */}
            {mozheDaPishe && (
              <button
                type="button"
                className="tabl__butone"
                onClick={() => setDobavyane(true)}
              >
                Нов атрибут
              </button>
            )}
          </>
        }
        filters={
          <>
            <select
              className="tabl__tarsene"
              style={{ flex: '0 0 210px', minWidth: 0 }}
              value={vid}
              aria-label="Вид на въвеждане"
              onChange={(event) => {
                setVid(event.target.value);
                kamStranica(1);
              }}
            >
              <option value="">Всички видове</option>
              {VIDOVE.map((edin) => (
                <option key={edin.kod} value={edin.kod}>
                  {edin.etiket}
                </option>
              ))}
            </select>

            <select
              className="tabl__tarsene"
              style={{ flex: '0 0 180px', minWidth: 0 }}
              value={rolya}
              aria-label="Роля"
              onChange={(event) => {
                setRolya(event.target.value);
                kamStranica(1);
              }}
            >
              <option value="">Всички роли</option>
              <option value="filtar">Филтри</option>
            </select>

            <select
              className="tabl__tarsene"
              style={{ flex: '0 0 170px', minWidth: 0 }}
              value={isActive}
              aria-label="Състояние"
              onChange={(event) => {
                setIsActive(event.target.value);
                kamStranica(1);
              }}
            >
              <option value="">Активни и скрити</option>
              <option value="true">Само активни</option>
              <option value="false">Само скрити</option>
            </select>
          </>
        }
        search={search}
        onSearchChange={(stoynost) => {
          setSearch(stoynost);
          kamStranica(1);
        }}
        searchPlaceholder="Търси по име или адрес…"
        resultsNote={
          <div className="prod-belezhki">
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
        columns={columns}
        rows={data?.items ?? []}
        rowId={(red) => red.id}
        rowLabel={(red) => red.name}
        sortKey={sort}
        sortAsc={!desc}
        onSort={podredi}
        selectable={false}
        page={data?.page ?? page}
        pageSize={PAGE_SIZE}
        total={data?.total ?? 0}
        onPageChange={kamStranica}
        emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма атрибути'}
        emptyHint={
          error
            ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
            : 'Изчисти търсенето или добави първия атрибут — „Дебелина на перото“ е добро начало.'
        }
      />

      {/* Диалогът пита с броя стойности ПРЕДИ изтриването — от реда, защото
          DELETE връща броя чак след него. */}
      {iztrivaneNa && (
        <Vapros
          title={`Изтриване на „${iztrivaneNa.name}“`}
          text={
            iztrivaneNa.valueCount > 0
              ? `Заедно с атрибута си отиват и ${
                  iztrivaneNa.valueCount === 1
                    ? '1 стойност'
                    : `${iztrivaneNa.valueCount} стойности`
                }. Изтриването е окончателно. Атрибут, който продукти носят, сървърът отказва.`
              : 'Изтриването е окончателно. Атрибут, който продукти носят, сървърът отказва.'
          }
          confirmLabel="Изтрий"
          busy={iztrivane.isPending}
          onConfirm={() => iztrivane.mutate(iztrivaneNa)}
          onClose={() => setIztrivaneNa(null)}
        />
      )}

      {mozheDaPishe && (
        <NovAtributProzorec
          otvoren={dobavyane}
          onZatvori={() => setDobavyane(false)}
          onSazdaden={(zapis) => {
            setDobavyane(false);
            setProblem(null);
            setSaobshtenie(
              <>
                Атрибутът „{zapis.name}“ е създаден.{' '}
                <Link to={`/atributi/${zapis.id}`} className="tabl__vrazka">
                  Настрой атрибута
                </Link>
              </>,
            );
          }}
        />
      )}
    </>
  );
}
