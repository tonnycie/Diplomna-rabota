import { useEffect, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import {
  iztriyMetodNaDostavka,
  iztriyNachinNaPlashtane,
  sazdayMetodNaDostavka,
  sazdayNachinNaPlashtane,
  vzemiMetodiNaDostavka,
  vzemiNachiniNaPlashtane,
  zapishiMetodNaDostavka,
  zapishiNachinNaPlashtane,
} from '../api/magazin';
import type {
  PaymentMethod,
  PaymentMethodInput,
  ShippingMethod,
  ShippingMethodInput,
} from '../api/magazin';
import { Pole } from '../components/Pole';

// ДВА чужди листа, и двата нарочно.
//
// `Pole` рисува `forma__pole`, `forma__etiket` и `forma__vhod`, а те живеят в
// листа на шаблона `FormPage` — екран, който този тук НЕ ползва, защото има
// две таблици, а не едно дърво от полета. Без този внос полетата в диалозите
// излизат голи: етикет вляво, вход с ширина по подразбиране.
//
// `TaksonomiyaForma.css` носи `taks-forma__dialog` — конвенцията на панела за
// диалог с полета. Същата, която ползват атрибутите, марките, таговете и
// пренасочванията.
//
// Това се намери с ОЧИ, не с тест: екранът отваряше диалога, записваше и
// минаваше всички проверки, а изглеждаше счупен. Същият пропуск се оказа и в
// `PrenasochvaniyaPage`, където стои от Етап 6 — невидим, защото човек обикновено
// идва там от друг екран, който вече е заредил листа.
import '../components/templates/FormPage.css';
import './TaksonomiyaForma.css';

import './Nastroyki.css';

const PRAZEN_METOD: ShippingMethodInput = {
  code: '',
  name: '',
  description: null,
  carrier: null,
  price: 0,
  freeOver: null,
  leadTimeDaysMin: 1,
  leadTimeDaysMax: 1,
  requiresOffice: false,
  isActive: true,
  sortOrder: 0,
};

const PRAZNO_PLASHTANE: PaymentMethodInput = {
  code: '',
  name: '',
  description: null,
  surcharge: 0,
  isActive: true,
  sortOrder: 0,
};

/**
 * Доставка и плащане (Етап 11).
 *
 * Един екран за двете, не два: търговецът ги пипа заедно — включването на нов
 * метод на доставка почти винаги идва с въпроса „а как се плаща за него“. Два
 * екрана биха значели две обиколки през менюто за едно решение.
 */
export function DostavkaNastroykiPage() {
  const opashka = useQueryClient();

  const metodi = useQuery({
    queryKey: ['metodi-dostavka'],
    queryFn: vzemiMetodiNaDostavka,
  });

  const plashtaniya = useQuery({
    queryKey: ['nachini-plashtane'],
    queryFn: vzemiNachiniNaPlashtane,
  });

  const [problem, setProblem] = useState<string | null>(null);
  const [redaktiran, setRedaktiran] = useState<ShippingMethod | 'nov' | null>(null);
  const [redaktiranoPlashtane, setRedaktiranoPlashtane] = useState<PaymentMethod | 'nov' | null>(
    null,
  );

  const zapisNaMetod = useMutation({
    mutationFn: ({ id, telo }: { id: string | null; telo: ShippingMethodInput }) =>
      id === null ? sazdayMetodNaDostavka(telo) : zapishiMetodNaDostavka(id, telo),
    onSuccess: () => {
      setRedaktiran(null);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['metodi-dostavka'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const iztrivaneNaMetod = useMutation({
    mutationFn: (id: string) => iztriyMetodNaDostavka(id),
    onSuccess: () => {
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['metodi-dostavka'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const zapisNaPlashtane = useMutation({
    mutationFn: ({ id, telo }: { id: string | null; telo: PaymentMethodInput }) =>
      id === null ? sazdayNachinNaPlashtane(telo) : zapishiNachinNaPlashtane(id, telo),
    onSuccess: () => {
      setRedaktiranoPlashtane(null);
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['nachini-plashtane'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  const iztrivaneNaPlashtane = useMutation({
    mutationFn: (id: string) => iztriyNachinNaPlashtane(id),
    onSuccess: () => {
      setProblem(null);
      void opashka.invalidateQueries({ queryKey: ['nachini-plashtane'] });
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka)),
  });

  if (metodi.isPending || plashtaniya.isPending) {
    return <p style={{ color: 'var(--ink2)' }}>Зареждане…</p>;
  }

  if (metodi.error || plashtaniya.error) {
    return (
      <p className="taks-forma__problem" role="alert">
        {opishiGreshka(metodi.error ?? plashtaniya.error)}
      </p>
    );
  }

  return (
    <section>
      <h1 style={{ fontSize: 26, marginBottom: 8 }}>Доставка и плащане</h1>

      <p style={{ color: 'var(--ink2)', fontSize: 14, maxWidth: 680 }}>
        Методите, които клиентът вижда на втората стъпка от поръчката. Срокът се
        изписва като конкретна дата: тя се изчислява от работните дни, официалните
        празници и часа на приключване.
      </p>

      {problem && (
        <p className="taks-forma__problem" role="alert" style={{ marginTop: 14 }}>
          {problem}
        </p>
      )}

      <h2 className="nastr__podglava">Методи на доставка</h2>

      <table className="nastr__tablica">
        <thead>
          <tr>
            <th>Име</th>
            <th>Код</th>
            <th>Цена</th>
            <th>Безплатна над</th>
            <th>Срок</th>
            <th>Офис</th>
            <th>Състояние</th>
            <th aria-label="Действия" />
          </tr>
        </thead>
        <tbody>
          {(metodi.data ?? []).map((metod) => (
            <tr key={metod.id}>
              <td>
                <strong>{metod.name}</strong>
                {metod.description && <div className="nastr__dreben">{metod.description}</div>}
              </td>
              <td><code>{metod.code}</code></td>
              <td>{metod.price.toFixed(2)} €</td>
              <td>
                {metod.freeOver === null
                  ? <span className="nastr__dreben">общия праг</span>
                  : metod.freeOver === 0
                    ? 'винаги'
                    : `${metod.freeOver.toFixed(2)} €`}
              </td>
              <td>
                {metod.leadTimeDaysMin === metod.leadTimeDaysMax
                  ? `${metod.leadTimeDaysMin} р.д.`
                  : `${metod.leadTimeDaysMin}–${metod.leadTimeDaysMax} р.д.`}
              </td>
              <td>{metod.requiresOffice ? 'да' : '—'}</td>
              <td>{metod.isActive ? 'включен' : 'изключен'}</td>
              <td className="nastr__deystviya">
                <button type="button" onClick={() => setRedaktiran(metod)}>
                  Промени
                </button>
                <button
                  type="button"
                  className="nastr__opasno-but"
                  onClick={() => iztrivaneNaMetod.mutate(metod.id)}
                >
                  Изтрий
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <button type="button" className="nastr__dobavi" onClick={() => setRedaktiran('nov')}>
        + Нов метод
      </button>

      <h2 className="nastr__podglava">Начини на плащане</h2>

      <table className="nastr__tablica">
        <thead>
          <tr>
            <th>Име</th>
            <th>Код</th>
            <th>Надценка</th>
            <th>Състояние</th>
            <th aria-label="Действия" />
          </tr>
        </thead>
        <tbody>
          {(plashtaniya.data ?? []).map((metod) => (
            <tr key={metod.id}>
              <td>
                <strong>{metod.name}</strong>
                {metod.description && <div className="nastr__dreben">{metod.description}</div>}
              </td>
              <td><code>{metod.code}</code></td>
              <td>{metod.surcharge === 0 ? '—' : `${metod.surcharge.toFixed(2)} €`}</td>
              <td>{metod.isActive ? 'включен' : 'изключен'}</td>
              <td className="nastr__deystviya">
                <button type="button" onClick={() => setRedaktiranoPlashtane(metod)}>
                  Промени
                </button>
                <button
                  type="button"
                  className="nastr__opasno-but"
                  onClick={() => iztrivaneNaPlashtane.mutate(metod.id)}
                >
                  Изтрий
                </button>
              </td>
            </tr>
          ))}
        </tbody>
      </table>

      <button
        type="button"
        className="nastr__dobavi"
        onClick={() => setRedaktiranoPlashtane('nov')}
      >
        + Нов начин
      </button>

      <p className="forma__podskazka" style={{ marginTop: 18, maxWidth: 680 }}>
        Офисите на куриерите са демонстрационни данни и нямат екран: истинският
        списък идва от синхронизация с Еконт и Спиди, а ръчното въвеждане на
        четиристотин офиса е екран, който никой няма да ползва.
      </p>

      {redaktiran !== null && (
        <MetodDialog
          metod={redaktiran === 'nov' ? null : redaktiran}
          zapazva={zapisNaMetod.isPending}
          onOtkaz={() => setRedaktiran(null)}
          onZapis={(telo) =>
            zapisNaMetod.mutate({ id: redaktiran === 'nov' ? null : redaktiran.id, telo })
          }
        />
      )}

      {redaktiranoPlashtane !== null && (
        <PlashtaneDialog
          metod={redaktiranoPlashtane === 'nov' ? null : redaktiranoPlashtane}
          zapazva={zapisNaPlashtane.isPending}
          onOtkaz={() => setRedaktiranoPlashtane(null)}
          onZapis={(telo) =>
            zapisNaPlashtane.mutate({
              id: redaktiranoPlashtane === 'nov' ? null : redaktiranoPlashtane.id,
              telo,
            })
          }
        />
      )}
    </section>
  );
}

function MetodDialog({
  metod,
  zapazva,
  onZapis,
  onOtkaz,
}: {
  metod: ShippingMethod | null;
  zapazva: boolean;
  onZapis: (telo: ShippingMethodInput) => void;
  onOtkaz: () => void;
}) {
  const [chernova, setChernova] = useState<ShippingMethodInput>(
    metod === null ? PRAZEN_METOD : { ...metod },
  );

  /** Празно поле значи „ползвай общия праг“; нула значи „винаги безплатна“. */
  const [pragTekst, setPragTekst] = useState(
    metod === null || metod.freeOver === null ? '' : String(metod.freeOver),
  );

  const dialogRef = useRef<HTMLDialogElement>(null);

  // `showModal()`, не `<div role="dialog">`: истинският `<dialog>` носи
  // фокус-капан, затваряне с Esc и `::backdrop` даром. Ръчният препис на
  // всяко от трите рано или късно изпуска едното.
  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  function postavi(chast: Partial<ShippingMethodInput>) {
    setChernova((predi) => ({ ...predi, ...chast }));
  }

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onOtkaz}
      aria-label={metod === null ? 'Нов метод на доставка' : 'Промяна на метод'}
    >
      <div>
        <h2>{metod === null ? 'Нов метод на доставка' : chernova.name}</h2>

        <Pole id="m-kod" label="Код" required hint="По него правилата познават метода: office, address, locker.">
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.code}
              onChange={(sabitie) => postavi({ code: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="m-ime" label="Име" required>
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.name}
              onChange={(sabitie) => postavi({ name: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="m-opisanie" label="Ред под името" hint="„над 400 офиса“, „куриерът звъни преди това“.">
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.description ?? ''}
              onChange={(sabitie) => postavi({ description: sabitie.target.value || null })}
            />
          )}
        </Pole>

        <div className="forma__dve">
          <Pole id="m-cena" label="Цена (€)">
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="number"
                min={0}
                step="0.01"
                value={chernova.price}
                onChange={(sabitie) => postavi({ price: Number(sabitie.target.value) })}
              />
            )}
          </Pole>

          <Pole
            id="m-prag"
            label="Безплатна над (€)"
            hint="Празно: ползва общия праг. Нула: винаги безплатна."
          >
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="number"
                min={0}
                step="0.01"
                value={pragTekst}
                onChange={(sabitie) => {
                  const stoynost = sabitie.target.value;

                  setPragTekst(stoynost);
                  postavi({ freeOver: stoynost.trim() === '' ? null : Number(stoynost) });
                }}
              />
            )}
          </Pole>
        </div>

        <div className="forma__dve">
          <Pole id="m-srok-min" label="Срок, най-малко (работни дни)">
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="number"
                min={0}
                value={chernova.leadTimeDaysMin}
                onChange={(sabitie) => postavi({ leadTimeDaysMin: Number(sabitie.target.value) })}
              />
            )}
          </Pole>

          <Pole id="m-srok-max" label="Срок, най-много">
            {(pole) => (
              <input
                {...pole}
                className="forma__vhod"
                type="number"
                min={0}
                value={chernova.leadTimeDaysMax}
                onChange={(sabitie) => postavi({ leadTimeDaysMax: Number(sabitie.target.value) })}
              />
            )}
          </Pole>
        </div>

        <Pole id="m-prevozvach" label="Превозвач" hint="„Еконт“, „Спиди“ или празно.">
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.carrier ?? ''}
              onChange={(sabitie) => postavi({ carrier: sabitie.target.value || null })}
            />
          )}
        </Pole>

        <label className="forma__kutiyka">
          <input
            type="checkbox"
            checked={chernova.requiresOffice}
            onChange={(sabitie) => postavi({ requiresOffice: sabitie.target.checked })}
          />
          Иска избран офис
        </label>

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
            disabled={zapazva || chernova.code.trim() === '' || chernova.name.trim() === ''}
            onClick={() => onZapis(chernova)}
          >
            {zapazva ? 'Записваме…' : 'Запази'}
          </button>
        </div>
      </div>
    </dialog>
  );
}

function PlashtaneDialog({
  metod,
  zapazva,
  onZapis,
  onOtkaz,
}: {
  metod: PaymentMethod | null;
  zapazva: boolean;
  onZapis: (telo: PaymentMethodInput) => void;
  onOtkaz: () => void;
}) {
  const [chernova, setChernova] = useState<PaymentMethodInput>(
    metod === null ? PRAZNO_PLASHTANE : { ...metod },
  );

  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    dialogRef.current?.showModal();
  }, []);

  function postavi(chast: Partial<PaymentMethodInput>) {
    setChernova((predi) => ({ ...predi, ...chast }));
  }

  return (
    <dialog
      className="taks-forma__dialog"
      ref={dialogRef}
      onCancel={onOtkaz}
      aria-label={metod === null ? 'Нов начин на плащане' : 'Промяна на начин'}
    >
      <div>
        <h2>{metod === null ? 'Нов начин на плащане' : chernova.name}</h2>

        <Pole id="p-kod" label="Код" required hint="cod, bank или card.">
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.code}
              onChange={(sabitie) => postavi({ code: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="p-ime" label="Име" required>
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.name}
              onChange={(sabitie) => postavi({ name: sabitie.target.value })}
            />
          )}
        </Pole>

        <Pole id="p-opisanie" label="Ред под името">
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              value={chernova.description ?? ''}
              onChange={(sabitie) => postavi({ description: sabitie.target.value || null })}
            />
          )}
        </Pole>

        <Pole
          id="p-nadcenka"
          label="Надценка (€)"
          hint="Нула. Страницата обещава „без такси след този екран“ — всяко друго число нарушава обещанието."
        >
          {(pole) => (
            <input
              {...pole}
              className="forma__vhod"
              type="number"
              min={0}
              step="0.01"
              value={chernova.surcharge}
              onChange={(sabitie) => postavi({ surcharge: Number(sabitie.target.value) })}
            />
          )}
        </Pole>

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
            disabled={zapazva || chernova.code.trim() === '' || chernova.name.trim() === ''}
            onClick={() => onZapis(chernova)}
          >
            {zapazva ? 'Записваме…' : 'Запази'}
          </button>
        </div>
      </div>
    </dialog>
  );
}
