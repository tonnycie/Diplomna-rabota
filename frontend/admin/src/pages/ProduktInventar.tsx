import { useId, useRef, useState } from 'react';
import type { ReactNode, Ref } from 'react';
import { flushSync } from 'react-dom';
import { Link } from 'react-router';
import { useMutation, useQuery, useQueryClient } from '@tanstack/react-query';
import { evro } from '@shared/pari';

import { kamDvizheniyata, kamSklada } from '../adresNaSklada';
import { POLICIES, useAuth } from '../auth/AuthProvider';
import { opishiGreshka } from '../api/greshki';
import { kogaTochno } from '../api/porachki';
import type { ProductDetail, ProductInventory } from '../api/produkti';
import {
  IMENA_NA_DVIZHENIYA,
  PODSKAZKA_BEZ_DDS,
  TEKST_DOSTAVNA_CENA,
  dostavnaCenaOtPole,
  sasZnak,
  vzemiDostavnaCena,
  vzemiDvizheniya,
  zapishiDostavnaCena,
} from '../api/sklad';
import type { StockMovementRow } from '../api/sklad';
import { PoluchenaStoka } from '../components/PoluchenaStoka';
import { Pomosht } from '../components/Pomosht';
import { VhodSData } from '../components/VhodSData';
import type { VhodSDataProps } from '../components/VhodSData';
import {
  IZCHERPAN,
  V_NALICHNOST,
  kolichestvotoESmeneno,
  smeniSledeneto,
} from '../inventarVPole';
import type { InventarVPoleta } from '../inventarVPole';
import './ProduktInventar.css';

/** Въпросителните (И4), с текстовете на собственика. */
const POMOSHT = {
  sku:
    'Кодът на продукта е уникален идентификатор за всеки отделен продукт или услуга, по който '
    + 'се осъществява пазаруването.',
  gtin:
    'Въведи баркод или друг идентификатор, който е уникален за този продукт. Той помага '
    + 'продуктът да се предлага и в други канали и онлайн пазари.',
  mpn:
    'Номерът, с който производителят нарича точно този модел (MPN). Помага на Google да познае '
    + 'продукта, особено когато няма баркод.',
  lowStockThreshold:
    'При толкова или по-малко бройки идва писмо, а в магазина пише „Последни бройки“. Празно '
    + 'значи без предупреждение.',
};

/** Колко движения стоят в таба; останалите са в „Склад“. */
const POSLEDNI = 5;

interface ProduktInventarProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  values: InventarVPoleta;
  saved: InventarVPoleta;
  errors: Record<string, string>;
  /** Администратор и управител. „Склад“ е под същите две роли, затова и той се решава тук. */
  editable: boolean;
  onChange: (promyana: Partial<InventarVPoleta>) => void;
  /** Полето „Очаква се на“, без `id`: проверката за непълна дата е обща с „Основни“. */
  expectedOnField: Omit<VhodSDataProps, 'id'>;
}

/** Табът „Инвентар“ на продукт с един вариант (Р205–Р210). */
export function ProduktInventar(props: ProduktInventarProps) {
  const { product, editable } = props;

  // Кой от няколкото варианта би бил „количеството“, не е ясно (Р208).
  if (product && !product.inventory) {
    return (
      <>
        <p className="forma__podskazka prod-danni__zaklyuchen">
          Този продукт има {product.stockSummary.variantCount} варианта и всеки е със свой код и
          своя наличност. Бройките им се сменят от „Склад“.
        </p>
        {editable && (
          <Link className="prod-strana__link" to={kamSklada(product.name)}>
            Към „Склад“
          </Link>
        )}
      </>
    );
  }

  return <Poleta {...props} inventory={product?.inventory ?? null} />;
}

interface PoletaProps extends ProduktInventarProps {
  /** Записаното; `null` при нов продукт. */
  inventory: ProductInventory | null;
}

