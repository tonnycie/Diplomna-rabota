import { useEffect, useMemo, useRef, useState } from 'react';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';

import { evro } from '@shared/pari';

import { tarsiAtributi, vzemiStoynostite } from '../api/atributi';
import { greshkiPoPoleta, opishiGreshka } from '../api/greshki';
import { imeNaRolya, vzemiGaleriyata } from '../api/produkt-sadarzhanie';
import {
  generirayMatrica,
  imeNaVariant,
  iztriyVariant,
  podredivariantite,
  redaktirayVariant,
  TAVAN_NA_MATRICATA,
  TAVAN_NA_OSITE,
  vzemiIstoriyataNaCenata,
  vzemiVariantite,
} from '../api/varianti';
import type { VariantGenerateResult, VariantItem, VariantUpdate } from '../api/varianti';
import { razmeni } from '../podredba';

interface ProduktVariantiProps {
  produktId: string;
  mozheDaPishe: boolean;
}

interface Stoynosti {
  sku: string;
  price: string;
  salePrice: string;
  saleStartsAt: string;
  saleEndsAt: string;
  stock: string;
  lowStockThreshold: string;
  packSize: string;
  productImageId: string;
  isActive: boolean;
}

const DATA_I_CHAS = new Intl.DateTimeFormat('bg-BG', { dateStyle: 'short', timeStyle: 'short' });

/** ISO от сървъра → стойност за `datetime-local`, в местното време на човека. */
function kamPole(iso: string | null): string {
  if (!iso) {
    return '';
  }

  const kogato = new Date(iso);
  const otmestvane = kogato.getTimezoneOffset() * 60_000;

  return new Date(kogato.getTime() - otmestvane).toISOString().slice(0, 16);
}

/** `datetime-local` → ISO с отместване. Празното значи „без период“. */
function otPole(stoynost: string): string | null {
  if (!stoynost) {
    return null;
  }

  const kogato = new Date(stoynost);

  return Number.isNaN(kogato.getTime()) ? null : kogato.toISOString();
}

function chislo(stoynost: string): number | null {
  const izchisteno = stoynost.trim().replace(',', '.');

  if (izchisteno.length === 0) {
    return null;
  }

  const kato = Number(izchisteno);

  return Number.isFinite(kato) ? kato : null;
}

function otVarianta(variant: VariantItem): Stoynosti {
  return {
    sku: variant.sku ?? '',
    price: String(variant.price),
    salePrice: variant.salePrice === null ? '' : String(variant.salePrice),
    saleStartsAt: kamPole(variant.saleStartsAt),
    saleEndsAt: kamPole(variant.saleEndsAt),
    stock: String(variant.stock),
    lowStockThreshold:
      variant.lowStockThreshold === null ? '' : String(variant.lowStockThreshold),
    packSize: variant.packSize === null ? '' : String(variant.packSize),
    productImageId: variant.productImageId ?? '',
    isActive: variant.isActive,
  };
}

function kamZayavka(stoynosti: Stoynosti): VariantUpdate {
  return {
    sku: stoynosti.sku.trim() === '' ? null : stoynosti.sku.trim(),
    price: chislo(stoynosti.price) ?? 0,
    salePrice: chislo(stoynosti.salePrice),
    saleStartsAt: otPole(stoynosti.saleStartsAt),
    saleEndsAt: otPole(stoynosti.saleEndsAt),
    stock: chislo(stoynosti.stock) ?? 0,
    lowStockThreshold: chislo(stoynosti.lowStockThreshold),
    packSize: chislo(stoynosti.packSize),
    productImageId: stoynosti.productImageId === '' ? null : stoynosti.productImageId,
    isActive: stoynosti.isActive,
    axes: null,
  };
}

/**
 * Табът „Варианти“ — онова, което клиентът слага в количката (Ф2.1, Ф2.2).
 *
 * Два вида екран, според продукта. Продукт без оси има точно един вариант
 * (Р40) и показва трите полета направо: таблица с един ред, в която всяка
 * колона е едно число, е по-трудна за четене от три полета. Продукт с оси
 * показва таблицата и матрицата.
 *
 * Редът се променя в диалог, както стойностите на атрибут в Етап 4: редът в
 * таблицата носи осем полета, а осем полета на ред правят таблица, в която не
 * се вижда кое с кое е.
 */
