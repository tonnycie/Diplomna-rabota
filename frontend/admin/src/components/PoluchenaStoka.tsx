import { useEffect, useId, useRef, useState } from 'react';
import type { ReactNode } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { ApiError } from '../api/client';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { poluchi, vzemiDostavchicite } from '../api/sklad';
import type { StockReceipt } from '../api/sklad';
import { otPole } from '../cenaVPole';
import { obnoviProduktite } from '../hooks/useVrashtane';
import { otCyalo } from '../inventarVPole';

// Диалогът и бутоните са общите за панела, както при `Vapros`.
import './templates/FormPage.css';
import '../pages/TaksonomiyaForma.css';
import './SkladProzorec.css';
import './PoluchenaStoka.css';

/** Стойността на „Нов доставчик…“ в менюто. Празното е „Без доставчик“. */
const NOV = 'nov';

/**
 * Дали доставката е стигнала, се знае само когато сървърът е отговорил. 502–504 идват
 * от проксито пред него и също не казват нищо.
 */
function neYasno(greshka: unknown): boolean {
  return !(greshka instanceof ApiError) || (greshka.status >= 502 && greshka.status <= 504);
}

interface PoluchenaStokaProps {
  productId: string;
  variantId: string;
  /** Продуктът, и вариантът, ако го има. */
  title: string;
  onShelf: number;
  onClose: () => void;
}

/**
 * „Получена стока“ (И6): пише се колко са дошли и те се ДОБАВЯТ. Един диалог за
 * „Инвентар“ и за „Склад“. Записва се веднага, без „Обновяване“ (Р209).
 */