function Poleta({
  product,
  inventory,
  values,
  saved,
  errors,
  editable,
  onChange,
  expectedOnField,
}: PoletaProps) {
  const kolichestvo = useRef<HTMLInputElement>(null);
  const [poluchavane, setPoluchavane] = useState(false);
  const { hasPolicy } = useAuth();
  const opashka = useQueryClient();

  /** Фокусът отива в празното количество в същия миг: следващото, което се иска, е то. */
  function sledi(trackStock: boolean) {
    flushSync(() => onChange(smeniSledeneto(saved, trackStock)));

    if (trackStock && !saved.trackStock) {
      kolichestvo.current?.focus();
    }
  }

  function pole(ime: 'sku' | 'gtin' | 'mpn' | 'reason' | 'lowStockThreshold') {
    return {
      value: values[ime],
      error: errors[ime],
      editable,
      onChange: (stoynost: string) => onChange({ [ime]: stoynost }),
    };
  }

  const smeneno = kolichestvotoESmeneno(saved, values);

  // При нов продукт няма записано число, което да се обяснява.
  const iskaPrichina = inventory !== null && saved.trackStock && smeneno;

  return (
    <>
      <PoleSTekst label="Код" help={POMOSHT.sku} {...pole('sku')} />
      <PoleSTekst
        label="GTIN, UPC, EAN или ISBN"
        help={POMOSHT.gtin}
        numeric
        {...pole('gtin')}
      />
      <PoleSTekst label="Номер от производителя" help={POMOSHT.mpn} {...pole('mpn')} />

      <hr className="prod-danni__liniya" />

      <div className="prod-danni__pole">
        <span className="prod-danni__nadpis">Управление на наличността</span>
        <div>
          <label className="prod-strana__otmetka prod-danni__otmetka">
            <input
              type="checkbox"
              checked={values.trackStock}
              disabled={!editable}
              onChange={(event) => sledi(event.target.checked)}
            />
            Следи количеството на този продукт
          </label>
        </div>
      </div>

      {values.trackStock ? (
        <>
          <PoleSTekst
            label="Количество"
            ref={kolichestvo}
            numeric
            value={values.onShelf}
            error={errors['onShelf']}
            editable={editable}
            hint={podKolichestvoto(inventory, saved, smeneno)}
            // Върнатото количество изчиства и причината: иначе поле, което вече не се
            // вижда, държи страницата „променена“.
            onChange={(onShelf) =>
              onChange(onShelf === saved.onShelf ? { onShelf, reason: '' } : { onShelf })
            }
          >
            {/* Доставката е върху записаното следене: докато то не е включено, сървърът я
                отказва. */}
            {editable && inventory && saved.trackStock && (
              <>
                <button
                  type="button"
                  className="prod-strana__vrazka"
                  disabled={smeneno}
                  onClick={() => setPoluchavane(true)}
                >
                  Получена стока
                </button>
                {smeneno && (
                  <p className="forma__podskazka">Първо запиши или върни количеството.</p>
                )}
              </>
            )}
          </PoleSTekst>

          {iskaPrichina && (
            <PoleSTekst label="Причина" hint="Остава в книгата завинаги." {...pole('reason')} />
          )}

          <PoleSTekst
            label="Праг за ниска наличност"
            help={POMOSHT.lowStockThreshold}
            numeric
            {...pole('lowStockThreshold')}
          />
        </>
      ) : (
        <PoleSStatus
          value={values.stockStatus}
          error={errors['stockStatus']}
          editable={editable}
          onChange={(stockStatus) => onChange({ stockStatus })}
        />
      )}

      <div className="prod-danni__pole">
        <label htmlFor="ochakva-se-na">Очаква се на</label>
        <div>
          <VhodSData id="ochakva-se-na" {...expectedOnField} />
          <p className="forma__podskazka">
            Засега се вижда само в панела. „Получена стока“ я изчиства.
          </p>
        </div>
      </div>

      {/* Доставната цена — само с политика `Orders` (Р330), записва се веднага (Р327)
          през склада, затова не иска и правото да се редактира продуктът. */}
      {product && inventory && hasPolicy(POLICIES.orders) && (
        <DostavnaCena variantId={inventory.variantId} />
      )}

      {editable && product && inventory && (
        <>
          <hr className="prod-danni__liniya" />
          <PosledniDvizheniya product={product} inventory={inventory} />
        </>
      )}

      {poluchavane && product && inventory && (
        <PoluchenaStoka
          productId={product.id}
          variantId={inventory.variantId}
          title={product.name}
          onShelf={inventory.onShelf ?? 0}
          onClose={() => {
            setPoluchavane(false);

            // Получената стока с цена сменя средната доставна цена (Р327).
            void opashka.invalidateQueries({ queryKey: ['dostavna-cena', inventory.variantId] });
          }}
        />
      )}
    </>
  );
}

/**
 * „Доставна цена“: „42,00 € за брой, без ДДС“ и „Промени“. Записва се веднага, без
 * „Обновяване“ — като „Получена стока“: цената е на склада, не на формата.
 */