export function ProduktVarianti({ produktId, mozheDaPishe }: ProduktVariantiProps) {
  const kesh = useQueryClient();

  const [problem, setProblem] = useState<string | null>(null);
  const [zaRedaktirane, setZaRedaktirane] = useState<VariantItem | null>(null);
  const [istoriyaZa, setIstoriyaZa] = useState<string | null>(null);
  const [izhod, setIzhod] = useState<VariantGenerateResult | null>(null);

  const varianti = useQuery({
    queryKey: ['produkt-varianti', produktId],
    queryFn: () => vzemiVariantite(produktId),
  });

  const galeriya = useQuery({
    queryKey: ['produkt-galeriya', produktId],
    queryFn: () => vzemiGaleriyata(produktId),
  });

  async function opresni() {
    await kesh.invalidateQueries({ queryKey: ['produkt-varianti', produktId] });
    await kesh.invalidateQueries({ queryKey: ['produkt', produktId] });
    await kesh.invalidateQueries({ queryKey: ['produkti'] });
  }

  const iztriy = useMutation({
    mutationFn: (id: string) => iztriyVariant(id),
    onSuccess: async () => {
      setProblem(null);
      await opresni();
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka, 'Вариантът го няма.')),
  });

  const podredi = useMutation({
    mutationFn: (ids: string[]) => podredivariantite(produktId, ids),
    onSuccess: async () => {
      setProblem(null);
      await opresni();
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka, 'Продуктът го няма.')),
  });

  const redove = varianti.data ?? [];

  // Продукт без оси има точно един вариант (Р40) — и тогава екранът показва
  // трите полета направо, без таблица.
  const edinstven = redove.length === 1 && redove[0]?.axisKey === '' ? redove[0] : undefined;

  function premesti(nomer: number, posoka: -1 | 1) {
    const kam = nomer + posoka;

    if (kam < 0 || kam >= redove.length) {
      return;
    }

    podredi.mutate(razmeni(redove.map((variant) => variant.id), nomer, kam));
  }

  if (varianti.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда…</p>;
  }

  if (varianti.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        {opishiGreshka(varianti.error, 'Вариантите не се заредиха.')}
      </p>
    );
  }

  return (
    <div className="prod-varianti">
      {problem && <p className="forma__greshka">{problem}</p>}

      {edinstven ? (
        <>
          <p className="forma__podskazka">
            Продуктът се продава като един артикул. Цената, артикулният номер и
            наличността са негови — не на продукта — защото в мига, в който се
            появи втори вариант, те стават различни за всеки.
          </p>

          <PolyaNaVariant
            variant={edinstven}
            galeriya={galeriya.data ?? []}
            mozheDaPishe={mozheDaPishe}
            onZapisan={opresni}
          />
        </>
      ) : (
        <>
          <p className="forma__podskazka">
            Всеки ред има своя цена, артикулен номер, наличност и снимка.
            Подредбата е редът на бутоните в селектора на страницата.
          </p>

          <div className="prod-tabl-obvivka">
            <table className="prod-tabl">
              <thead>
                <tr>
                  <th scope="col">Вариант</th>
                  <th scope="col">Артикулен номер</th>
                  <th scope="col" className="prod-tabl__dyasno">Цена</th>
                  <th scope="col" className="prod-tabl__dyasno">Наличност</th>
                  <th scope="col">Снимка</th>
                  <th scope="col">Състояние</th>
                  <th scope="col">
                    <span className="prod-tabl__skrito">Действия</span>
                  </th>
                </tr>
              </thead>

              <tbody>
                {redove.map((variant, nomer) => (
                  <tr key={variant.id}>
                    <th scope="row" className="prod-tabl__os">
                      {variant.axes.length > 0 ? (
                        <span className="prod-osi">
                          {variant.axes.map((os) => (
                            <span className="prod-os" key={os.attributeValueId}>
                              {os.swatchHex && (
                                <span
                                  className="atr-mostra"
                                  style={{
                                    background: os.swatchHex2
                                      ? `linear-gradient(135deg, ${os.swatchHex} 50%, ${os.swatchHex2} 50%)`
                                      : os.swatchHex,
                                  }}
                                  aria-hidden="true"
                                />
                              )}
                              {os.shortLabel ?? os.valueName}
                            </span>
                          ))}
                        </span>
                      ) : (
                        <span style={{ color: 'var(--ink2)' }}>без оси</span>
                      )}
                    </th>

                    <td>
                      {variant.sku ?? (
                        <span style={{ color: 'var(--error)' }}>липсва</span>
                      )}
                    </td>

                    <td className="prod-tabl__dyasno">
                      <span className="prod-suma">{evro(variant.price)}</span>
                      {variant.salePrice !== null && (
                        <>
                          {' '}
                          <span className="prod-suma prod-promociya">
                            → {evro(variant.salePrice)}
                          </span>
                        </>
                      )}
                    </td>

                    <td className="prod-tabl__dyasno">
                      <span
                        className={
                          variant.lowStockThreshold !== null
                          && variant.stock <= variant.lowStockThreshold
                            ? 'prod-nalichnost--nisko'
                            : undefined
                        }
                      >
                        {variant.stock}
                      </span>
                    </td>

                    <td>
                      {variant.productImageId ? (
                        <span style={{ color: 'var(--ink2)' }}>своя</span>
                      ) : (
                        <span style={{ color: 'var(--line)' }}>от галерията</span>
                      )}
                    </td>

                    <td>
                      {variant.isActive ? (
                        'активен'
                      ) : (
                        <span style={{ color: 'var(--error)' }}>скрит</span>
                      )}
                    </td>

                    <td className="prod-tabl__deystviya">
                      <button
                        type="button"
                        className="forma__but"
                        disabled={!mozheDaPishe || nomer === 0}
                        aria-label={`Премести ${imeNaVariant(variant)} нагоре`}
                        onClick={() => premesti(nomer, -1)}
                      >
                        ↑
                      </button>

                      <button
                        type="button"
                        className="forma__but"
                        disabled={!mozheDaPishe || nomer === redove.length - 1}
                        aria-label={`Премести ${imeNaVariant(variant)} надолу`}
                        onClick={() => premesti(nomer, 1)}
                      >
                        ↓
                      </button>

                      <button
                        type="button"
                        className="forma__but"
                        onClick={() =>
                          setIstoriyaZa((predishno) =>
                            predishno === variant.id ? null : variant.id,
                          )
                        }
                      >
                        История
                      </button>

                      {mozheDaPishe && (
                        <>
                          <button
                            type="button"
                            className="forma__but"
                            onClick={() => setZaRedaktirane(variant)}
                          >
                            Промени
                          </button>

                          <button
                            type="button"
                            className="forma__but forma__but--tih"
                            disabled={redove.length === 1}
                            title={
                              redove.length === 1
                                ? 'Последният вариант не се трие: продукт без вариант не може да се сложи в количка.'
                                : undefined
                            }
                            onClick={() => iztriy.mutate(variant.id)}
                          >
                            Изтрий
                          </button>
                        </>
                      )}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
        </>
      )}

      {istoriyaZa && <IstoriyaNaCenata variantId={istoriyaZa} />}

      {mozheDaPishe && (
        <Matrica
          produktId={produktId}
          samoEdin={edinstven !== undefined}
          onGotovo={async (rezultat) => {
            setIzhod(rezultat);
            await opresni();
          }}
        />
      )}

      {izhod && (
        <p className="prod-izhod">
          {/* Числата са част от отговора нарочно: без тях редакторът натиска
              бутона, вижда девет реда вместо дванайсет и не знае защо. */}
          Създадени: {izhod.created}. Прескочени, защото вече ги е имало:{' '}
          {izhod.skipped}.
          {izhod.removedEmpty > 0
            ? ' Общият вариант без оси отпадна — продукт с оси не може да има и такъв.'
            : ''}
        </p>
      )}

      {zaRedaktirane && (
        <VariantDialog
          variant={zaRedaktirane}
          galeriya={galeriya.data ?? []}
          onZatvori={() => setZaRedaktirane(null)}
          onZapisan={async () => {
            setZaRedaktirane(null);
            await opresni();
          }}
        />
      )}
    </div>
  );
}

// --- Полетата на един вариант --------------------------------------------

interface PolyaProps {
  variant: VariantItem;
  galeriya: { id: string; role: string | null; sortOrder: number }[];
  mozheDaPishe: boolean;
  onZapisan: () => Promise<void> | void;
}

/**
 * Полетата на вариант, без обвивка. Ползват се на две места — направо в таба
 * при продукт без оси и в диалога при продукт с оси — за да не се разминат
 * правилата за промоцията между двата екрана.
 */
function PolyaNaVariant({ variant, galeriya, mozheDaPishe, onZapisan }: PolyaProps) {
  const [stoynosti, setStoynosti] = useState<Stoynosti>(otVarianta(variant));
  const [nachalni, setNachalni] = useState<Stoynosti>(otVarianta(variant));
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [problem, setProblem] = useState<string | null>(null);

  useEffect(() => {
    const novi = otVarianta(variant);

    setStoynosti(novi);
    setNachalni(novi);
  }, [variant]);

  const promeneno = useMemo(
    () => JSON.stringify(stoynosti) !== JSON.stringify(nachalni),
    [stoynosti, nachalni],
  );

  function postavi(promyana: Partial<Stoynosti>) {
    setStoynosti((predishni) => ({ ...predishni, ...promyana }));
    setPoPoleta({});
  }

  const zapazi = useMutation({
    mutationFn: () => redaktirayVariant(variant.id, kamZayavka(stoynosti)),
    onSuccess: async (rezultat) => {
      setProblem(null);
      setPoPoleta({});
      setNachalni(otVarianta(rezultat));

      await onZapisan();
    },
    onError: (greshka) => {
      setPoPoleta(greshkiPoPoleta(greshka));
      setProblem(opishiGreshka(greshka, 'Вариантът го няма.'));
    },
  });

  return (
    <div className="prod-variant-polya">
      {problem && <p className="forma__greshka">{problem}</p>}

      <div className="prod-reshetka">
        <label className="forma__pole">
          <span className="forma__etiket">Артикулен номер</span>

          <input
            className="forma__vhod"
            type="text"
            value={stoynosti.sku}
            maxLength={64}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ sku: event.target.value })}
          />

          {poPoleta.sku && <span className="forma__greshka">{poPoleta.sku}</span>}
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Цена, €</span>

          <input
            className="forma__vhod"
            type="number"
            min={0}
            step="0.01"
            value={stoynosti.price}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ price: event.target.value })}
          />

          {poPoleta.price && <span className="forma__greshka">{poPoleta.price}</span>}
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Наличност</span>

          <input
            className="forma__vhod"
            type="number"
            min={0}
            step="1"
            value={stoynosti.stock}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ stock: event.target.value })}
          />

          {poPoleta.stock && <span className="forma__greshka">{poPoleta.stock}</span>}
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Промоционална цена, €</span>

          <input
            className="forma__vhod"
            type="number"
            min={0}
            step="0.01"
            value={stoynosti.salePrice}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ salePrice: event.target.value })}
          />

          {poPoleta.salePrice ? (
            <span className="forma__greshka">{poPoleta.salePrice}</span>
          ) : (
            <span className="forma__podskazka">
              Зачертаната цена се показва само когато редовната е най-ниската от
              последните 30 дни.
            </span>
          )}
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Промоцията започва</span>

          <input
            className="forma__vhod"
            type="datetime-local"
            value={stoynosti.saleStartsAt}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ saleStartsAt: event.target.value })}
          />

          {poPoleta.saleStartsAt && (
            <span className="forma__greshka">{poPoleta.saleStartsAt}</span>
          )}
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Промоцията свършва</span>

          <input
            className="forma__vhod"
            type="datetime-local"
            value={stoynosti.saleEndsAt}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ saleEndsAt: event.target.value })}
          />

          {poPoleta.saleEndsAt && <span className="forma__greshka">{poPoleta.saleEndsAt}</span>}
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Праг за ниска наличност</span>

          <input
            className="forma__vhod"
            type="number"
            min={0}
            step="1"
            value={stoynosti.lowStockThreshold}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ lowStockThreshold: event.target.value })}
          />

          <span className="forma__podskazka">
            Празно значи без следене. Под прага редът излиза в „под прага“ в
            списъка.
          </span>
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Брой в опаковка</span>

          <input
            className="forma__vhod"
            type="number"
            min={1}
            step="1"
            value={stoynosti.packSize}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ packSize: event.target.value })}
          />

          <span className="forma__podskazka">
            За консумативите: „6 броя“ дава и цена на патронче.
          </span>
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Снимка от галерията</span>

          <select
            className="forma__vhod"
            value={stoynosti.productImageId}
            disabled={!mozheDaPishe}
            onChange={(event) => postavi({ productImageId: event.target.value })}
          >
            <option value="">както е в галерията</option>
            {galeriya.map((snimka, nomer) => (
              <option key={snimka.id} value={snimka.id}>
                {nomer + 1}. {imeNaRolya(snimka.role)}
              </option>
            ))}
          </select>

          {poPoleta.productImageId && (
            <span className="forma__greshka">{poPoleta.productImageId}</span>
          )}
        </label>
      </div>

      <label className="prod-otmetka">
        <input
          type="checkbox"
          checked={stoynosti.isActive}
          disabled={!mozheDaPishe}
          onChange={(event) => postavi({ isActive: event.target.checked })}
        />
        активен — скритият вариант не се показва в селектора
      </label>

      {mozheDaPishe && (
        <div className="prod-variant-polya__dolu">
          <button
            type="button"
            className="forma__but forma__but--glaven"
            disabled={!promeneno || zapazi.isPending}
            onClick={() => zapazi.mutate()}
          >
            {zapazi.isPending ? 'Записване…' : 'Запази варианта'}
          </button>

          {promeneno && <span className="forma__znak">Незаписани промени</span>}
        </div>
      )}
    </div>
  );
}

