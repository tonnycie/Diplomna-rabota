import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { imeNaVid, PODREDBA_ATRIBUTI, tarsiAtributi, VIDOVE } from '../api/atributi';
import type { AttributeListItem } from '../api/atributi';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';

const PAGE_SIZE = 25;

export function AtributiPage() {
  const { hasRole } = useAuth();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [search, setSearch] = useState('');
  const [vid, setVid] = useState('');
  const [rolya, setRolya] = useState('');
  const [isActive, setIsActive] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);

  const otlozhenoTarsene = useOtlozheno(search);

  // Двете отметки се питат с едно поле: атрибут е или ос, или филтър, или и
  // двете, а четири падащи списъка в лентата не се четат.
  const { data, isPending, error } = useQuery({
    queryKey: ['atributi', otlozhenoTarsene, vid, rolya, isActive, sort, desc, page],
    queryFn: () =>
      tarsiAtributi({
        search: otlozhenoTarsene,
        kind: vid,
        groupId: '',
        isVariantAxis: rolya === 'os' ? 'true' : '',
        isFilterable: rolya === 'filtar' ? 'true' : '',
        isActive,
        sort,
        desc,
        page,
        pageSize: PAGE_SIZE,
      }),
    placeholderData: (predishni) => predishni,
  });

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

    setPage(1);
  }

  const columns: TableColumn<AttributeListItem>[] = [
    {
      key: PODREDBA_ATRIBUTI.name,
      header: 'Атрибут',
      sortable: true,
      render: (red) => (
        <Link to={`/atributi/${red.id}`} className="tabl__vrazka">
          {red.name}
        </Link>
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
          {red.isVariantAxis && <span className="atr-znak atr-znak--os">ос</span>}
          {red.isFilterable && <span className="atr-znak">филтър</span>}
          {!red.isVariantAxis && !red.isFilterable && (
            <span style={{ color: 'var(--line)' }}>спецификация</span>
          )}
        </span>
      ),
    },
    {
      key: PODREDBA_ATRIBUTI.values,
      header: 'Стойности',
      sortable: true,
      align: 'right',
      render: (red) => (red.valueCount > 0 ? red.valueCount : '—'),
    },
    {
      key: 'isActive',
      header: 'Състояние',
      render: (red) =>
        red.isActive ? 'активен' : <span style={{ color: 'var(--error)' }}>скрит</span>,
    },
  ];

  return (
    <DataTablePage
      title="Атрибути"
      description="Четвъртата ос: свойството. Перото и цветът правят варианти, останалите са филтри и спецификации."
      primaryAction={
        <>
          <Link to="/atributi/grupi" className="tabl__vrazka">
            Групи
          </Link>

          {mozheDaPishe && (
            <Link to="/atributi/nov" className="tabl__butone">
              Нов атрибут
            </Link>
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
              setPage(1);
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
              setPage(1);
            }}
          >
            <option value="">Всички роли</option>
            <option value="os">Оси на варианти</option>
            <option value="filtar">Филтри</option>
          </select>

          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 170px', minWidth: 0 }}
            value={isActive}
            aria-label="Състояние"
            onChange={(event) => {
              setIsActive(event.target.value);
              setPage(1);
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
        setPage(1);
      }}
      searchPlaceholder="Търси по име или адрес…"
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
      emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма атрибути'}
      emptyHint={
        error
          ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
          : 'Изчисти търсенето или добави първия атрибут — „Дебелина на перото“ е добро начало.'
      }
    />
  );
}