function DostavnaCena({ variantId }: { variantId: string }) {
  const opashka = useQueryClient();
  const klyuch = ['dostavna-cena', variantId];
  const cena = useQuery({ queryKey: klyuch, queryFn: () => vzemiDostavnaCena(variantId) });
  const [promyana, setPromyana] = useState<string | null>(null);
  const [greshka, setGreshka] = useState<string | null>(null);

  const zapisana = cena.data?.costPrice ?? null;

  // Полето показва две цифри със запетая, а средната от доставките е с четири:
  // Enter без промяна затваря, без да презапише 10,0057 с 10,01.
  const nachalna = zapisana === null ? '' : zapisana.toFixed(2).replace('.', ',');

  const zapis = useMutation({
    mutationFn: (nova: number | null) => zapishiDostavnaCena(variantId, nova),
    onSuccess: (sled) => {
      opashka.setQueryData(klyuch, sled);
      void opashka.invalidateQueries({ queryKey: ['sklad'] });
      setPromyana(null);
      setGreshka(null);
    },
    onError: (problem) => setGreshka(opishiGreshka(problem)),
  });

  function zapazi() {
    if ((promyana ?? '').trim() === nachalna) {
      setPromyana(null);
      setGreshka(null);
      return;
    }

    const nova = dostavnaCenaOtPole(promyana ?? '');

    if (nova === undefined) {
      setGreshka(TEKST_DOSTAVNA_CENA);
      return;
    }

    zapis.mutate(nova);
  }

  return (
    <div className="prod-danni__pole">
      <span className="prod-danni__nadpis" id={`dc-${variantId}`}>Доставна цена</span>
      <div>
        {promyana === null ? (
          <p className="prod-dostavna">
            {cena.isPending
              ? 'Зарежда се…'
              : cena.isError
                ? 'Доставната цена не се зареди.'
                : zapisana === null
                  ? 'Няма доставна цена — продажбите не влизат в „Печалба“.'
                  : `${evro(zapisana)} за брой, без ДДС`}{' '}
            <button
              type="button"
              className="prod-strana__vrazka"
              disabled={cena.isPending}
              onClick={() => setPromyana(nachalna)}
            >
              Промени
            </button>
          </p>
        ) : (
          <div className="prod-dostavna__red">
            <input
              className="forma__vhod"
              type="text"
              inputMode="decimal"
              autoFocus
              aria-labelledby={`dc-${variantId}`}
              aria-invalid={greshka ? true : undefined}
              value={promyana}
              onChange={(event) => setPromyana(event.target.value)}
              onKeyDown={(event) => {
                if (event.key === 'Enter') {
                  event.preventDefault();
                  zapazi();
                } else if (event.key === 'Escape') {
                  event.preventDefault();
                  setPromyana(null);
                  setGreshka(null);
                }
              }}
            />
            <button type="button" className="prod-strana__vrazka" disabled={zapis.isPending} onClick={zapazi}>
              {zapis.isPending ? 'Записва…' : 'Запази'}
            </button>
            <button type="button" className="prod-strana__vrazka" onClick={() => {
              setPromyana(null);
              setGreshka(null);
            }}>
              Откажи
            </button>
          </div>
        )}
        {greshka ? <p className="forma__greshka" role="alert">{greshka}</p> : <p className="forma__podskazka">{PODSKAZKA_BEZ_DDS}</p>}
      </div>
    </div>
  );
}

/** Какво пише под количеството: записаното и колко от него е обещано. */
function podKolichestvoto(
  inventory: ProductInventory | null,
  saved: InventarVPoleta,
  smeneno: boolean,
): string | null {
  if (!inventory) {
    return null;
  }

  if (!saved.trackStock) {
    return 'Преброй бройките на рафта и въведи числото.';
  }

  const zapazeni = inventory.reserved ?? 0;
  const { onShelf, forSale } = inventory;

  if (smeneno) {
    return zapazeni > 0
      ? `Записаното е ${onShelf}, от тях ${zapazeni} ${saSaZapazeni(zapazeni)} в поръчки.`
      : `Записаното е ${onShelf}.`;
  }

  return zapazeni > 0
    ? `Толкова са на рафта. ${zapazeni} ${saSaZapazeni(zapazeni)} в поръчки, за продажба `
      + `${forSale === 1 ? 'остава' : 'остават'} ${forSale}.`
    : null;
}

function saSaZapazeni(broy: number): string {
  return broy === 1 ? 'е запазена' : 'са запазени';
}

interface PoleSTekstProps {
  label: string;
  value: string;
  error: string | undefined;
  editable: boolean;
  onChange: (stoynost: string) => void;
  help?: string;
  hint?: string | null;
  /** Цифрова клавиатура на телефон. Полето остава текстово: „1 200“ е законно. */
  numeric?: boolean;
  ref?: Ref<HTMLInputElement>;
  children?: ReactNode;
}

