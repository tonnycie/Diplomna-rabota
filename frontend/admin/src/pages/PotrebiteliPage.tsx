import { useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import {
  SASTOYANIE_TEKST,
  iztriyPotrebitel,
  izpratiPokanaOtnovo,
  izpratiVrazkaZaParola,
  sastoyanieNaProfil,
  tarsiPotrebiteli,
  vzemiBroyachiteNaPotrebitelite,
} from '../api/users';
import type { UserListItem } from '../api/users';
import { ProfilnaSnimka } from '../components/ProfilnaSnimka';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import { useOtlozheno } from '../hooks/useOtlozheno';
import './Produkti.css';
import './Potrebiteli.css';

const PAGE_SIZE = 25;

export function PotrebiteliPage() {
  const kesh = useQueryClient();

  const [search, setSearch] = useState('');
  const [role, setRole] = useState('');
  const [isActive, setIsActive] = useState('');
  const [page, setPage] = useState(1);

  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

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

    // Старата страница остава на екрана, докато новата пътува — иначе при
    // всяко „Напред“ таблицата мига като счупена.
    placeholderData: (predishni) => predishni,
  });

  // Броячите по роля (решение 2): динамично от базата, само ролите с поне
  // един човек. Ключът започва с „potrebiteli“, за да се опреснят заедно със
  // списъка след всяко действие.
  const { data: broyachi } = useQuery({
    queryKey: ['potrebiteli', 'broyachi'],
    queryFn: vzemiBroyachiteNaPotrebitelite,
  });

  /** Краят на действие от реда: съобщение или причината за отказа. */
  async function priklyuchi(dobre: string | null, otkaz: string | null) {
    setSaobshtenie(dobre);
    setProblem(otkaz);

    await kesh.invalidateQueries({ queryKey: ['potrebiteli'] });
  }

  function izberiRolya(nova: string) {
    setRole(nova);
    setPage(1);
  }

  const columns: TableColumn<UserListItem>[] = [
    {
      key: 'username',
      header: 'Потребителско име',
      render: (red) => (
        <div className="potr-ime">
          <ProfilnaSnimka url={red.avatarUrl} ime={red.username} razmer={28} />

          <div className="potr-ime__dyasno">
            <div className="potr-ime__red">
              <Link to={`/potrebiteli/${red.id}`} className="tabl__vrazka">
                {red.username}
              </Link>
              <Badzh red={red} />
            </div>

            <PotrebitelDeystviya red={red} onDone={priklyuchi} />
          </div>
        </div>
      ),
    },
    {
      key: 'email',
      header: 'Имейл',
      render: (red) => red.email,
    },
    {
      key: 'role',
      header: 'Роля',
      render: (red) => red.role ?? <span style={{ color: 'var(--ink2)' }}>без роля</span>,
    },
    {
      key: 'orders',
      header: 'Поръчки',
      align: 'right',
      // Броят по имейл, по правилото на Р160 (решение 4).
      render: (red) => red.orders,
    },
  ];

  return (
    <DataTablePage
      title="Потребители"
      description="Всички профили — служители и клиенти. Подредени по потребителско име."
      titleActions={
        <Link to="/potrebiteli/nov" className="tabl__butone">
          Добави потребител
        </Link>
      }
      statusBar={
        <div className="prod-red">
          <nav className="prod-red__sastoyaniya" aria-label="Потребители по роля">
            <button
              type="button"
              className="prod-red__vrazka potr-broyach"
              aria-current={role === '' ? 'page' : undefined}
              onClick={() => izberiRolya('')}
            >
              Всички{broyachi && ` (${broyachi.total})`}
            </button>

            {(broyachi?.roles ?? []).map((broyach) => (
              <button
                key={broyach.role}
                type="button"
                className="prod-red__vrazka potr-broyach"
                aria-current={role === broyach.role ? 'page' : undefined}
                onClick={() => izberiRolya(broyach.role)}
              >
                {broyach.role} ({broyach.count})
              </button>
            ))}
          </nav>
        </div>
      }
      filters={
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
      }
      search={search}
      onSearchChange={(value) => {
        setSearch(value);
        setPage(1);
      }}
      searchPlaceholder="Търси по име, потребителско име или имейл…"
      resultsNote={
        <>
          {saobshtenie && (
            <p className="potr-sabshtenie" role="status">
              {saobshtenie}
            </p>
          )}
          {problem && (
            <p className="potr-sabshtenie potr-sabshtenie--problem" role="alert">
              {problem}
            </p>
          )}
        </>
      }
      columns={columns}
      rows={data?.items ?? []}
      rowId={(red) => red.id}
      sortKey={null}
      sortAsc
      onSort={() => undefined}
      // Няма масово действие: сървърът няма крайна точка, която изключва
      // няколко профила наведнъж.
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

/** Баджът до името (решение 3): показва се само извънредното състояние. */
function Badzh({ red }: { red: UserListItem }) {
  const kod = sastoyanieNaProfil(red);

  if (kod === 'aktiven') {
    return null;
  }

  return (
    <span className={`potr-badzh potr-badzh--${kod}`}>{SASTOYANIE_TEKST[kod]}</span>
  );
}

interface DeystviyaProps {
  red: UserListItem;
  onDone: (dobre: string | null, otkaz: string | null) => Promise<void>;
}

/**
 * Действията на реда при посочване/фокус — моделът на „Продукти“ (Р179):
 * Редактиране | Изтриване | Парола. Изтриването пита в диалог; при 409
 * панелът показва причината от сървъра (себе си, последен администратор,
 * профил с поръчки).
 */
function PotrebitelDeystviya({ red, onDone }: DeystviyaProps) {
  const [pita, setPita] = useState(false);

  const iztriy = useMutation({
    mutationFn: () => iztriyPotrebitel(red.id),
    onSuccess: async () => {
      setPita(false);
      await onDone(`Профилът „${red.username}“ е изтрит. Дневникът пази действията му.`, null);
    },
    onError: async (greshka: unknown) => {
      setPita(false);
      await onDone(null, opishiGreshka(greshka));
    },
  });

  const parola = useMutation({
    mutationFn: () =>
      red.hasPassword ? izpratiVrazkaZaParola(red.id) : izpratiPokanaOtnovo(red.id),
    onSuccess: () =>
      onDone(
        red.hasPassword
          ? `Връзката за смяна на паролата е изпратена на ${red.email}.`
          : `Поканата е изпратена отново на ${red.email}. Старата връзка вече не важи.`,
        null,
      ),
    onError: (greshka: unknown) => onDone(null, opishiGreshka(greshka)),
  });

  return (
    <>
      <div
        className="prod-deystviya prod-deystviya--koshche"
        aria-busy={iztriy.isPending || parola.isPending}
      >
        <Link to={`/potrebiteli/${red.id}`} aria-label={`Редактиране: ${red.username}`}>
          Редактиране
        </Link>

        <button
          type="button"
          className="prod-deystviya__opasno"
          aria-label={`Изтриване: ${red.username}`}
          onClick={() => setPita(true)}
        >
          Изтриване
        </button>

        {/* Р9: админът никога не вижда и не задава парола — само праща
            връзка; за чакащ покана — самата покана наново. */}
        <button
          type="button"
          aria-label={`Парола: ${red.username}`}
          disabled={parola.isPending}
          onClick={() => parola.mutate()}
        >
          {red.hasPassword ? 'Парола' : 'Покана отново'}
        </button>
      </div>

      {pita && (
        <Vapros
          title={`Изтриване на „${red.username}“`}
          text="Профилът, адресите и количката му се изтриват и не могат да се върнат. Дневникът на действията остава. Ако има поръчки, сървърът ще откаже — тогава изключи профила вместо това."
          confirmLabel="Изтрий профила"
          busy={iztriy.isPending}
          onConfirm={() => iztriy.mutate()}
          onClose={() => setPita(false)}
        />
      )}
    </>
  );
}

function opishiGreshka(problem: unknown): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  if (problem.status === 404) {
    return 'Такъв профил няма. Може да е изтрит, докато страницата е била отворена.';
  }

  // 409 носи причината от сървъра: „има поръчки“, „последният активен
  // администратор“, „собственият профил“. Тя е по-точна от всичко, което
  // панелът би могъл да отгатне.
  return problem.message;
}

function zaglavieNaPraznoto(isPending: boolean, error: unknown): string {
  if (error) {
    return 'Списъкът не се зареди';
  }

  return isPending ? 'Зареждане…' : 'Няма потребители по тези филтри';
}
