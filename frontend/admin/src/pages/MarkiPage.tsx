import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { kogaPalno } from '../api/audit';
import { PODREDBA_MARKI, tarsiMarki } from '../api/marki';
import type { BrandListItem } from '../api/marki';
import { ROLES, useAuth } from '../auth/AuthProvider';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';

const PAGE_SIZE = 25;

export function MarkiPage() {
  const { hasRole } = useAuth();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [search, setSearch] = useState('');
  const [isActive, setIsActive] = useState('');
  const [sort, setSort] = useState<string | null>(null);
  const [desc, setDesc] = useState(false);
  const [page, setPage] = useState(1);

  const otlozhenoTarsene = useOtlozheno(search);

  const { data, isPending, error } = useQuery({
    queryKey: ['marki', otlozhenoTarsene, isActive, sort, desc, page],
    queryFn: () =>
      tarsiMarki({ search: otlozhenoTarsene, isActive, sort, desc, page, pageSize: PAGE_SIZE }),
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

  const columns: TableColumn<BrandListItem>[] = [
    {
      key: PODREDBA_MARKI.name,
      header: 'Марка',
      sortable: true,
      render: (red) => (
        <Link to={`/marki/${red.id}`} className="tabl__vrazka">
          {red.name}
        </Link>
      ),
    },
    {
      key: PODREDBA_MARKI.slug,
      header: 'Адрес',
      sortable: true,
      render: (red) => <span style={{ color: 'var(--ink2)' }}>/marka/{red.slug}</span>,
    },
    {
      key: PODREDBA_MARKI.series,
      header: 'Серии',
      sortable: true,
      align: 'right',
      render: (red) => red.seriesCount,
    },
    {
      key: 'isActive',
      header: 'Състояние',
      render: (red) =>
        red.isActive
          ? 'активна'
          : <span style={{ color: 'var(--error)' }}>скрита</span>,
    },
    {
      key: PODREDBA_MARKI.createdAt,
      header: 'Създадена',
      sortable: true,
      align: 'right',
      render: (red) => kogaPalno(red.createdAt),
    },
  ];

  return (
    <DataTablePage
      title="Марки"
      description="Втората ос на каталога: кой е направил предмета. Сериите живеят в марката."
      primaryAction={
        mozheDaPishe ? (
          <Link to="/marki/nova" className="tabl__butone">
            Нова марка
          </Link>
        ) : undefined
      }
      filters={
        <select
          className="tabl__tarsene"
          style={{ flex: '0 0 190px', minWidth: 0 }}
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
      emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма марки'}
      emptyHint={
        error
          ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
          : 'Изчисти търсенето или добави първата марка.'
      }
    />
  );
}