// --- Диалогът за един ред ------------------------------------------------

interface DialogProps {
  variant: VariantItem;
  galeriya: { id: string; role: string | null; sortOrder: number }[];
  onZatvori: () => void;
  onZapisan: () => Promise<void> | void;
}

function VariantDialog({ variant, galeriya, onZatvori, onZapisan }: DialogProps) {
  const dialogRef = useRef<HTMLDialogElement>(null);

  useEffect(() => {
    const node = dialogRef.current;

    if (node && !node.open) {
      node.showModal();
    }
  }, []);

  return (
    <dialog
      className="forma__dialog prod-dialog"
      ref={dialogRef}
      onCancel={onZatvori}
      aria-label={`Вариант ${imeNaVariant(variant)}`}
    >
      <h2>Вариант {imeNaVariant(variant)}</h2>

      <PolyaNaVariant
        variant={variant}
        galeriya={galeriya}
        mozheDaPishe
        onZapisan={onZapisan}
      />

      <div className="forma__dialog-butoni">
        <button type="button" className="forma__but forma__but--tih" onClick={onZatvori}>
          Затвори
        </button>
      </div>
    </dialog>
  );
}

// --- Историята на цената -------------------------------------------------

function IstoriyaNaCenata({ variantId }: { variantId: string }) {
  const istoriya = useQuery({
    queryKey: ['variant-istoriya', variantId],
    queryFn: () => vzemiIstoriyataNaCenata(variantId),
  });

  if (istoriya.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда историята…</p>;
  }

  if (istoriya.error) {
    return (
      <p className="taks-forma__sastoyanie taks-forma__sastoyanie--greshka">
        Историята не се зареди.
      </p>
    );
  }

  const redove = istoriya.data ?? [];

  return (
    <div className="prod-istoriya">
      <h3 className="prod-istoriya__zaglavie">История на цената</h3>

      <p className="forma__podskazka">
        Пази се от първия ден. Правилото „зачертана цена само когато редовната е
        най-ниската от последните 30 дни“ чете точно тези редове.
      </p>

      {redove.length === 0 ? (
        <p className="prod-prazno">Няма записи.</p>
      ) : (
        <ol className="prod-istoriya__spisak">
          {redove.map((red) => (
            <li key={`${red.changedAt}-${red.price}`}>
              <span className="prod-istoriya__data">
                {DATA_I_CHAS.format(new Date(red.changedAt))}
              </span>
              <span>{evro(red.price)}</span>
              {red.salePrice !== null && (
                <span className="prod-promociya">
                  промоция {evro(red.salePrice)}
                </span>
              )}
            </li>
          ))}
        </ol>
      )}
    </div>
  );
}