export function PoluchenaStoka({
  productId,
  variantId,
  title,
  onShelf,
  onClose,
}: PoluchenaStokaProps) {
  const kesh = useQueryClient();
  const dialog = useRef<HTMLDialogElement>(null);

  // `isPending` идва с едно рисуване по-късно и двоен клик го изпреварва.
  const patuva = useRef(false);

  const [broy, setBroy] = useState('');
  const [cena, setCena] = useState('');
  const [dostavchik, setDostavchik] = useState('');
  const [novo, setNovo] = useState('');
  const [belezhka, setBelezhka] = useState('');
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    dialog.current?.showModal();
  }, []);

  const dostavchici = useQuery({ queryKey: ['dostavchici'], queryFn: vzemiDostavchicite });

  function obnovi() {
    return Promise.all([
      obnoviProduktite(kesh, [productId]),
      kesh.invalidateQueries({ queryKey: ['dostavchici'] }),
    ]);
  }

  const zapis = useMutation({
    mutationFn: (dostavka: StockReceipt) => poluchi(variantId, dostavka),

    // Не се повтаря сама: ако първата заявка е стигнала, втората би добавила стоката
    // още веднъж. Без мрежа не чака, а пада веднага.
    retry: false,
    networkMode: 'always',
    onSuccess: () => {
      void obnovi();
      dialog.current?.close();
    },
    onError: (greshka) => {
      const otkazani = greshkiPoPoleta(greshka);

      if (greshka instanceof ApiError && greshka.code === 'stock.supplier_not_found') {
        otkazani['supplierId'] = greshka.message;
      }

      setPoPoleta(otkazani);

      if (neYasno(greshka)) {
        setProblem(
          'Не е ясно дали е записано. Провери движенията, преди да опиташ пак.',
        );
        void obnovi();
      } else {
        setProblem(Object.keys(otkazani).length > 0 ? null : opishiGreshka(greshka));
      }
    },
    onSettled: () => {
      patuva.current = false;
    },
  });

  function dobavi() {
    if (patuva.current) {
      return;
    }

    const quantity = otCyalo(broy);
    const unitCost = otPole(cena);
    const nechetimi: Record<string, string> = {};

    // Сървърът не може да види нечетимо число: до него би стигнало празно.
    if (quantity == null) {
      nechetimi['quantity'] = 'Броят е от 1 до 10 000.';
    }

    if (unitCost === undefined) {
      nechetimi['unitCost'] = 'Напиши число, например 41.20.';
    }

    if (dostavchik === NOV && novo.trim() === '') {
      nechetimi['newSupplierName'] = 'Напиши името на доставчика.';
    }

    setPoPoleta(nechetimi);
    setProblem(null);

    if (quantity == null || unitCost === undefined || Object.keys(nechetimi).length > 0) {
      return;
    }

    patuva.current = true;
    zapis.mutate({
      quantity,
      unitCost,
      supplierId: dostavchik === NOV ? null : dostavchik || null,
      newSupplierName: dostavchik === NOV ? novo : null,
      note: belezhka.trim() || null,
    });
  }

  return (
    <dialog
      ref={dialog}
      className="taks-forma__dialog sklad-proz poluchena"
      aria-label="Получена стока"
      onCancel={(event) => {
        // Затворен по средата, диалогът би отнесъл и отговора.
        if (zapis.isPending) {
          event.preventDefault();
        }
      }}
      onClose={onClose}
    >
      <h2>Получена стока</h2>
      <p className="forma__opisanie">
        {title}. На рафта сега: {onShelf} бр.
      </p>

      <form
        noValidate
        onSubmit={(event) => {
          event.preventDefault();
          dobavi();
        }}
      >
        <div className="sklad-proz__poleta">
          <div className="forma__dve">
            <Pole label="Колко бройки дойдоха" error={poPoleta['quantity']}>
              {(poleto) => (
                <input
                  {...poleto}
                  type="text"
                  inputMode="numeric"
                  value={broy}
                  onChange={(event) => setBroy(event.target.value)}
                />
              )}
            </Pole>

            <Pole label="Доставна цена за брой (€), без ДДС" error={poPoleta['unitCost']}>
              {(poleto) => (
                <input
                  {...poleto}
                  type="text"
                  inputMode="decimal"
                  value={cena}
                  onChange={(event) => setCena(event.target.value)}
                />
              )}
            </Pole>
          </div>

          <Pole
            label="Доставчик"
            error={
              poPoleta['supplierId']
              ?? (dostavchici.isError ? 'Списъкът с доставчици не се зареди.' : undefined)
            }
          >
            {(poleto) => (
              <select
                {...poleto}
                value={dostavchik}
                onChange={(event) => setDostavchik(event.target.value)}
              >
                <option value="">Без доставчик</option>
                {dostavchici.data?.map(({ id, name }) => (
                  <option key={id} value={id}>
                    {name}
                  </option>
                ))}
                <option value={NOV}>Нов доставчик…</option>
              </select>
            )}
          </Pole>

          {dostavchik === NOV && (
            <Pole label="Име на новия доставчик" error={poPoleta['newSupplierName']}>
              {(poleto) => (
                <input
                  {...poleto}
                  type="text"
                  value={novo}
                  onChange={(event) => setNovo(event.target.value)}
                />
              )}
            </Pole>
          )}

          <Pole label="Бележка" error={poPoleta['note']}>
            {(poleto) => (
              <input
                {...poleto}
                type="text"
                placeholder="Например номер на фактура"
                value={belezhka}
                onChange={(event) => setBelezhka(event.target.value)}
              />
            )}
          </Pole>

          <p className="forma__podskazka">
            Записва се веднага, без „Обновяване“. Цената и доставчикът се виждат само тук и в
            „Склад“.
          </p>

          {problem && (
            <p className="forma__greshka" role="alert">
              {problem}
            </p>
          )}
        </div>

        <div className="taks-forma__dialog-butoni">
          <button
            type="button"
            className="forma__but forma__but--tih"
            disabled={zapis.isPending}
            onClick={() => dialog.current?.close()}
          >
            Откажи
          </button>
          <button
            type="submit"
            className="forma__but forma__but--glaven"
            disabled={zapis.isPending}
          >
            {zapis.isPending ? 'Записва…' : 'Добави'}
          </button>
        </div>
      </form>
    </dialog>
  );
}

interface PoleProps {
  label: string;
  error: string | undefined;
  children: (poleto: {
    className: string;
    'aria-invalid': true | undefined;
    'aria-describedby': string | undefined;
  }) => ReactNode;
}

function Pole({ label, error, children }: PoleProps) {
  const id = useId();

  return (
    <div className="forma__pole">
      <label className="forma__pole">
        <span className="forma__etiket">{label}</span>
        {children({
          className: 'forma__vhod',
          'aria-invalid': error ? true : undefined,
          'aria-describedby': error ? id : undefined,
        })}
      </label>
      {error && (
        <p className="forma__greshka" id={id}>
          {error}
        </p>
      )}
    </div>
  );
}
