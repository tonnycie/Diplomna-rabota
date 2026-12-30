import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import {
  PRAVA,
  imeNaPravo,
  iztriyRolya,
  redaktirayRolya,
  sazdayRolya,
  vzemiRoli,
} from '../api/roli';
import type { Rolya } from '../api/roli';
import { Vapros } from '../components/Vapros';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';
import '../components/templates/FormPage.css';
import '../pages/TaksonomiyaForma.css';
import './Produkti.css';
import './Potrebiteli.css';

/**
 * Екранът „Роли“ (решение 8): ролите са записи с права по петте политики.
 * Вградените са системни и заключени; нови се създават, редактират и трият
 * оттук. Промяната на права важи от следващата заявка, без нов вход — това
 * пише и в бележката под таблицата.
 */
export function RoliPage() {
  const kesh = useQueryClient();

  const [forma, setForma] = useState<'nova' | Rolya | null>(null);
  const [triena, setTriena] = useState<Rolya | null>(null);
  const [saobshtenie, setSaobshtenie] = useState<string | null>(null);
  const [problem, setProblem] = useState<string | null>(null);

  const { data, isPending, error } = useQuery({ queryKey: ['roli'], queryFn: vzemiRoli });

  async function priklyuchi(dobre: string | null, otkaz: string | null) {
    setSaobshtenie(dobre);
    setProblem(otkaz);

    await kesh.invalidateQueries({ queryKey: ['roli'] });
  }

  const iztriy = useMutation({
    mutationFn: (rolya: Rolya) => iztriyRolya(rolya.id),
    onSuccess: async (_, rolya) => {
      setTriena(null);
      await priklyuchi(`Ролята „${rolya.name}“ е изтрита.`, null);
    },
    onError: async (greshka: unknown) => {
      setTriena(null);
      await priklyuchi(null, opishiGreshka(greshka));
    },
  });

  const roli = data ?? [];

  const columns: TableColumn<Rolya>[] = [
    {
      key: 'name',
      header: 'Роля',
      render: (rolya) => (
        <div className="potr-ime__dyasno">
          <div className="potr-ime__red">
            <strong>{rolya.name}</strong>
            {rolya.isSystem && <span className="potr-badzh potr-badzh--chaka_pokana">системна</span>}
          </div>

          {/* Системната е заключена (решение 8): нито права, нито име, нито
              триене — затова и действия не се показват. */}
          {!rolya.isSystem && (
            <div className="prod-deystviya prod-deystviya--koshche">
              <button
                type="button"
                aria-label={`Редактиране: ${rolya.name}`}
                onClick={() => setForma(rolya)}
              >
                Редактиране
              </button>
              <button
                type="button"
                className="prod-deystviya__opasno"
                aria-label={`Изтриване: ${rolya.name}`}
                onClick={() => setTriena(rolya)}
              >
                Изтриване
              </button>
            </div>
          )}
        </div>
      ),
    },
    {
      key: 'description',
      header: 'Описание',
      render: (rolya) =>
        rolya.description ?? <span style={{ color: 'var(--ink2)' }}>—</span>,
    },
    {
      key: 'policies',
      header: 'Права',
      render: (rolya) =>
        rolya.policies.length > 0 ? (
          rolya.policies.map(imeNaPravo).join(', ')
        ) : (
          <span style={{ color: 'var(--ink2)' }}>без права в панела</span>
        ),
    },
    {
      key: 'usersCount',
      header: 'Потребители',
      align: 'right',
      render: (rolya) => rolya.usersCount,
    },
  ];

  return (
    <>
      <DataTablePage
        title="Роли"
        description="Кой какво може в панела. Промяна на права важи веднага, без нов вход."
        titleActions={
          <button type="button" className="tabl__butone" onClick={() => setForma('nova')}>
            Добави роля
          </button>
        }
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
        rows={roli}
        rowId={(rolya) => rolya.id}
        sortKey={null}
        sortAsc
        onSort={() => undefined}
        selectable={false}
        page={1}
        pageSize={Math.max(roli.length, 1)}
        total={roli.length}
        onPageChange={() => undefined}
        emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма роли'}
        emptyHint={error ? 'Опресни страницата.' : ''}
      />

      {forma !== null && (
        <RolyaForma
          rolya={forma === 'nova' ? null : forma}
          onGotovo={async (kakvo) => {
            setForma(null);
            await priklyuchi(kakvo, null);
          }}
          onZatvori={() => setForma(null)}
        />
      )}

      {triena && (
        <Vapros
          title={`Изтриване на „${triena.name}“`}
          text="Ролята и правата ѝ се изтриват. Сървърът отказва, ако някой още я носи."
          confirmLabel="Изтрий ролята"
          busy={iztriy.isPending}
          onConfirm={() => iztriy.mutate(triena)}
          onClose={() => setTriena(null)}
        />
      )}
    </>
  );
}

