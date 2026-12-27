import { useRef, useState } from 'react';
import type { FocusEvent, Ref } from 'react';
import { flushSync } from 'react-dom';
import { opishiOstavashto, ostavashto } from '@shared/ostavashto';

import type { ProductDetail, ProductPricing } from '../api/produkti';
import { cenataESmenena } from '../cenaVPole';
import type { CeniVPoleta } from '../cenaVPole';
import { Ikona } from '../components/Ikona';
import { useSega } from '../hooks/useSega';
import { ProduktSekciya } from './ProduktSekciya';
import '../components/templates/FormPage.css';
import './ProduktDanni.css';

const IZBRAN_TAB = 'Основни';

const TABOVE = [
  {
    label: IZBRAN_TAB,
    path:
      'M20 7.5a4.5 4.5 0 0 1-6 4.2l-6.5 6.5a2 2 0 0 1-2.8-2.8L11.2 9a4.5 4.5 0 0 1 5.3-5.8L13.8 6'
      + 'l.6 2.6 2.6.6z',
  },
  { label: 'Инвентар', path: 'M4 8l8-4 8 4v8l-8 4-8-4zM4 8l8 4 8-4M12 12v8' },
  {
    label: 'Доставка',
    path:
      'M3 6.5h11V16H3zM14 10h3.8l3.2 3v3h-7M8.8 17.2a1.8 1.8 0 1 1-3.6 0 1.8 1.8 0 0 1 3.6 0z'
      + 'M18.8 17.2a1.8 1.8 0 1 1-3.6 0 1.8 1.8 0 0 1 3.6 0z',
  },
  {
    label: 'Свързани продукти',
    path:
      'M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1'
      + 'M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1',
  },
  { label: 'Атрибути', path: 'M4 5h16v14H4zM8 9.5h.01M11 9.5h6M8 14.5h.01M11 14.5h6' },
  {
    label: 'Разширени',
    path:
      'M4 7h9M17 7h3M4 17h3M11 17h9M17 7a2 2 0 1 1-4 0 2 2 0 0 1 4 0z'
      + 'M11 17a2 2 0 1 1-4 0 2 2 0 0 1 4 0z',
  },
  { label: 'Често купувани', path: 'M5 8h14l1 12H4zM9 8V6.5a3 3 0 0 1 6 0V8' },
];

/** Непълната дата стига до формата като празна: само самото поле знае, че в него има нещо. */
export const NEPALNA_DATA = 'Датата не е пълна.';

type PoleSData = 'saleFrom' | 'saleTo';

interface ProduktDanniProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  /** С колко часовникът на сървъра е пред този на машината, в ms. */
  clockOffset: number;
  values: CeniVPoleta;
  saved: CeniVPoleta;
  errors: Record<string, string>;
  editable: boolean;
  onChange: (promyana: Partial<CeniVPoleta>) => void;
  /** Слага или маха грешката на едно поле, без да сменя стойността му. */
  onErrorChange: (pole: PoleSData, greshka: string | null) => void;
}

/**
 * „Данни за продукт“. Работи само „Основни“: една цена за целия продукт (Р204) и
 * периодът на промоцията (Р201). Другите шест таба са `inert`, докато не проработят
 * (Р194).
 */
export function ProduktDanni({ product, ...poleta }: ProduktDanniProps) {
  return (
    <ProduktSekciya
      title="Данни за продукт"
      titleExtra={
        <select className="forma__vhod prod-danni__vid" aria-label="Вид на продукта">
          <option>Обикновен продукт</option>
        </select>
      }
      active
    >
      <div className="prod-danni">
        <div className="prod-danni__tabove">
          {TABOVE.map(({ label, path }) => (
            <button
              key={label}
              type="button"
              className={
                label === IZBRAN_TAB ? 'prod-danni__tab prod-danni__tab--akt' : 'prod-danni__tab'
              }
              inert={label !== IZBRAN_TAB}
            >
              <Ikona path={path} size={16} />
              {label}
            </button>
          ))}
        </div>

        <div className="prod-danni__panel">
          <Osnovni pricing={product?.pricing ?? null} {...poleta} />
        </div>
      </div>
    </ProduktSekciya>
  );
}