// --- Матрицата -----------------------------------------------------------

interface MatricaProps {
  produktId: string;
  samoEdin: boolean;
  onGotovo: (rezultat: VariantGenerateResult) => Promise<void> | void;
}

const NAY_MNOGO_OSI = 100;

function Matrica({ produktId, samoEdin, onGotovo }: MatricaProps) {
  const [otvorena, setOtvorena] = useState(false);
  const [izbrani, setIzbrani] = useState<string[]>([]);
  const [stoynostiPoOs, setStoynostiPoOs] = useState<Record<string, string[]>>({});
  const [osnova, setOsnova] = useState('');
  const [cena, setCena] = useState('');
  const [nalichnost, setNalichnost] = useState('');
  const [problem, setProblem] = useState<string | null>(null);

  // Само отметнатите като ос и само активните: сървърът отказва атрибут без
  // отметката с „product.axis_not_variant“.
  const osi = useQuery({
    queryKey: ['atributi-osi'],
    queryFn: () =>
      tarsiAtributi({
        search: '',
        kind: '',
        groupId: '',
        isVariantAxis: 'true',
        isFilterable: '',
        isActive: 'true',
        sort: 'name',
        desc: false,
        page: 1,
        pageSize: NAY_MNOGO_OSI,
      }),
    enabled: otvorena,
  });

  const generiray = useMutation({
    mutationFn: () =>
      generirayMatrica(produktId, {
        axes: izbrani.map((attributeId) => ({
          attributeId,
          valueIds: stoynostiPoOs[attributeId] ?? [],
        })),
        price: chislo(cena),
        stock: chislo(nalichnost),
        skuPrefix: osnova.trim() === '' ? null : osnova.trim(),
      }),
    onSuccess: async (rezultat) => {
      setProblem(null);
      setIzbrani([]);
      setStoynostiPoOs({});
      setOtvorena(false);

      await onGotovo(rezultat);
    },
    onError: (greshka) => setProblem(opishiGreshka(greshka, 'Продуктът го няма.')),
  });

  const broyRedove = izbrani.reduce(
    (sbor, atribut) => sbor * Math.max((stoynostiPoOs[atribut] ?? []).length, 0),
    izbrani.length === 0 ? 0 : 1,
  );

  if (!otvorena) {
    return (
      <div className="prod-varianti__dolu">
        <button
          type="button"
          className="forma__but forma__but--glaven"
          onClick={() => setOtvorena(true)}
        >
          {samoEdin ? 'Направи варианти по оси' : 'Добави варианти по оси'}
        </button>
      </div>
    );
  }

  return (
    <div className="prod-matrica">
      <h3 className="prod-istoriya__zaglavie">Матрица от оси</h3>

      <p className="forma__podskazka">
        Избери до {TAVAN_NA_OSITE} оси и стойностите по тях. Матрицата прави по
        един вариант за всяко съчетание — най-много {TAVAN_NA_MATRICATA}{' '}
        наведнъж. Съществуващите съчетания се прескачат.
      </p>

      {problem && <p className="forma__greshka">{problem}</p>}

      {osi.isPending && <p className="taks-forma__sastoyanie">Зарежда осите…</p>}

      {osi.data?.items.length === 0 && (
        <p className="prod-prazno">
          Няма атрибути, отметнати като ос на вариант. Отметката се слага в
          екрана на атрибута.
        </p>
      )}

      <ul className="prod-matrica__osi">
        {(osi.data?.items ?? []).map((atribut) => {
          const vzet = izbrani.includes(atribut.id);

          return (
            <li key={atribut.id}>
              <label className="prod-otmetka">
                <input
                  type="checkbox"
                  checked={vzet}
                  disabled={!vzet && izbrani.length >= TAVAN_NA_OSITE}
                  onChange={(event) => {
                    setIzbrani((predishni) =>
                      event.target.checked
                        ? [...predishni, atribut.id]
                        : predishni.filter((edin) => edin !== atribut.id),
                    );
                  }}
                />
                {atribut.name}
                <span className="prod-matrica__broy">{atribut.valueCount} стойности</span>
              </label>

              {vzet && (
                <StoynostiNaOs
                  atributId={atribut.id}
                  izbrani={stoynostiPoOs[atribut.id] ?? []}
                  onSmyana={(idta) =>
                    setStoynostiPoOs((predishni) => ({ ...predishni, [atribut.id]: idta }))
                  }
                />
              )}
            </li>
          );
        })}
      </ul>

      <div className="prod-reshetka">
        <label className="forma__pole">
          <span className="forma__etiket">Основа за артикулните номера</span>

          <input
            className="forma__vhod"
            type="text"
            value={osnova}
            maxLength={32}
            placeholder="PSP"
            onChange={(event) => setOsnova(event.target.value)}
          />

          <span className="forma__podskazka">
            „PSP“ дава „PSP-1“, „PSP-2“. Празно значи без номера — публикуването
            ще ги поиска.
          </span>
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Цена за всички, €</span>

          <input
            className="forma__vhod"
            type="number"
            min={0}
            step="0.01"
            value={cena}
            onChange={(event) => setCena(event.target.value)}
          />
        </label>

        <label className="forma__pole">
          <span className="forma__etiket">Наличност за всички</span>

          <input
            className="forma__vhod"
            type="number"
            min={0}
            step="1"
            value={nalichnost}
            onChange={(event) => setNalichnost(event.target.value)}
          />
        </label>
      </div>

      <div className="prod-varianti__dolu">
        <button
          type="button"
          className="forma__but forma__but--glaven"
          disabled={
            generiray.isPending
            || broyRedove === 0
            || broyRedove > TAVAN_NA_MATRICATA
          }
          onClick={() => generiray.mutate()}
        >
          {generiray.isPending ? 'Създаване…' : `Създай ${broyRedove} варианта`}
        </button>

        <button
          type="button"
          className="forma__but forma__but--tih"
          onClick={() => setOtvorena(false)}
        >
          Отказ
        </button>

        {broyRedove > TAVAN_NA_MATRICATA && (
          <span className="forma__greshka">
            {broyRedove} реда са повече от тавана {TAVAN_NA_MATRICATA}. Намали
            стойностите по някоя ос.
          </span>
        )}
      </div>
    </div>
  );
}

