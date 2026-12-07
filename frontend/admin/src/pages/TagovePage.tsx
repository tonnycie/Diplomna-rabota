import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { kogaPalno } from '../api/audit';
import { PODREDBA_TAGOVE, tarsiTagove, vidPaleno, VIDOVE_SPISAK, VIDOVE_TAG } from '../api/tagove';
import type { TagListItem } from '../api/tagove';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';

const PAGE_SIZE = 25;

export function TagovePage() {
  const { hasRole } = useAuth();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [search, setSearch] = useState('');
  const [kind, setKind] = useState('');
  const [isActive, setIsActive] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);

  const otlozhenoTarsene = useOtlozheno(search);

  const { data, isPending, error } = useQuery({
    queryKey: ['tagove', otlozhenoTarsene, kind, isActive, sort, desc, page],
    queryFn: () =>
      tarsiTagove({
        search: otlozhenoTarsene,
        kind,
        isActive,
        sort,
        desc,
        page,
        pageSize: PAGE_SIZE,
      }),
    placeholderData: (predishni) => predishni,
  });

  function podredi(klyuch: string) {
    if (klyuch === sort) {
      setDesc((predishno) => !predishno);
    } else {
      setSort(klyuch);
      setDesc(false);
    }

    setPage(1);
  }

  const columns: TableColumn<TagListItem>[] = [
    {
      key: PODREDBA_TAGOVE.name,
      header: 'Таг',
      sortable: true,
      render: (red) => (
        <Link to={`/tagove/${red.id}`} className="tabl__vrazka">
          {red.name}
        </Link>
      ),
    },
    {
      key: PODREDBA_TAGOVE.kind,
      header: 'Вид',
      sortable: true,
      render: (red) => vidPaleno(red.kind),
    },
    {
      key: PODREDBA_TAGOVE.slug,
      header: 'Адрес',
      sortable: true,
      render: (red) => <span style={{ color: 'var(--ink2)' }}>{red.slug}</span>,
    },
    {
      key: 'isActive',
      header: 'Състояние',
      render: (red) =>
        red.isActive ? 'активен' : <span style={{ color: 'var(--error)' }}>скрит</span>,
    },
    {
      key: PODREDBA_TAGOVE.createdAt,
      header: 'Създаден',
      sortable: true,
      align: 'right',
      render: (red) => kogaPalno(red.createdAt),
    },
  ];

  return (
    <DataTablePage
      title="Тагове"
      description="Третата ос: за какво се купува. Поводът и получателят не са подкатегории — така купувачът може да комбинира и двете с цена."
      primaryAction={
        mozheDaPishe ? (
          <Link to="/tagove/nov" className="tabl__butone">
            Нов таг
          </Link>
        ) : undefined
      }
      filters={
        <>
          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 170px', minWidth: 0 }}
            value={kind}
            aria-label="Вид"
            onChange={(event) => {
              setKind(event.target.value);
              setPage(1);
            }}
          >
            <option value="">Всички видове</option>

            {VIDOVE_SPISAK.map((vid) => (
              <option key={vid} value={vid}>
                {VIDOVE_TAG[vid]}
              </option>
            ))}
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
      emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма тагове'}
      emptyHint={
        error
          ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
          : 'Изчисти филтрите или добави първия таг.'
      }
    />
  );
}