interface FormaProps {
  /** Null значи нова роля; иначе редакция на несистемна. */
  rolya: Rolya | null;
  onGotovo: (saobshtenie: string) => Promise<void>;
  onZatvori: () => void;
}

/** Диалогът за нова роля и за редакция — името се сменя само при създаване. */
function RolyaForma({ rolya, onGotovo, onZatvori }: FormaProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  const [ime, setIme] = useState(rolya?.name ?? '');
  const [opisanie, setOpisanie] = useState(rolya?.description ?? '');
  const [prava, setPrava] = useState<string[]>(rolya?.policies ?? []);
  const [greshka, setGreshka] = useState<string | null>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const zapis = useMutation({
    mutationFn: () =>
      rolya === null
        ? sazdayRolya({
            name: ime.trim(),
            description: opisanie.trim() || null,
            policies: prava,
          })
        : redaktirayRolya(rolya.id, {
            description: opisanie.trim() || null,
            policies: prava,
          }),
    onSuccess: (zapisana) =>
      onGotovo(
        rolya === null
          ? `Ролята „${zapisana.name}“ е създадена.`
          : `Ролята „${zapisana.name}“ е записана. Промяната на правата важи веднага.`,
      ),
    onError: (problem: unknown) => setGreshka(opishiGreshka(problem)),
  });

  function vdigni(pravo: string, vdignato: boolean) {
    setPrava((predishni) =>
      vdignato ? [...predishni, pravo] : predishni.filter((red) => red !== pravo),
    );
  }

  return (
    <dialog
      ref={dialogRef}
      className="taks-forma__dialog"
      aria-label={rolya === null ? 'Нова роля' : `Редакция на ${rolya.name}`}
      onClose={onZatvori}
    >
      <h2>{rolya === null ? 'Нова роля' : `Редакция на „${rolya.name}“`}</h2>

      {greshka && (
        <p className="forma__greshka" role="alert">
          {greshka}
        </p>
      )}

      <form
        className="forma"
        onSubmit={(event) => {
          event.preventDefault();
          setGreshka(null);
          zapis.mutate();
        }}
      >
        <div className="forma__pole">
          <label className="forma__etiket" htmlFor="rolya-ime">
            Име <span aria-hidden="true">*</span>
          </label>
          <input
            id="rolya-ime"
            className="forma__vhod"
            value={ime}
            maxLength={100}
            required
            disabled={rolya !== null}
            onChange={(event) => setIme(event.target.value)}
          />
          {rolya !== null && (
            // Името е ключът в токените и в базата — не се сменя (решение 8).
            <p className="forma__podskazka">Името на роля не се сменя.</p>
          )}
        </div>

        <div className="forma__pole">
          <label className="forma__etiket" htmlFor="rolya-opisanie">
            Описание
          </label>
          <input
            id="rolya-opisanie"
            className="forma__vhod"
            value={opisanie}
            maxLength={300}
            onChange={(event) => setOpisanie(event.target.value)}
          />
        </div>

        <fieldset className="forma__pole" style={{ border: 0, padding: 0, margin: 0 }}>
          <legend className="forma__etiket">Права</legend>

          {PRAVA.map((pravo) => (
            <label
              key={pravo.kod}
              style={{ display: 'flex', gap: 8, alignItems: 'baseline', padding: '4px 0' }}
            >
              <input
                type="checkbox"
                checked={prava.includes(pravo.kod)}
                onChange={(event) => vdigni(pravo.kod, event.target.checked)}
              />
              <span>
                <strong>{pravo.ime}</strong>
                <span style={{ color: 'var(--ink2)' }}> — {pravo.opisanie}</span>
              </span>
            </label>
          ))}

          <p className="forma__podskazka">
            Роля без права е витринна — като „Клиент“ и „Афилиейт“: не отключва нищо в панела.
          </p>
        </fieldset>

        <div className="taks-forma__dialog-butoni">
          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => dialogRef.current?.close()}
          >
            Откажи
          </button>

          <button type="submit" className="forma__but forma__but--glaven" disabled={zapis.isPending}>
            {zapis.isPending ? 'Записване…' : 'Запази'}
          </button>
        </div>
      </form>
    </dialog>
  );
}

function opishiGreshka(problem: unknown): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  // 409 носи причината: системна роля, или роля с потребители.
  return problem.message;
}
