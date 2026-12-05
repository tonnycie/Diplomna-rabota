import { useState } from 'react';
import { useQuery } from '@tanstack/react-query';

import { DEYSTVIYA_ZA_FILTAR, kogaPalno, opishiDeystvie, tarsiDnevnik } from '../api/audit';
import type { AuditEntry } from '../api/audit';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';

const PAGE_SIZE = 50;

export function DnevnikPage() {
  const [search, setSearch] = useState('');
  const [action, setAction] = useState('');
  const [page, setPage] = useState(1);

  const otlozhenoTarsene = useOtlozheno(search);

  const { data, isPending, error } = useQuery({
    queryKey: ['dnevnik', otlozhenoTarsene, action, page],
    queryFn: () =>
      tarsiDnevnik({ search: otlozhenoTarsene, action, page, pageSize: PAGE_SIZE }),
    placeholderData: (predishni) => predishni,
  });

  const columns: TableColumn<AuditEntry>[] = [
    { key: 'occurredAt', header: 'Кога', render: (red) => kogaPalno(red.occurredAt) },
    {
      key: 'userEmail',
      header: 'Кой',
      render: (red) => (
        // „система“ стои там, където няма влязъл потребител: сеед, фонова
        // задача. Показва се по-тихо, за да се различава от истински човек.
        <span style={{ color: red.userId ? undefined : 'var(--ink2)' }}>{red.userEmail}</span>
      ),
    },
    { key: 'action', header: 'Действие', render: (red) => opishiDeystvie(red.action) },
    {
      key: 'entityType',
      header: 'Обект',
      render: (red) => red.entityType ?? <span style={{ color: 'var(--ink2)' }}>—</span>,
    },
    {
      key: 'ip',
      header: 'Адрес',
      render: (red) => red.ip ?? <span style={{ color: 'var(--ink2)' }}>—</span>,
    },
    {
      key: 'changes',
      header: 'Промени',
      render: (red) => <Promeni surovo={red.changes} />,
    },
  ];

  return (
    <DataTablePage
      title="Дневник"
      description="Кой какво е направил. Записите не се трият и не се променят — само се добавят."
      search={search}
      onSearchChange={(value) => {
        setSearch(value);
        setPage(1);
      }}
      searchPlaceholder="Търси по имейл…"
      filters={
        <select
          className="tabl__tarsene"
          style={{ flex: '0 0 230px', minWidth: 0 }}
          value={action}
          aria-label="Действие"
          onChange={(event) => {
            setAction(event.target.value);
            setPage(1);
          }}
        >
          <option value="">Всички действия</option>
          {DEYSTVIYA_ZA_FILTAR.map((deystvie) => (
            <option key={deystvie.kod} value={deystvie.kod}>
              {deystvie.tekst}
            </option>
          ))}
        </select>
      }
      columns={columns}
      rows={data?.items ?? []}
      rowId={(red) => red.id}
      sortKey={null}
      sortAsc={false}
      onSort={() => undefined}
      // Дневникът е винаги по време, най-новото отгоре — друга подредба на
      // append-only запис няма смисъл, а и сървърът не приема такава.
      selectable={false}
      page={data?.page ?? page}
      pageSize={PAGE_SIZE}
      total={data?.total ?? 0}
      onPageChange={setPage}
      emptyTitle={error ? 'Дневникът не се зареди' : isPending ? 'Зареждане…' : 'Няма записи по тези филтри'}
      emptyHint={
        error
          ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
          : 'Изчисти търсенето или смени действието.'
      }
    />
  );
}

/**
 * Промените са JSON от автоматичния запис. Разгъват се по желание: в таблица
 * с петдесет реда разгънатият запис изяжда екрана, а сгънатият не казва
 * нищо, затова не може да се избира само едното.
 */
function Promeni({ surovo }: { surovo: string | null }) {
  if (!surovo) {
    return <span style={{ color: 'var(--ink2)' }}>—</span>;
  }

  return (
    <details>
      <summary style={{ cursor: 'pointer', color: 'var(--ink2)', fontSize: 13 }}>виж</summary>
      <pre
        style={{
          margin: '6px 0 0',
          maxWidth: 420,
          overflowX: 'auto',
          fontSize: 12,
          lineHeight: 1.45,
          whiteSpace: 'pre-wrap',
          wordBreak: 'break-word',
        }}
      >
        {krasiv(surovo)}
      </pre>
    </details>
  );
}

function krasiv(surovo: string): string {
  try {
    return JSON.stringify(JSON.parse(surovo), null, 2);
  } catch {
    // Ако някога в колоната попадне нещо, което не е JSON, по-добре да се
    // види както е, отколкото редът да изчезне.
    return surovo;
  }
}
