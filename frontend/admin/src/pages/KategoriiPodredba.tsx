import { useEffect, useMemo, useRef, useState } from 'react';
import { Link, useNavigate } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import {
  iztriyKategoriya,
  premestiKategoriya,
  splesni,
  TAVAN_NA_DALBOCHINATA,
  vPoddarvoto,
  vsichkiIdta,
  vzemiDarvoto,
} from '../api/kategorii';
import type { CategoryMove, CategoryNode } from '../api/kategorii';
import { ROLES, useAuth } from '../auth/AuthProvider';
import './KategoriiPage.css';

/** Къде пада влаченият възел спрямо онзи, върху който е показалецът. */
type Kade = 'predi' | 'vatre' | 'sled';

interface Cel {
  id: string;
  kade: Kade;
}

/**
 * Изглед „Подредба“: дървото с влачене, клавиатура, „Премести…“ и
 * Нагоре/Надолу — каквото беше страницата „Категории“, преди таблицата да я
 * замести. Редът на категориите се пипа само тук; таблицата не го мести.
 */
export function KategoriiPodredba() {
  const kesh = useQueryClient();
  const navigirai = useNavigate();
  const { hasRole } = useAuth();

  const mozheDaPishe = hasRole(ROLES.administrator) || hasRole(ROLES.manager);

  const [otvoreni, setOtvoreni] = useState<Set<string>>(new Set());
  const [izbran, setIzbran] = useState<string | null>(null);
  const [vlacheno, setVlacheno] = useState<string | null>(null);
  const [cel, setCel] = useState<Cel | null>(null);
  const [problem, setProblem] = useState<string | null>(null);
  const [premestvaneNa, setPremestvaneNa] = useState<CategoryNode | null>(null);
  const [iztrivaneNa, setIztrivaneNa] = useState<CategoryNode | null>(null);

  const redoveRef = useRef(new Map<string, HTMLDivElement>());
  const parvoZarezhdane = useRef(true);

  const { data, isPending, error } = useQuery({
    queryKey: ['kategorii'],
    queryFn: vzemiDarvoto,
  });

  const darvo = data ?? [];

  // Разгъва се всичко при първото зареждане: дървото е десетки възли и
  // структурата е онова, за което човек идва на този екран. Следващите
  // опреснявания не го пипат — инак всяко записване би отворило пак всичко,
  // което човекът току-що е свил.
  useEffect(() => {
    if (data && parvoZarezhdane.current) {
      parvoZarezhdane.current = false;
      setOtvoreni(new Set(vsichkiIdta(data)));
      setIzbran(data[0]?.id ?? null);
    }
  }, [data]);

  const poId = useMemo(
    () => new Map(splesni(darvo).map((red) => [red.vazel.id, red])),
    [darvo],
  );

  const vidimi = useMemo(() => splesni(darvo, otvoreni), [darvo, otvoreni]);

  const izbraniyat = izbran ? (poId.get(izbran)?.vazel ?? null) : null;

  const premestvane = useMutation({
    mutationFn: ({ id, telo }: { id: string; telo: CategoryMove }) =>
      premestiKategoriya(id, telo),
    onSuccess: async () => {
      setProblem(null);
      await kesh.invalidateQueries({ queryKey: ['kategorii'] });
    },
    onError: (greshka) =>
      setProblem(opishiGreshka(greshka, 'Категорията я няма — някой я е изтрил междувременно.')),
  });

  const iztrivane = useMutation({
    mutationFn: (id: string) => iztriyKategoriya(id),
    onSuccess: async () => {
      setProblem(null);
      setIztrivaneNa(null);
      await kesh.invalidateQueries({ queryKey: ['kategorii'] });
    },
    onError: (greshka) =>
      setProblem(opishiGreshka(greshka, 'Категорията вече я няма.')),
  });

  function bratyaNa(parentId: string | null): CategoryNode[] {
    return parentId === null ? darvo : (poId.get(parentId)?.vazel.children ?? []);
  }

  function prevkl(id: string) {
    setOtvoreni((predishni) => {
      const novi = new Set(predishni);

      if (novi.has(id)) {
        novi.delete(id);
      } else {
        novi.add(id);
      }

      return novi;
    });
  }

  function fokusirai(id: string) {
    setIzbran(id);
    redoveRef.current.get(id)?.focus();
  }

  /**
   * Дали възелът може да отиде под този родител. Сървърът проверява същото
   * по материализирания път и отказва с 409; тук проверката служи да не се
   * ПРЕДЛАГА невъзможното — показалец, който обещава пускане и после връща
   * грешка, е по-лош от показалец „забранено“.
   */
  function mozheDaStane(vazel: CategoryNode, novRoditel: string | null): string | null {
    if (novRoditel !== null) {
      if (vPoddarvoto(vazel, novRoditel)) {
        return `„${vazel.name}“ не може да отиде в собственото си поддърво.`;
      }
    }

    const dalbochinaNaRoditelya = novRoditel === null
      ? -1
      : (poId.get(novRoditel)?.vazel.depth ?? -1);

    const nay = dalbochinaNaRoditelya + 1 + visochina(vazel);

    if (nay > TAVAN_NA_DALBOCHINATA) {
      return `Дървото стига до ${TAVAN_NA_DALBOCHINATA} нива, а това би направило ${nay}.`;
    }

    return null;
  }

  function premestiPod(vazel: CategoryNode, novRoditel: string | null, poziciya?: number) {
    const prechka = mozheDaStane(vazel, novRoditel);

    if (prechka) {
      setProblem(prechka);

      return;
    }

    const telo: CategoryMove = poziciya === undefined
      ? { parentId: novRoditel }
      : { parentId: novRoditel, position: poziciya };

    premestvane.mutate({ id: vazel.id, telo });
  }

  /** Разменя възела със съседа му — клавиатурният заместител на влаченето. */
  function premestiPoSoseda(vazel: CategoryNode, posoka: -1 | 1) {
    const bratya = bratyaNa(vazel.parentId);
    const sega = bratya.findIndex((brat) => brat.id === vazel.id);
    const nova = sega + posoka;

    if (sega === -1 || nova < 0 || nova >= bratya.length) {
      return;
    }

    premestiPod(vazel, vazel.parentId, nova);
  }

  function pusni(celeviyat: CategoryNode, kade: Kade) {
    setCel(null);

    const vlacheniyat = vlacheno ? (poId.get(vlacheno)?.vazel ?? null) : null;

    setVlacheno(null);

    if (!vlacheniyat || vlacheniyat.id === celeviyat.id) {
      return;
    }

    if (kade === 'vatre') {
      premestiPod(vlacheniyat, celeviyat.id);

      return;
    }

    const bratya = bratyaNa(celeviyat.parentId);
    const indeks = bratya.findIndex((brat) => brat.id === celeviyat.id);
    const sega = bratya.findIndex((brat) => brat.id === vlacheniyat.id);

    let poziciya = kade === 'predi' ? indeks : indeks + 1;

    // Позицията, която сървърът чака, е индекс в списъка БЕЗ местения възел.
    // Ако той вече е в същия родител и стои преди целта, изваждането му
    // смества всичко след него с едно.
    if (sega !== -1 && sega < poziciya) {
      poziciya -= 1;
    }

    premestiPod(vlacheniyat, celeviyat.parentId, poziciya);
  }

  function poKlavish(event: React.KeyboardEvent<HTMLDivElement>, vazel: CategoryNode) {
    const nomer = vidimi.findIndex((red) => red.vazel.id === vazel.id);

    // Shift + стрелка е заместителят на влаченето: WCAG 2.5.7 иска всяко
    // действие с влачене да има и вариант с едно натискане.
    if (event.shiftKey && (event.key === 'ArrowUp' || event.key === 'ArrowDown')) {
      if (mozheDaPishe) {
        event.preventDefault();
        premestiPoSoseda(vazel, event.key === 'ArrowUp' ? -1 : 1);
      }

      return;
    }

    switch (event.key) {
      case 'ArrowDown': {
        event.preventDefault();
        const sleden = vidimi[nomer + 1];

        if (sleden) {
          fokusirai(sleden.vazel.id);
        }

        break;
      }

      case 'ArrowUp': {
        event.preventDefault();
        const predishen = vidimi[nomer - 1];

        if (predishen) {
          fokusirai(predishen.vazel.id);
        }

        break;
      }

      case 'ArrowRight': {
        event.preventDefault();

        if (vazel.children.length === 0) {
          break;
        }

        if (otvoreni.has(vazel.id)) {
          const parvoDete = vazel.children[0];

          if (parvoDete) {
            fokusirai(parvoDete.id);
          }
        } else {
          prevkl(vazel.id);
        }

        break;
      }

      case 'ArrowLeft': {
        event.preventDefault();

        if (vazel.children.length > 0 && otvoreni.has(vazel.id)) {
          prevkl(vazel.id);
        } else if (vazel.parentId) {
          fokusirai(vazel.parentId);
        }

        break;
      }

      case 'Home': {
        event.preventDefault();
        const parvi = vidimi[0];

        if (parvi) {
          fokusirai(parvi.vazel.id);
        }

        break;
      }

      case 'End': {
        event.preventDefault();
        const posleden = vidimi[vidimi.length - 1];

        if (posleden) {
          fokusirai(posleden.vazel.id);
        }

        break;
      }

      case 'Enter': {
        event.preventDefault();

        if (mozheDaPishe) {
          navigirai(`/kategorii/${vazel.id}`);
        }

        break;
      }

      default:
        break;
    }
  }

  return (
    <div className="kategorii">
      <div className="kategorii__glava">
        <div>
          <h1 className="kategorii__zaglavie">Подредба на категориите</h1>
          <p className="kategorii__podzaglavie">
            Тук се мести и преподрежда дървото. Останалото — търсене, редакция,
            масови действия — е в <Link to="/kategorii">таблицата</Link>.
          </p>
        </div>

        <div className="kategorii__butoni">
          <button
            type="button"
            className="kategorii__butone"
            onClick={() => setOtvoreni(new Set(vsichkiIdta(darvo)))}
          >
            Разгъни всички
          </button>

          <button
            type="button"
            className="kategorii__butone"
            onClick={() => setOtvoreni(new Set())}
          >
            Свий всички
          </button>

          {mozheDaPishe && (
            <button
              type="button"
              className="kategorii__butone kategorii__butone--glaven"
              onClick={() => navigirai('/kategorii/nova')}
            >
              Нова главна категория
            </button>
          )}
        </div>
      </div>

      {problem && (
        <p className="kategorii__problem" role="alert">
          {problem}
        </p>
      )}

      {isPending && <p className="kategorii__sastoyanie">Зарежда…</p>}

      {error && (
        <p className="kategorii__sastoyanie kategorii__sastoyanie--greshka">
          Дървото не се зареди. {opishiGreshka(error)}
        </p>
      )}

      {!isPending && !error && darvo.length === 0 && (
        <p className="kategorii__sastoyanie">
          Още няма категории.
          {mozheDaPishe ? ' Започни с „Нова главна категория“.' : ''}
        </p>
      )}

      {darvo.length > 0 && (
        <>
          {mozheDaPishe && (
            <p className="kategorii__podskazka">
              Влачене мести и преподрежда. От клавиатурата: стрелки за обхождане,
              Shift + ↑/↓ за преместване между братя, Enter отваря.
            </p>
          )}

          <div className="kategorii__darvo" role="tree" aria-label="Категорийно дърво">
            {vidimi.map((red) => {
              const vazel = red.vazel;
              const razgnato = otvoreni.has(vazel.id);
              const imaDeca = vazel.children.length > 0;
              const tozi = cel?.id === vazel.id ? cel.kade : null;

              return (
                <div
                  key={vazel.id}
                  ref={(node) => {
                    if (node) {
                      redoveRef.current.set(vazel.id, node);
                    } else {
                      redoveRef.current.delete(vazel.id);
                    }
                  }}
                  role="treeitem"
                  aria-level={vazel.depth + 1}
                  aria-expanded={imaDeca ? razgnato : undefined}
                  aria-selected={izbran === vazel.id}
                  tabIndex={izbran === vazel.id ? 0 : -1}
                  className={
                    'darvo__red'
                    + (izbran === vazel.id ? ' darvo__red--izbran' : '')
                    + (vlacheno === vazel.id ? ' darvo__red--vlachen' : '')
                    + (tozi ? ` darvo__red--${tozi}` : '')
                  }
                  style={{ paddingLeft: 8 + vazel.depth * 22 }}
                  draggable={mozheDaPishe}
                  onFocus={() => setIzbran(vazel.id)}
                  onClick={() => setIzbran(vazel.id)}
                  onDoubleClick={() => {
                    if (mozheDaPishe) {
                      navigirai(`/kategorii/${vazel.id}`);
                    }
                  }}
                  onKeyDown={(event) => poKlavish(event, vazel)}
                  onDragStart={() => setVlacheno(vazel.id)}
                  onDragEnd={() => {
                    setVlacheno(null);
                    setCel(null);
                  }}
                  onDragOver={(event) => {
                    if (!vlacheno || vlacheno === vazel.id) {
                      return;
                    }

                    event.preventDefault();
                    setCel({ id: vazel.id, kade: zonata(event) });
                  }}
                  onDragLeave={() => {
                    setCel((predishna) => (predishna?.id === vazel.id ? null : predishna));
                  }}
                  onDrop={(event) => {
                    event.preventDefault();
                    pusni(vazel, zonata(event));
                  }}
                >
                  {imaDeca ? (
                    <button
                      type="button"
                      className="darvo__strelka"
                      tabIndex={-1}
                      aria-hidden="true"
                      onClick={(event) => {
                        event.stopPropagation();
                        prevkl(vazel.id);
                      }}
                    >
                      {razgnato ? '▾' : '▸'}
                    </button>
                  ) : (
                    <span className="darvo__strelka darvo__strelka--prazna" aria-hidden="true" />
                  )}

                  <span className="darvo__ime">{vazel.name}</span>
                  <span className="darvo__slug">/{vazel.slug}</span>

                  {!vazel.isActive && (
                    <span className="darvo__znachka darvo__znachka--skrita">скрита</span>
                  )}

                  {vazel.isActive && !vazel.showInMenu && (
                    <span className="darvo__znachka">извън менюто</span>
                  )}
                </div>
              );
            })}
          </div>

          <div className="kategorii__deystviya">
            <span className="kategorii__izbrana">
              {izbraniyat ? `Избрана: ${izbraniyat.name}` : 'Нищо не е избрано'}
            </span>

            <button
              type="button"
              className="kategorii__butone"
              disabled={!izbraniyat || !mozheDaPishe}
              onClick={() => izbraniyat && navigirai(`/kategorii/${izbraniyat.id}`)}
            >
              Отвори
            </button>

            {mozheDaPishe && (
              <>
                <button
                  type="button"
                  className="kategorii__butone"
                  disabled={
                    !izbraniyat || izbraniyat.depth + 1 >= TAVAN_NA_DALBOCHINATA
                  }
                  onClick={() =>
                    izbraniyat && navigirai(`/kategorii/nova?parent=${izbraniyat.id}`)}
                >
                  Нова подкатегория
                </button>

                <button
                  type="button"
                  className="kategorii__butone"
                  disabled={!izbraniyat}
                  onClick={() => setPremestvaneNa(izbraniyat)}
                >
                  Премести…
                </button>

                <button
                  type="button"
                  className="kategorii__butone"
                  disabled={!izbraniyat}
                  onClick={() => izbraniyat && premestiPoSoseda(izbraniyat, -1)}
                >
                  Нагоре
                </button>

                <button
                  type="button"
                  className="kategorii__butone"
                  disabled={!izbraniyat}
                  onClick={() => izbraniyat && premestiPoSoseda(izbraniyat, 1)}
                >
                  Надолу
                </button>

                <button
                  type="button"
                  className="kategorii__butone kategorii__butone--opasen"
                  disabled={!izbraniyat}
                  onClick={() => setIztrivaneNa(izbraniyat)}
                >
                  Изтрий
                </button>
              </>
            )}
          </div>
        </>
      )}

      <PremestiDialog
        vazel={premestvaneNa}
        darvo={darvo}
        onZatvori={() => setPremestvaneNa(null)}
        onPotvardi={(novRoditel) => {
          if (premestvaneNa) {
            premestiPod(premestvaneNa, novRoditel);
          }

          setPremestvaneNa(null);
        }}
      />

      <IztriyDialog
        kategoriya={
          iztrivaneNa
            ? { name: iztrivaneNa.name, broyDeca: iztrivaneNa.children.length }
            : null
        }
        raboti={iztrivane.isPending}
        onZatvori={() => setIztrivaneNa(null)}
        onPotvardi={() => iztrivaneNa && iztrivane.mutate(iztrivaneNa.id)}
      />
    </div>
  );
}