interface OsnovniProps extends Omit<ProduktDanniProps, 'product'> {
  /** Записаното; `null` при нов продукт. */
  pricing: ProductPricing | null;
}

function Osnovni({
  pricing,
  clockOffset,
  values,
  saved,
  errors,
  editable,
  onChange,
  onErrorChange,
}: OsnovniProps) {
  // Записаният период се вижда веднага: иначе човек сменя цената, без да знае, че е
  // само до някоя дата.
  const [otvoreni, setOtvoreni] = useState(saved.saleFrom !== '' || saved.saleTo !== '');
  const ot = useRef<HTMLInputElement>(null);
  const planirane = useRef<HTMLButtonElement>(null);

  // Отказ от сървъра може да е за дата, която в момента не се вижда.
  if (!otvoreni && (errors['saleFrom'] || errors['saleTo'])) {
    setOtvoreni(true);
  }

  // Фокусът се мести в същия миг, с `flushSync`: бърз клавиш след клика инак попада
  // другаде.
  function planiray() {
    flushSync(() => setOtvoreni(true));
    ot.current?.focus();
  }

  function otkazhi() {
    flushSync(() => {
      setOtvoreni(false);

      // Сменените полета губят и грешките си, и тази за непълна дата.
      onChange({ saleFrom: saved.saleFrom, saleTo: saved.saleTo });
    });
    planirane.current?.focus();
  }

  const smenena = cenataESmenena(saved, values);

  // Редът чете записаното, затова мълчи, докато на екрана стои друго.
  const sastoyanie = pricing && !smenena && (
    <Sastoyanie pricing={pricing} clockOffset={clockOffset} />
  );

  function poleSData(pole: PoleSData) {
    return {
      name: pole,
      value: values[pole],
      error: errors[pole],
      editable,
      onChange: (data: string) => onChange({ [pole]: data }),
      onLeave: (nepalna: boolean) => {
        if (nepalna) {
          onErrorChange(pole, NEPALNA_DATA);
        } else if (errors[pole] === NEPALNA_DATA) {
          onErrorChange(pole, null);
        }
      },
    };
  }

  return (
    <>
      <div className="prod-danni__pole">
        <label htmlFor="redovna-cena">Редовна цена (€)</label>
        <div>
          <PoleSCena
            id="redovna-cena"
            value={values.price}
            error={errors['price']}
            editable={editable}
            onChange={(price) => onChange({ price })}
          />
        </div>
      </div>

      <div className="prod-danni__pole">
        <label htmlFor="promocionalna-cena">Промоционална цена (€)</label>
        <div>
          <PoleSCena
            id="promocionalna-cena"
            value={values.salePrice}
            error={errors['salePrice']}
            editable={editable}
            onChange={(salePrice) => onChange({ salePrice })}
          />

          {!otvoreni && (
            <div>
              {editable && (
                <button
                  ref={planirane}
                  type="button"
                  className="prod-strana__vrazka"
                  onClick={planiray}
                >
                  Планиране
                </button>
              )}
              {sastoyanie}
            </div>
          )}
        </div>
      </div>

      {otvoreni && (
        <div className="prod-danni__pole" role="group" aria-labelledby="data-za-razprodazhba">
          <span className="prod-danni__nadpis" id="data-za-razprodazhba">
            Дата за разпродажба
          </span>
          <div>
            <div className="prod-danni__dati">
              <PoleSDatata id="razprodazhba-ot" label="От" ref={ot} {...poleSData('saleFrom')} />
              <PoleSDatata id="razprodazhba-do" label="До" {...poleSData('saleTo')} />
            </div>

            {editable && (
              <button
                type="button"
                className="prod-strana__vrazka"
                // Иначе натискането изважда фокуса от непълна дата, съобщението ѝ
                // избутва бутона изпод мишката и кликът се губи.
                onMouseDown={(event) => event.preventDefault()}
                onClick={otkazhi}
              >
                Отказ
              </button>
            )}
            {sastoyanie}
            <p className="forma__podskazka">
              Празно „От“ значи от момента на записа. Денят „До“ е включително.
            </p>
          </div>
        </div>
      )}

      {/* Само когато записът ще изравни различни цени (Р204): другаде няма какво да се
          каже. Най-долу, за да не мести полетата, докато човек пише. */}
      {pricing?.priceVaries && smenena && (
        <p className="forma__podskazka">
          Вариантите на този продукт сега са с различни цени. „Обновяване“ ще сложи тази на
          всички.
        </p>
      )}
    </>
  );
}

