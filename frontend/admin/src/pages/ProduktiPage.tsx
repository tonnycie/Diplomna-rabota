import { useMemo, useState } from 'react';
import { Link } from 'react-router';

import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { DEMO_PRODUKTI } from '../demo/produkti';
import type { DemoProdukt } from '../demo/produkti';

const PAGE_SIZE = 5;

const eur = new Intl.NumberFormat('bg-BG', { style: 'currency', currency: 'EUR' });

export function ProduktiPage() {
  const [search, setSearch] = useState('');
  const [sortKey, setSortKey] = useState<string | null>('name');
  const [sortAsc, setSortAsc] = useState(true);
  const [page, setPage] = useState(1);
  const [selected, setSelected] = useState<string[]>([]);
  const [status, setStatus] = useState('');

  const filtered = useMemo(() => {
    const needle = search.trim().toLowerCase();

    const base = DEMO_PRODUKTI.filter((row) => {
      const matchesSearch =
        needle.length === 0 ||
        row.name.toLowerCase().includes(needle) ||
        row.sku.toLowerCase().includes(needle);

      return matchesSearch && (status === '' || row.status === status);
    });

    if (!sortKey) {
      return base;
    }

    return [...base].sort((left, right) => {
      const a = left[sortKey as keyof DemoProdukt];
      const b = right[sortKey as keyof DemoProdukt];
      const result = typeof a === 'number' && typeof b === 'number'
        ? a - b
        : String(a).localeCompare(String(b), 'bg');

      return sortAsc ? result : -result;
    });
  }, [search, sortKey, sortAsc, status]);

  const rows = filtered.slice((page - 1) * PAGE_SIZE, page * PAGE_SIZE);

  const columns: TableColumn<DemoProdukt>[] = [
    { key: 'sku', header: 'Код', sortable: true, render: (row) => row.sku },
    {
      key: 'name',
      header: 'Име',
      sortable: true,
      render: (row) => (
        <Link to={`/produkti/${row.id}`} className="tabl__vrazka">
          {row.name}
        </Link>
      ),
    },
    { key: 'category', header: 'Категория', sortable: true, render: (row) => row.category },
    {
      key: 'price',
      header: 'Цена',
      sortable: true,
      align: 'right',
      render: (row) => eur.format(row.price),
    },
    {
      key: 'stock',
      header: 'Наличност',
      sortable: true,
      align: 'right',
      render: (row) => (
        <span style={{ color: row.stock === 0 ? 'var(--error)' : undefined }}>{row.stock}</span>
      ),
    },
    { key: 'status', header: 'Състояние', sortable: true, render: (row) => row.status },
  ];

  function onSort(key: string) {
    if (sortKey === key) {
      setSortAsc((value) => !value);
      return;
    }

    setSortKey(key);
    setSortAsc(true);
  }

  return (
    <DataTablePage
      title="Продукти"
      description="Примерни данни — в Етап 5 идват от базата."
      primaryAction={
        <Link to="/produkti/nov" className="tabl__butone">
          Нов продукт
        </Link>
      }
      filters={
        <select
          className="tabl__tarsene"
          style={{ flex: '0 0 190px', minWidth: 0 }}
          value={status}
          aria-label="Състояние"
          onChange={(event) => {
            setStatus(event.target.value);
            setPage(1);
          }}
        >
          <option value="">Всички състояния</option>
          <option value="Публикуван">Публикуван</option>
          <option value="Чернова">Чернова</option>
          <option value="Скрит">Скрит</option>
        </select>
      }
      search={search}
      onSearchChange={(value) => {
        setSearch(value);
        setPage(1);
      }}
      searchPlaceholder="Търси по име или код…"
      columns={columns}
      rows={rows}
      rowId={(row) => row.id}
      sortKey={sortKey}
      sortAsc={sortAsc}
      onSort={onSort}
      selected={selected}
      onSelectedChange={setSelected}
      bulkActions={
        <>
          <button type="button" className="tabl__butone">
            Публикувай
          </button>
          <button type="button" className="tabl__butone">
            Скрий
          </button>
        </>
      }
      page={page}
      pageSize={PAGE_SIZE}
      total={filtered.length}
      onPageChange={setPage}
      emptyTitle="Няма продукти по тези филтри"
      emptyHint="Изчисти търсенето или смени състоянието."
    />
  );
}