/** Къде пада показалецът в реда: горната трета, долната трета или средата. */
function zonata(event: React.DragEvent<HTMLDivElement>): Kade {
  const kutiya = event.currentTarget.getBoundingClientRect();
  const dyal = (event.clientY - kutiya.top) / kutiya.height;

  if (dyal < 0.3) {
    return 'predi';
  }

  if (dyal > 0.7) {
    return 'sled';
  }

  return 'vatre';
}

/** Височината на поддървото в нива — за проверката на тавана. */
function visochina(vazel: CategoryNode): number {
  let nay = 1;

  for (const dete of vazel.children) {
    nay = Math.max(nay, 1 + visochina(dete));
  }

  return nay;
}

interface PremestiDialogProps {
  vazel: CategoryNode | null;
  darvo: CategoryNode[];
  onZatvori: () => void;
  onPotvardi: (novRoditel: string | null) => void;
}

/**
 * „Премести в…“ — вторият път до същото действие. Нужен е не само за
 * удобство: влаченето е недостъпно за клавиатура и за екранен четец, а
 * падащото меню показва и КЪДЕ може да отиде възелът, което показалецът не
 * може да каже предварително.
 */
function PremestiDialog({ vazel, darvo, onZatvori, onPotvardi }: PremestiDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);
  const [izbor, setIzbor] = useState<string>('');

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (vazel && !node.open) {
      setIzbor(vazel.parentId ?? '');
      node.showModal();
    }

    if (!vazel && node.open) {
      node.close();
    }
  }, [vazel]);

  if (!vazel) {
    return <dialog className="premesti" ref={dialogRef} onCancel={onZatvori} />;
  }

  // Собственото поддърво не влиза в избора: там преместването прави пръстен.
  const vazmozhni = splesni(darvo).filter((red) => !vPoddarvoto(vazel, red.vazel.id));

  return (
    <dialog
      className="premesti"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label={`Преместване на ${vazel.name}`}
    >
      <h2 className="premesti__zaglavie">Премести „{vazel.name}“</h2>

      <label className="premesti__etiket" htmlFor="premesti-roditel">
        Нов родител
      </label>

      <select
        className="premesti__izbor"
        id="premesti-roditel"
        value={izbor}
        onChange={(event) => setIzbor(event.target.value)}
      >
        <option value="">— главна категория —</option>

        {vazmozhni.map((red) => (
          <option key={red.vazel.id} value={red.vazel.id}>
            {' '.repeat(red.vazel.depth * 3)}
            {red.vazel.name}
          </option>
        ))}
      </select>

      <p className="premesti__podskazka">
        Възелът влиза най-отзад между новите си братя. Редът после се нагласява с
        влачене или със Shift + ↑/↓.
      </p>

      <div className="premesti__butoni">
        <button type="button" className="kategorii__butone" onClick={onZatvori}>
          Откажи
        </button>

        <button
          type="button"
          className="kategorii__butone kategorii__butone--glaven"
          onClick={() => onPotvardi(izbor === '' ? null : izbor)}
        >
          Премести
        </button>
      </div>
    </dialog>
  );
}