interface PoleProps {
  id: string;
  value: string;
  error: string | undefined;
  editable: boolean;
  onChange: (stoynost: string) => void;
}

function PoleSCena({ id, value, error, editable, onChange }: PoleProps) {
  return (
    <>
      <input
        id={id}
        className="forma__vhod"
        type="text"
        inputMode="decimal"
        readOnly={!editable}
        value={value}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${id}-greshka` : undefined}
        onChange={(event) => onChange(event.target.value)}
      />
      {error && (
        <p className="forma__greshka" id={`${id}-greshka`}>
          {error}
        </p>
      )}
    </>
  );
}

interface PoleSDatataProps extends PoleProps {
  label: string;
  name: PoleSData;
  ref?: Ref<HTMLInputElement>;
  /** При излизане: останала ли е датата непълна. */
  onLeave: (nepalna: boolean) => void;
}

function PoleSDatata({
  id,
  label,
  name,
  value,
  error,
  editable,
  ref,
  onChange,
  onLeave,
}: PoleSDatataProps) {
  return (
    <div className="prod-danni__data">
      <label htmlFor={id}>{label}</label>
      <input
        ref={ref}
        id={id}
        name={name}
        className="forma__vhod"
        type="date"
        min="2020-01-01"
        // Без таван Chrome приема година с пет цифри, а такава дата сървърът не може
        // да прочете.
        max="2100-12-31"
        readOnly={!editable}
        value={value}
        aria-invalid={error ? true : undefined}
        aria-describedby={error ? `${id}-greshka` : undefined}
        onChange={(event) => onChange(event.target.value)}
        onBlur={(event: FocusEvent<HTMLInputElement>) =>
          onLeave(event.target.validity.badInput)
        }
      />
      {error && (
        <p className="forma__greshka" id={`${id}-greshka`}>
          {error}
        </p>
      )}
    </div>
  );
}

/** „2026-12-31“ → „31.12.2026 г.“. Без `Date`: той е полунощ по UTC и на запад от нас сменя деня. */
function denZaHora(data: string | null): string {
  return data ? `${data.split('-').reverse().join('.')} г.` : '';
}

/**
 * Какво става с промоцията сега. Отделен компонент, защото се прерисува всяка секунда:
 * страницата и двата редактора не бива. Без `aria-live`, за да не го чете екранният
 * четец всяка секунда.
 */
function Sastoyanie({ pricing, clockOffset }: { pricing: ProductPricing; clockOffset: number }) {
  const sega = useSega(clockOffset);
  const { salePrice, saleFrom, saleTo, saleStartsAt, saleEndsAt } = pricing;

  if (salePrice === null) {
    return null;
  }

  if (saleStartsAt && sega < new Date(saleStartsAt).getTime()) {
    return <p className="prod-danni__sastoyanie">Започва на {denZaHora(saleFrom)}</p>;
  }

  const ostava = saleEndsAt ? ostavashto(saleEndsAt, sega) : null;

  if (saleEndsAt && !ostava) {
    return <p className="prod-danni__sastoyanie">Свърши на {denZaHora(saleTo)}</p>;
  }

  return (
    <p className="prod-danni__sastoyanie prod-danni__sastoyanie--vazhi">
      {ostava
        ? `Важи до ${denZaHora(saleTo)} ${opishiOstavashto(ostava)}`
        : 'Важи, без крайна дата.'}
    </p>
  );
}