interface StoynostiNaOsProps {
  atributId: string;
  izbrani: string[];
  onSmyana: (idta: string[]) => void;
}

function StoynostiNaOs({ atributId, izbrani, onSmyana }: StoynostiNaOsProps) {
  const stoynosti = useQuery({
    queryKey: ['atribut-stoynosti', atributId],
    queryFn: () => vzemiStoynostite(atributId),
  });

  if (stoynosti.isPending) {
    return <p className="taks-forma__sastoyanie">Зарежда стойностите…</p>;
  }

  const redove = (stoynosti.data ?? []).filter((stoynost) => stoynost.isActive);

  if (redove.length === 0) {
    return <p className="prod-prazno">Този атрибут няма активни стойности.</p>;
  }

  return (
    <ul className="prod-matrica__stoynosti">
      {redove.map((stoynost) => (
        <li key={stoynost.id}>
          <label className="prod-otmetka">
            <input
              type="checkbox"
              checked={izbrani.includes(stoynost.id)}
              onChange={(event) =>
                onSmyana(
                  event.target.checked
                    ? [...izbrani, stoynost.id]
                    : izbrani.filter((edna) => edna !== stoynost.id),
                )
              }
            />
            {stoynost.shortLabel ?? stoynost.name}
          </label>
        </li>
      ))}
    </ul>
  );
}