/** Каквото диалогът за изтриване трябва да знае за категорията. */
export interface IztrivaneInfo {
  name: string;

  /** Броят подкатегории, когато екранът го знае; таблицата не го носи. */
  broyDeca?: number;
}

interface IztriyDialogProps {
  kategoriya: IztrivaneInfo | null;
  raboti: boolean;
  onZatvori: () => void;
  onPotvardi: () => void;
}

/**
 * Потвърждението преди изтриване. Общ за дървото и за таблицата: двата екрана
 * трият едно и също нещо и въпросът не бива да се разминава.
 */
export function IztriyDialog({ kategoriya, raboti, onZatvori, onPotvardi }: IztriyDialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (!node) {
      return;
    }

    if (kategoriya && !node.open) {
      node.showModal();
    }

    if (!kategoriya && node.open) {
      node.close();
    }
  }, [kategoriya]);

  return (
    <dialog
      className="premesti"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label="Изтриване на категория"
    >
      {kategoriya && (
        <>
          <h2 className="premesti__zaglavie">Изтриване на „{kategoriya.name}“</h2>

          <p className="premesti__podskazka">
            {(kategoriya.broyDeca ?? 0) > 0
              ? `Тази категория има ${kategoriya.broyDeca} подкатегории. Сървърът ще откаже —`
                + ' премести ги или изтрий първо тях.'
              : 'Изтриването е окончателно. Ако категорията просто не бива да се вижда,'
                + ' по-добре я скрий от екрана ѝ.'}
          </p>

          <div className="premesti__butoni">
            <button type="button" className="kategorii__butone" onClick={onZatvori}>
              Откажи
            </button>

            <button
              type="button"
              className="kategorii__butone kategorii__butone--opasen"
              disabled={raboti}
              onClick={onPotvardi}
            >
              {raboti ? 'Изтрива…' : 'Изтрий'}
            </button>
          </div>
        </>
      )}
    </dialog>
  );
}
