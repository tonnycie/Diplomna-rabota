import { useEffect, useRef, useState } from 'react';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import {
  iztriyGrupa,
  podrediGrupite,
  redaktirayGrupa,
  sazdayGrupa,
  vzemiGrupi,
} from '../api/atributi';
import type { AttributeGroupItem } from '../api/atributi';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { ROLES, useAuth } from '../auth/AuthProvider';
import './Atributi.css';
import './TaksonomiyaForma.css';

/**
 * Групите за спецификациите: „Писане“, „Размери“, „Материали“.
 *
 * Свой малък екран, не таб в атрибута: групата се пипа веднъж на няколко
 * месеца и важното при нея е редът помежду им — тоест цял списък на един
 * екран, а не поле в двайсет форми.
 *
 * Няма таблица с търсене и страници: групите са единици.
 */
export function AtributniGrupiPage() {
  const { hasRole } = useAuth();
  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);
  const kesh = useQueryClient();

  const [problem, setProblem] = useState<string | null>(null);
  const [vDialog, setVDialog] = useState<{ otvoren: boolean; grupa: AttributeGroupItem | null }>({
    otvoren: false,
    grupa: null,
  });
  const [zaIztrivane, setZaIztrivane] = useState<AttributeGroupItem | null>(null);

  const grupi = useQuery({ queryKey: ['atributni-grupi'], queryFn: vzemiGrupi });

  async function opresni() {
    setProblem(null);

    await kesh.invalidateQueries({ queryKey: ['atributni-grupi'] });
    await kesh.invalidateQueries({ queryKey: ['atributi'] });
  }

  const podredba = useMutation({
    mutationFn: (ids: string[]) => podrediGrupite(ids),
    onSuccess: opresni,
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const iztrivane = useMutation({
    mutationFn: (id: string) => iztriyGrupa(id),
    onSuccess: async (bezGrupa) => {
      setZaIztrivane(null);
      await opresni();

      if (bezGrupa > 0) {
        setProblem(
          `Групата е махната. ${bezGrupa} атрибута останаха без група — работят, но се подреждат най-долу в спецификациите.`,
        );
      }
    },
    onError: (greshka) => {
      setZaIztrivane(null);
      setProblem(opishiGreshka(greshka, 'Групата вече я няма.'));
    },
  });

  const spisak = grupi.data ?? [];

  /** Разменя две групи и праща цялата подредба — частичната оставя два еднакви номера. */
  function premesti(nomer: number, posoka: -1 | 1) {
    const novi = [...spisak];
    const cel = nomer + posoka;
    const tazi = novi[nomer];
    const drugata = novi[cel];

    if (!tazi || !drugata) {
      return;
    }

    novi[nomer] = drugata;
    novi[cel] = tazi;

    podredba.mutate(novi.map((grupa) => grupa.id));
  }

  return (
    <div className="grupi">
      <Link to="/atributi" className="grupi__nazad">
        ← Атрибути
      </Link>

      <header className="grupi__glava">
        <div>
          <h1>Групи за спецификациите</h1>
          <p>
            Подреждат таблицата със спецификации на продуктовата страница. Редът тук е
            редът там: „Писане“ преди „Размери“, защото перото се избира първо.
          </p>
        </div>

        {mozheDaPishe && (
          <button
            type="button"
            className="tabl__butone"
            onClick={() => setVDialog({ otvoren: true, grupa: null })}
          >
            Нова група
          </button>
        )}
      </header>

      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      {grupi.isPending && <p className="taks-forma__sastoyanie">Зарежда…</p>}

      {grupi.error && (
        <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
          {opishiGreshka(grupi.error, 'Групите не се заредиха.')}
        </p>
      )}

      {!grupi.isPending && !grupi.error && spisak.length === 0 && (
        <p className="forma__podskazka">
          Още няма групи. Без тях атрибутите пак работят — спецификациите просто излизат
          в един списък.
        </p>
      )}

      {spisak.length > 0 && (
        <ul className="taks-forma__spisak">
          {spisak.map((grupa, nomer) => (
            <li key={grupa.id} className="taks-forma__red">
              <span className="taks-forma__red-ime">{grupa.name}</span>

              <span className="taks-forma__red-adres">
                {grupa.attributeCount === 0
                  ? 'без атрибути'
                  : `${grupa.attributeCount} атрибута`}
              </span>

              {mozheDaPishe && (
                <span className="taks-forma__red-butoni">
                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={nomer === 0 || podredba.isPending}
                    aria-label={`Премести „${grupa.name}“ по-нагоре`}
                    onClick={() => premesti(nomer, -1)}
                  >
                    ↑
                  </button>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={nomer === spisak.length - 1 || podredba.isPending}
                    aria-label={`Премести „${grupa.name}“ по-надолу`}
                    onClick={() => premesti(nomer, 1)}
                  >
                    ↓
                  </button>

                  <button
                    type="button"
                    className="forma__but"
                    onClick={() => setVDialog({ otvoren: true, grupa })}
                  >
                    Преименувай
                  </button>

                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    disabled={iztrivane.isPending}
                    onClick={() => setZaIztrivane(grupa)}
                  >
                    Изтрий
                  </button>
                </span>
              )}
            </li>
          ))}
        </ul>
      )}

      <GrupaDialog
        grupa={vDialog.grupa}
        otvoren={vDialog.otvoren}
        onZatvori={() => setVDialog({ otvoren: false, grupa: null })}
        onZapisana={async () => {
          setVDialog({ otvoren: false, grupa: null });
          await opresni();
        }}
      />

      <PotvardiIztrivane
        grupa={zaIztrivane}
        raboti={iztrivane.isPending}
        onZatvori={() => setZaIztrivane(null)}
        onPotvardi={() => zaIztrivane && iztrivane.mutate(zaIztrivane.id)}
      />
    </div>
  );
}

interface GrupaDialogProps {
  grupa: AttributeGroupItem | null;
  otvoren: boolean;
  onZatvori: () => void;
  onZapisana: () => void;
}

function GrupaDialog({ grupa, otvoren, onZatvori, onZapisana }: GrupaDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [ime, setIme] = useState('');
  const [greshkaPoPole, setGreshkaPoPole] = useState<string | undefined>(undefined);
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  useEffect(() => {
    if (otvoren) {
      setIme(grupa?.name ?? '');
      setGreshkaPoPole(undefined);
      setProblem(null);
    }
  }, [otvoren, grupa]);

  const zapazi = useMutation({
    mutationFn: () =>
      grupa === null ? sazdayGrupa(ime) : redaktirayGrupa(grupa.id, ime, null),
    onSuccess: () => {
      setProblem(null);
      onZapisana();
    },
    onError: (greshka) => {
      setGreshkaPoPole(greshkiPoPoleta(greshka).name);
      setProblem(opishiGreshka(greshka, 'Групата я няма — някой я е изтрил междувременно.'));
    },
  });

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label={grupa === null ? 'Нова група' : 'Преименуване на група'}
    >
      <h2>{grupa === null ? 'Нова група' : `Преименуване на „${grupa.name}“`}</h2>

      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <div className="forma__pole">
        <label className="forma__etiket" htmlFor="grupa-ime">
          Име <span aria-hidden="true">*</span>
        </label>

        <input
          id="grupa-ime"
          className="forma__vhod"
          type="text"
          value={ime}
          maxLength={100}
          aria-invalid={greshkaPoPole ? true : undefined}
          onChange={(event) => {
            setIme(event.target.value);
            setGreshkaPoPole(undefined);
          }}
        />

        {greshkaPoPole && <p className="forma__greshka">{greshkaPoPole}</p>}
      </div>

      <div className="taks-forma__dialog-butoni">
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Откажи
        </button>

        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={zapazi.isPending || ime.trim().length === 0}
          onClick={() => zapazi.mutate()}
        >
          {zapazi.isPending ? 'Записване…' : 'Запази'}
        </button>
      </div>
    </dialog>
  );
}

interface PotvardiIztrivaneProps {
  grupa: AttributeGroupItem | null;
  raboti: boolean;
  onZatvori: () => void;
  onPotvardi: () => void;
}

function PotvardiIztrivane({ grupa, raboti, onZatvori, onPotvardi }: PotvardiIztrivaneProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const otvoren = grupa !== null;

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (otvoren && !node.open) {
      node.showModal();
    }

    if (!otvoren && node.open) {
      node.close();
    }
  }, [otvoren]);

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label="Изтриване на група"
    >
      <h2>Изтриване на „{grupa?.name}“</h2>

      <p className="forma__podskazka">
        {grupa && grupa.attributeCount > 0
          ? `${grupa.attributeCount} атрибута са в тази група. Те остават — само излизат без група и се подреждат най-долу в спецификациите.`
          : 'Групата е празна. Изтриването не засяга нищо друго.'}
      </p>

      <div className="taks-forma__dialog-butoni">
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Откажи
        </button>

        <button type="button" className="taks-forma__opasen" disabled={raboti} onClick={onPotvardi}>
          {raboti ? 'Изтрива…' : 'Изтрий'}
        </button>
      </div>
    </dialog>
  );
}
