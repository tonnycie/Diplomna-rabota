import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import {
  OBHVATI,
  VIDOVE,
  iztriyKupon,
  opishiStoynost,
  sazdayKupon,
  vzemiKuponi,
  zashtoNeVazhi,
  zapishiKupon,
} from '../api/kuponi';
import type { Coupon, CouponInput } from '../api/kuponi';
import { splesni, vzemiDarvoto } from '../api/kategorii';
import { MARKITE_NE_SE_ZAREDIHA, tarsiMarki } from '../api/marki';
import { Pole } from '../components/Pole';
import { DataTablePage } from '../components/templates/DataTablePage';
import type { TableColumn } from '../components/templates/DataTablePage';

// Двата чужди листа, както в „Доставка и плащане“: `Pole` рисува `forma__*` от
// листа на шаблона `FormPage`, а диалогът носи `taks-forma__dialog`.
import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';

const PRAZEN: CouponInput = {
  code: '',
  name: null,
  kind: VIDOVE.procent,
  value: 0.1,
  minimumSubtotal: 0,
  validFrom: null,
  validTo: null,
  maxRedemptions: 0,
  maxPerCustomer: 1,
  scope: OBHVATI.vsichko,
  scopeId: null,
  isActive: true,
};

export function KuponiPage() {
  const opashka = useQueryClient();

  const [redaktiran, setRedaktiran] = useState<Coupon | null>(null);
  const [otvoren, setOtvoren] = useState(false);
  const [problem, setProblem] = useState<string | null>(null);
  const [tarsene, setTarsene] = useState('');

  const { data, isPending, error } = useQuery({
    queryKey: ['kuponi'],
    queryFn: vzemiKuponi,
  });

  const iztrivane = useMutation({
    mutationFn: (id: string) => iztriyKupon(id),
    onSuccess: () => {
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['kuponi'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  function iztriy(kupon: Coupon) {
    // Купон с употреби изобщо не стига дотук — сървърът го отказва с
    // `coupon.in_use`. Въпросът пак го казва, за да не се налага опит.
    const vapros =
      kupon.redemptions > 0
        ? `„${kupon.code}“ е ползван ${kupon.redemptions} пъти и не може да се изтрие. Изключи го вместо това.`
        : `Да изтрия ли купон „${kupon.code}“?`;

    if (kupon.redemptions > 0) {
      window.alert(vapros);
      return;
    }

    if (window.confirm(vapros)) {
      iztrivane.mutate(kupon.id);
    }
  }

  const igla = tarsene.trim().toLowerCase();

  const vidimi = (data ?? []).filter(
    (kupon) =>
      igla === ''
      || kupon.code.toLowerCase().includes(igla)
      || (kupon.name ?? '').toLowerCase().includes(igla),
  );

  const columns: TableColumn<Coupon>[] = [
    {
      key: 'code',
      header: 'Код',
      render: (kupon) => (
        <div>
          <strong>{kupon.code}</strong>
          {kupon.name !== null && (
            <div style={{ color: 'var(--ink2)', fontSize: 12.5 }}>{kupon.name}</div>
          )}
        </div>
      ),
    },
    {
      key: 'value',
      header: 'Сваля',
      render: (kupon) => (
        <div>
          <strong>{opishiStoynost(kupon)}</strong>
          {kupon.minimumSubtotal > 0 && (
            <div style={{ color: 'var(--ink2)', fontSize: 12.5 }}>
              от {kupon.minimumSubtotal.toFixed(2).replace('.', ',')} € нагоре
            </div>
          )}
        </div>
      ),
    },
    {
      key: 'scope',
      header: 'За какво',
      render: (kupon) =>
        kupon.scope === OBHVATI.vsichko ? (
          <span style={{ color: 'var(--ink2)' }}>всичко</span>
        ) : (
          kupon.scopeName ?? '—'
        ),
    },
    {
      key: 'period',
      header: 'Срок',
      render: (kupon) => <span style={{ fontSize: 12.5 }}>{opishiSrok(kupon)}</span>,
    },
    {
      key: 'redemptions',
      header: 'Ползван',
      align: 'right',
      render: (kupon) => (
        <span>
          {kupon.redemptions}
          {kupon.maxRedemptions > 0 && (
            <span style={{ color: 'var(--ink2)' }}> / {kupon.maxRedemptions}</span>
          )}
        </span>
      ),
    },
    {
      key: 'state',
      header: 'Състояние',
      render: (kupon) => {
        const prichina = zashtoNeVazhi(kupon);

        return prichina === '' ? (
          <span>важи</span>
        ) : (
          // Изключен, изтекъл и изчерпан изглеждат еднакво отвън, но се
          // поправят различно — затова се КАЗВА кое от трите е.
          <span style={{ color: 'var(--ink2)' }}>{prichina}</span>
        );
      },
    },
    {
      key: 'deystviya',
      header: '',
      align: 'right',
      render: (kupon) => (
        <>
          <button
            type="button"
            className="forma__but forma__but--tih"
            onClick={() => {
              setRedaktiran(kupon);
              setOtvoren(true);
            }}
          >
            Промени
          </button>{' '}
          <button
            type="button"
            className="forma__but forma__but--tih"
            disabled={iztrivane.isPending}
            onClick={() => iztriy(kupon)}
          >
            Изтрий
          </button>
        </>
      ),
    },
  ];

  return (
    <>
      {problem && (
        <p className="taks-forma__problem" role="alert">
          {problem}
        </p>
      )}

      <DataTablePage
        title="Купони"
        description="Кодовете за отстъпка. Купон без таван е купон, който излиза във форум — затова всеки има три независими ограничения: общо, на клиент и срок."
        primaryAction={
          <button
            type="button"
            className="tabl__butone"
            onClick={() => {
              setRedaktiran(null);
              setOtvoren(true);
            }}
          >
            Нов купон
          </button>
        }
        // Търсенето е В ПАМЕТТА, не на сървъра: купоните са десетки, не
        // хиляди, и цял списък пътува по-бързо от заявка на всяка буква.
        // Мъртво поле за търсене обаче няма: шаблонът го рисува винаги,
        // значи то трябва да работи.
        search={tarsene}
        onSearchChange={setTarsene}
        searchPlaceholder="Търси по код или име…"
        columns={columns}
        rows={vidimi}
        rowId={(kupon) => kupon.id}
        sortKey={null}
        sortAsc={false}
        onSort={() => undefined}
        selectable={false}
        page={1}
        pageSize={Math.max(1, vidimi.length)}
        total={vidimi.length}
        onPageChange={() => undefined}
        emptyTitle={error ? 'Списъкът не се зареди' : isPending ? 'Зареждане…' : 'Няма купони'}
        emptyHint={
          error
            ? 'Опресни страницата. Ако пак не стане, провери дали API-то работи.'
            : 'Първият купон се добавя с бутона горе.'
        }
      />

      {otvoren && (
        <KuponDialog
          kupon={redaktiran}
          onOtkaz={() => setOtvoren(false)}
          onZapisano={() => {
            setOtvoren(false);
            void opashka.invalidateQueries({ queryKey: ['kuponi'] });
          }}
        />
      )}
    </>
  );
}

/** „безсрочен“, „до 31.12.2026“, „от 01.12 до 31.12.2026“. */
function opishiSrok(kupon: Coupon): string {
  const den = (surova: string) => new Date(surova).toLocaleDateString('bg-BG');

  if (kupon.validFrom === null && kupon.validTo === null) {
    return 'безсрочен';
  }

  if (kupon.validFrom === null) {
    return `до ${den(kupon.validTo!)}`;
  }

  if (kupon.validTo === null) {
    return `от ${den(kupon.validFrom)}`;
  }

  return `${den(kupon.validFrom)} – ${den(kupon.validTo)}`;
}

function KuponDialog({
  kupon,
  onOtkaz,
  onZapisano,
}: {
  kupon: Coupon | null;
  onOtkaz: () => void;
  onZapisano: () => void;
}) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  const [chernova, setChernova] = useState<CouponInput>(
    kupon === null
      ? PRAZEN
      : {
          code: kupon.code,
          name: kupon.name,
          kind: kupon.kind,
          value: kupon.value,
          minimumSubtotal: kupon.minimumSubtotal,
          validFrom: kupon.validFrom,
          validTo: kupon.validTo,
          maxRedemptions: kupon.maxRedemptions,
          maxPerCustomer: kupon.maxPerCustomer,
          scope: kupon.scope,
          scopeId: kupon.scopeId,
          isActive: kupon.isActive,
        },
  );

  const [problem, setProblem] = useState<string | null>(null);

  // Категориите и марките се четат САМО когато обхватът ги иска: екранът за
  // купон „за всичко“ няма защо да дърпа цялото дърво.
  const kategorii = useQuery({
    queryKey: ['kuponi-kategorii'],
    queryFn: vzemiDarvoto,
    enabled: chernova.scope === OBHVATI.kategoriya,
  });

  const marki = useQuery({
    queryKey: ['kuponi-marki'],
    queryFn: () =>
      tarsiMarki({
        search: '',
        // Само включените: купон за изключена марка не важи за нищо.
        isActive: 'true',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: 200,
      }),
    enabled: chernova.scope === OBHVATI.marka,
  });

  const zapis = useMutation({
    mutationFn: (telo: CouponInput) =>
      kupon === null ? sazdayKupon(telo) : zapishiKupon(kupon.id, telo),
    onSuccess: onZapisano,
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  function postavi(chast: Partial<CouponInput>) {
    setChernova((predi) => ({ ...predi, ...chast }));
  }

  // Процентът се ВЪВЕЖДА като проценти и се ПАЗИ като дроб. Търговецът пише
  // „15“, базата помни 0,15 — защото „15“ в полето за дроб подарява петнайсет
  // пъти цената (същата грешка като при ставката на ДДС, Р110).
  const vidimaStoynost =
    chernova.kind === VIDOVE.procent
      ? String(Math.round(chernova.value * 100))
      : String(chernova.value);

  const procent = chernova.kind === VIDOVE.procent;

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onOtkaz}
      aria-label={kupon === null ? 'Нов купон' : 'Промяна на купон'}
    >
      <div>
        <h2>{kupon === null ? 'Нов купон' : chernova.code}</h2>

        {problem && (
          <p className="taks-forma__problem" role="alert">
            {problem}
          </p>
        )}

        <Pole
          id="k-kod"
          label="Код"
          required
          hint="Пази се с главни букви: клиентът го преписва от имейл или го чува по телефона."
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.code}
              onChange={(sabitie) => postavi({ code: sabitie.target.value.toUpperCase() })}
            />
          )}
        </Pole>

        <Pole id="k-ime" label="Вътрешно име" hint="„Коледа 2026“. Клиентът не го вижда.">
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.name ?? ''}
              onChange={(sabitie) => postavi({ name: sabitie.target.value || null })}
            />
          )}
        </Pole>

        <div className="forma__dve">
          <Pole id="k-vid" label="Вид">
            {(pole) => (
              <select
                {...pole}
                className="forma__vhod"
                value={chernova.kind}
                onChange={(sabitie) =>
                  postavi({
                    kind: sabitie.target.value,
                    // Стойността се нулира при смяна на вида: 0,15 като сума е
                    // петнайсет стотинки, а 15 като процент е невалидно.
                    value: sabitie.target.value === VIDOVE.procent ? 0.1 : 10,
                  })
                }
              >
                <option value={VIDOVE.procent}>Процент</option>
                <option value={VIDOVE.suma}>Сума в евро</option>
              </select>
            )}
          </Pole>

          <Pole id="k-stoynost" label={procent ? 'Процент (%)' : 'Сума (€)'}>
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="number"
                min={procent ? 1 : 0.01}
                max={procent ? 99 : undefined}
                step={procent ? 1 : 0.01}
                value={vidimaStoynost}
                onChange={(sabitie) => {
                  const chislo = Number(sabitie.target.value);

                  postavi({ value: procent ? chislo / 100 : chislo });
                }}
              />
            )}
          </Pole>
        </div>

        <Pole
          id="k-prag"
          label="Минимална сума (€)"
          hint="Нула значи „няма праг“. Прагът се сравнява с междинната сума."
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              type="number"
              min={0}
              step="0.01"
              value={chernova.minimumSubtotal}
              onChange={(sabitie) => postavi({ minimumSubtotal: Number(sabitie.target.value) })}
            />
          )}
        </Pole>

        <div className="forma__dve">
          <Pole id="k-ot" label="Важи от">
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="date"
                value={chernova.validFrom?.slice(0, 10) ?? ''}
                onChange={(sabitie) =>
                  postavi({ validFrom: sabitie.target.value || null })
                }
              />
            )}
          </Pole>

          <Pole id="k-do" label="Важи до">
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="date"
                value={chernova.validTo?.slice(0, 10) ?? ''}
                onChange={(sabitie) => postavi({ validTo: sabitie.target.value || null })}
              />
            )}
          </Pole>
        </div>

        <p className="forma__podskazka">
          Крайната дата е <strong>включително</strong>: купон „до 31 декември“ важи
          през целия 31-ви.
        </p>

        <div className="forma__dve">
          <Pole
            id="k-tavan"
            label="Общо употреби"
            hint="Нула значи без таван."
          >
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="number"
                min={0}
                step={1}
                value={chernova.maxRedemptions}
                onChange={(sabitie) =>
                  postavi({ maxRedemptions: Number(sabitie.target.value) })
                }
              />
            )}
          </Pole>

          <Pole id="k-na-klient" label="На клиент" hint="Нула значи без таван.">
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="number"
                min={0}
                step={1}
                value={chernova.maxPerCustomer}
                onChange={(sabitie) =>
                  postavi({ maxPerCustomer: Number(sabitie.target.value) })
                }
              />
            )}
          </Pole>
        </div>

        <Pole id="k-obhvat" label="Важи за">
          {(pole) => (
            <select
              {...pole}
              className="forma__vhod"
              value={chernova.scope}
              onChange={(sabitie) =>
                postavi({ scope: sabitie.target.value, scopeId: null })
              }
            >
              <option value={OBHVATI.vsichko}>Всичко в количката</option>
              <option value={OBHVATI.kategoriya}>Една категория</option>
              <option value={OBHVATI.marka}>Една марка</option>
            </select>
          )}
        </Pole>

        {chernova.scope === OBHVATI.kategoriya && (
          <Pole
            id="k-kategoriya"
            label="Категория"
            hint="Купонът важи и за подкатегориите ѝ."
          >
            {(pole) => (
              <select
                {...pole}
                className="forma__vhod"
                value={chernova.scopeId ?? ''}
                onChange={(sabitie) => postavi({ scopeId: sabitie.target.value || null })}
              >
                <option value="">— избери —</option>
                {/*
                  `splesni` е готовият помощник от Етап 3 — същият, който
                  рисува падащото меню „Премести в…“. Свой препис тук би се
                  разминал с него при първата промяна на дървото.
                */}
                {splesni(kategorii.data ?? []).map(({ vazel, roditeli }) => (
                  <option key={vazel.id} value={vazel.id}>
                    {'— '.repeat(roditeli.length)}
                    {vazel.name}
                  </option>
                ))}
              </select>
            )}
          </Pole>
        )}

        {chernova.scope === OBHVATI.marka && (
          <Pole
            id="k-marka"
            label="Марка"
            error={marki.isLoadingError ? MARKITE_NE_SE_ZAREDIHA : undefined}
          >
            {(pole) => (
              <select
                {...pole}
                className="forma__vhod"
                value={chernova.scopeId ?? ''}
                onChange={(sabitie) => postavi({ scopeId: sabitie.target.value || null })}
              >
                <option value="">— избери —</option>
                {(marki.data?.items ?? []).map((marka) => (
                  <option key={marka.id} value={marka.id}>
                    {marka.name}
                  </option>
                ))}
              </select>
            )}
          </Pole>
        )}

        <label className="forma__kutiyka">
          <input
            type="checkbox"
            checked={chernova.isActive}
            onChange={(sabitie) => postavi({ isActive: sabitie.target.checked })}
          />
          Включен
        </label>

        <div className="taks-forma__dialog-butoni">
          <button type="button" className="forma__but forma__but--tih" onClick={onOtkaz}>
            Откажи
          </button>
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={zapis.isPending || chernova.code.trim() === ''}
            onClick={() => zapis.mutate(chernova)}
          >
            {zapis.isPending ? 'Записваме…' : 'Запази'}
          </button>
        </div>
      </div>
    </dialog>
  );
}