export function PoleSTekst({
  label,
  value,
  error,
  editable,
  onChange,
  help,
  hint,
  numeric = false,
  ref,
  children,
}: PoleSTekstProps) {
  const id = useId();
  const pod = error ?? hint;

  return (
    <div className="prod-danni__pole">
      <label htmlFor={id}>{label}</label>
      <div>
        <input
          ref={ref}
          id={id}
          className="forma__vhod"
          type="text"
          inputMode={numeric ? 'numeric' : undefined}
          readOnly={!editable}
          value={value}
          aria-invalid={error ? true : undefined}
          aria-describedby={pod ? `${id}-pod` : undefined}
          onChange={(event) => onChange(event.target.value)}
        />
        {pod && (
          <p className={error ? 'forma__greshka' : 'forma__podskazka'} id={`${id}-pod`}>
            {pod}
          </p>
        )}
        {children}
      </div>
      {help && <Pomosht label={label} text={help} />}
    </div>
  );
}

interface PoleSStatusProps {
  value: string;
  error: string | undefined;
  editable: boolean;
  onChange: (status: string) => void;
}

/** „Статус на наличност“ (И3): без въпросителна, по решение на собственика (И4). */
function PoleSStatus({ value, error, editable, onChange }: PoleSStatusProps) {
  const id = useId();

  return (
    <div className="prod-danni__pole">
      <label htmlFor={id}>Статус на наличност</label>
      <div>
        <select
          id={id}
          className="forma__vhod"
          // `<select>` няма `readOnly`.
          disabled={!editable}
          value={value}
          aria-invalid={error ? true : undefined}
          aria-describedby={`${id}-pod`}
          onChange={(event) => onChange(event.target.value)}
        >
          <option value={V_NALICHNOST}>В наличност</option>
          <option value={IZCHERPAN}>Изчерпан</option>
        </select>
        <p className={error ? 'forma__greshka' : 'forma__podskazka'} id={`${id}-pod`}>
          {error
            ?? 'Бройките не се следят. „В наличност“ се продава без ограничение, до 99 броя в '
              + 'поръчка.'}
        </p>
      </div>
    </div>
  );
}

/** Най-новите пет реда от книгата (И9). Целият списък е в „Склад“. */
function PosledniDvizheniya({
  product,
  inventory,
}: {
  product: ProductDetail;
  inventory: ProductInventory;
}) {
  const { data, isPending, error } = useQuery({
    queryKey: ['dvizheniya', inventory.variantId],
    queryFn: () => vzemiDvizheniya(inventory.variantId),
  });

  return (
    <div className="prod-dvizh">
      <p className="prod-dvizh__zaglavie">Последни движения</p>

      {isPending && <p className="forma__podskazka">Зарежда…</p>}

      {!data && error && (
        <p className="forma__greshka" role="alert">
          {opishiGreshka(error)}
        </p>
      )}

      {data?.length === 0 && <p className="forma__podskazka">Още няма движения.</p>}

      {data && data.length > 0 && (
        <table className="prod-dvizh__tablica">
          <thead>
            <tr>
              <th>Какво</th>
              <th className="prod-dvizh__chislo">Промяна</th>
              <th className="prod-dvizh__chislo">За продажба</th>
            </tr>
          </thead>
          <tbody>
            {data.slice(0, POSLEDNI).map((dvizhenie) => (
              <tr key={dvizhenie.id}>
                <td>
                  {sGlavna(IMENA_NA_DVIZHENIYA[dvizhenie.kind] ?? dvizhenie.kind)}
                  <span className="prod-dvizh__drebno">{podrobno(dvizhenie)}</span>
                </td>
                <td className="prod-dvizh__chislo">{sasZnak(dvizhenie.quantity)}</td>
                <td className="prod-dvizh__chislo">{dvizhenie.stockAfter}</td>
              </tr>
            ))}
          </tbody>
        </table>
      )}

      <Link
        className="prod-strana__link"
        to={kamDvizheniyata(inventory.sku ?? product.name, inventory.variantId)}
      >
        Всички движения
      </Link>
    </div>
  );
}

function sGlavna(tekst: string): string {
  return tekst.charAt(0).toUpperCase() + tekst.slice(1);
}

function podrobno({
  createdAt,
  orderNumber,
  supplierName,
  unitCost,
  reason,
  userEmail,
}: StockMovementRow): string {
  return [
    kogaTochno(createdAt),
    orderNumber,
    supplierName,
    unitCost === null ? null : `${evro(unitCost)} за брой`,
    reason,
    userEmail,
  ]
    .filter(Boolean)
    .join(' · ');
}
