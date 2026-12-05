import { useState } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { kogaPalno } from '../api/audit';
import { SASTOYANIE_TEKST, sastoyanieNaProfil, tarsiPotrebiteli } from '../api/users';
import type { SastoyanieKod, UserListItem } from '../api/users';
import { ROLES } from '../auth/AuthProvider';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';

const PAGE_SIZE = 25;

export function PotrebiteliPage() {
  const [search, setSearch] = useState('');
  const [role, setRole] = useState('');
  const [isActive, setIsActive] = useState('');
  const [page, setPage] = useState(1);

  const otlozhenoTarsene = useOtlozheno(search);

  const { data, isPending, error } = useQuery({
    queryKey: ['potrebiteli', otlozhenoTarsene, role, isActive, page],
    queryFn: () =>
      tarsiPotrebiteli({
        search: otlozhenoTarsene,
        role,
        isActive,
        page,
        pageSize: PAGE_SIZE,
      }),

    // Старата страница остава на екрана, докато новата пътува. Иначе при
    // всяко „Напред“ таблицата изчезва и се връща — на бавна връзка това
    // мига като счупено.
    placeholderData: (predishni) => predishni,
  });

  const columns: TableColumn<UserListItem>[] = [
    {
      key: 'email',
      header: 'Имейл',
      render: (red) => (
        <Link to={`/potrebiteli/${red.id}`} className="tabl__vrazka">
          {red.email}
        </Link>
      ),
    },
    {
      key: 'fullName',
      header: 'Име',
      render: (red) => red.fullName || <span style={{ color: 'var(--ink2)' }}>—</span>,
    },
    {
      key: 'role',
      header: 'Роля',
      render: (red) => red.role ?? <span style={{ color: 'var(--ink2)' }}>без роля</span>,
    },
    {
      key: 'state',
      header: 'Състояние',
      render: (red) => {
        const kod = sastoyanieNaProfil(red);

        return <span style={{ color: CVYAT[kod] }}>{SASTOYANIE_TEKST[kod]}</span>;
      },
    },
    {
      key: 'lastLoginAt',
      header: 'Последно влизане',
      align: 'right',
      render: (red) => kogaPalno(red.lastLoginAt),
    },
  ];

  return (
    <DataTablePage
      title="Потребители"
      // Подредбата е по имейл и сървърът не приема друга. По-добре да се
      // каже, отколкото главите на колоните да обещават сортиране, което
      // ще нареди само двайсет и петте реда на тази страница.
      description="Хората с достъп до панела. Подредени по имейл."
      primaryAction={
        <Link to="/potrebiteli/nov" className="tabl__butone">
          Покани човек
        </Link>
      }
      filters={
        <>
          <select
            className="tabl__tarsene"
            style={{ flex: '0 0 190px', minWidth: 0 }}
            value={role}
            aria-label="Роля"
            onChange={(event) => {
              setRole(event.target.value);
              setPage(1);
            }}
          >
            <option value="">Всички роли</option>
            <option value={ROLES.administrator}>{ROLES.administrator}</option>
            <option value={ROLES.manager}>{ROLES.manager}</option>
            <option value={ROLES.editor}>{ROLES.editor}</option>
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
            <option value="">Активни и изключени</option>
            <option value="true">Само активни</option>
            <option value="false">Само изключени</option>
          </select>
        </>
      }
      search={search}
      onSearchChange={(value) => {
        setSearch(value);
        setPage(1);
      }}
      searchPlaceholder="Търси по имейл или име…"
      columns={columns}
      rows={data?.items ?? []}
      rowId={(red) => red.id}
      sortKey={null}
      sortAsc
      onSort={() => undefined}
      // Няма масово действие: сървърът няма крайна точка, която изключва
      // няколко профила наведнъж, а да го имитирам с двайсет и пет отделни
      // заявки значи част от тях да откажат и човекът да гадае кои.
      selectable={false}
      page={data?.page ?? page}
      pageSize={PAGE_SIZE}
      total={data?.total ?? 0}
      onPageChange={setPage}
      emptyTitle={zaglavieNaPraznoto(isPending, error)}
      emptyHint={
        error
          ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
          : 'Изчисти търсенето или смени филтрите.'
      }
    />
  );
}

/** Представянето в таблицата: само цвят, текстът идва от общата таблица. */
const CVYAT: Record<SastoyanieKod, string | undefined> = {
  aktiven: undefined,
  chaka_pokana: 'var(--gold-dark)',
  izklyuchen: 'var(--error)',
};

function zaglavieNaPraznoto(isPending: boolean, error: unknown): string {
  if (error) {
    return 'Списъкът не се зареди';
  }

  return isPending ? 'Зареждане…' : 'Няма потребители по тези филтри';
}
