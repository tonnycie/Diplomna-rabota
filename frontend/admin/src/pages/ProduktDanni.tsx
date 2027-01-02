import { useRef, useState } from 'react';
import { flushSync } from 'react-dom';
import { useQueryClient } from '@tanstack/react-query';
import { opishiOstavashto, ostavashto } from '@shared/ostavashto';

import { opishiGreshka } from '../api/greshki';
import type { ProductDetail, ProductPricing } from '../api/produkti';
import { zadaiVariaciite } from '../api/produkt-sadarzhanie';
import { cenataESmenena } from '../cenaVPole';
import type { CeniVPoleta } from '../cenaVPole';
import { Ikona } from '../components/Ikona';
import { Vapros } from '../components/Vapros';
import { NEPALNA_DATA, VhodSData } from '../components/VhodSData';
import type { VhodSDataProps } from '../components/VhodSData';
import { denZaHora } from '../denZaHora';
import type { DostavkaVPoleta } from '../dostavkaVPole';
import { useSega } from '../hooks/useSega';
import type { InventarVPoleta } from '../inventarVPole';
import { ProduktAtributi } from './ProduktAtributi';
import { ProduktChestoKupuvani } from './ProduktChestoKupuvani';
import { ProduktDostavka } from './ProduktDostavka';
import { ProduktInventar } from './ProduktInventar';
import { ProduktSekciya } from './ProduktSekciya';
import { ProduktSvarzani } from './ProduktSvarzani';
import { ProduktVariacii } from './ProduktVariacii';
import '../components/templates/FormPage.css';
import './ProduktDanni.css';

/** Табовете, които работят. */
export type TabNaDannite =
  | 'osnovni'
  | 'inventar'
  | 'dostavka'
  | 'svarzani'
  | 'atributi'
  | 'variacii'
  | 'chesto-kupuvani';

/** Двете опции на менюто „Вид на продукта“ (Р223). */
type VidNaProdukta = 'obiknoven' | 'varianti';

/**
 * Кое поле в кой таб е. Отказът отваря таба му: поле, което не се вижда, не може да
 * вземе и фокуса. „Свързани продукти“ и „Атрибути“ се записват сами и показват
 * отказа си на място.
 */
export const POLETA_NA_TABA: Record<TabNaDannite, readonly string[]> = {
  osnovni: ['price', 'salePrice', 'saleFrom', 'saleTo'],
  inventar: [
    'sku',
    'gtin',
    'mpn',
    'onShelf',
    'reason',
    'lowStockThreshold',
    'stockStatus',
    'expectedOn',
  ],
  dostavka: ['weightGrams', 'lengthCm', 'widthCm', 'heightCm', 'shippingClassId'],
  svarzani: [],
  atributi: [],
  variacii: [],
  'chesto-kupuvani': [],
};

const TABOVE: { id?: TabNaDannite; label: string; path: string }[] = [
  {
    id: 'osnovni',
    label: 'Основни',
    path:
      'M20 7.5a4.5 4.5 0 0 1-6 4.2l-6.5 6.5a2 2 0 0 1-2.8-2.8L11.2 9a4.5 4.5 0 0 1 5.3-5.8L13.8 6'
      + 'l.6 2.6 2.6.6z',
  },
  { id: 'inventar', label: 'Инвентар', path: 'M4 8l8-4 8 4v8l-8 4-8-4zM4 8l8 4 8-4M12 12v8' },
  {
    id: 'dostavka',
    label: 'Доставка',
    path:
      'M3 6.5h11V16H3zM14 10h3.8l3.2 3v3h-7M8.8 17.2a1.8 1.8 0 1 1-3.6 0 1.8 1.8 0 0 1 3.6 0z'
      + 'M18.8 17.2a1.8 1.8 0 1 1-3.6 0 1.8 1.8 0 0 1 3.6 0z',
  },
  {
    id: 'svarzani',
    label: 'Свързани продукти',
    path:
      'M10 14a4 4 0 0 0 5.7 0l3-3a4 4 0 0 0-5.7-5.7l-1 1'
      + 'M14 10a4 4 0 0 0-5.7 0l-3 3a4 4 0 0 0 5.7 5.7l1-1',
  },
  { id: 'atributi', label: 'Атрибути', path: 'M4 5h16v14H4zM8 9.5h.01M11 9.5h6M8 14.5h.01M11 14.5h6' },
  {
    // Редица кръгчета — слачовете на групата вариации (Р221). Вижда се само
    // при „Продукт с вариации“.
    id: 'variacii',
    label: 'Вариации',
    path:
      'M8.5 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0zM15 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z'
      + 'M21.5 12a3 3 0 1 1-6 0 3 3 0 0 1 6 0z',
  },
  {
    label: 'Разширени',
    path:
      'M4 7h9M17 7h3M4 17h3M11 17h9M17 7a2 2 0 1 1-4 0 2 2 0 0 1 4 0z'
      + 'M11 17a2 2 0 1 1-4 0 2 2 0 0 1 4 0z',
  },
  {
    id: 'chesto-kupuvani',
    label: 'Често купувани',
    path: 'M5 8h14l1 12H4zM9 8V6.5a3 3 0 0 1 6 0V8',
  },
];

type PoletaNaDannite = CeniVPoleta & InventarVPoleta & DostavkaVPoleta;

type PoleSData = 'saleFrom' | 'saleTo' | 'expectedOn';

interface ProduktDanniProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  /** С колко часовникът на сървъра е пред този на машината, в ms. */
  clockOffset: number;
  tab: TabNaDannite;
  onTabChange: (tab: TabNaDannite) => void;
  values: PoletaNaDannite;
  saved: PoletaNaDannite;
  errors: Record<string, string>;
  editable: boolean;
  onChange: (promyana: Partial<PoletaNaDannite>) => void;
  /** Слага или маха грешката на едно поле, без да сменя стойността му. */
  onErrorChange: (pole: PoleSData, greshka: string | null) => void;
}

/**
 * „Данни за продукт“. Работят „Основни“, с една цена за целия продукт (Р204) и периода
 * на промоцията (Р201), „Инвентар“ (Р205–Р210), „Доставка“ (Р214), „Свързани продукти“
 * (Р212) и „Атрибути“ (Р216). Другите два таба са `inert`, докато не проработят (Р194).
 *
 * Панелите стоят в страницата, а неизбраните са скрити: махнат, панелът би загубил
 * наполовина написана дата, която знае само полето.
 */
export function ProduktDanni({
  product,
  tab,
  onTabChange,
  onErrorChange,
  ...poleta
}: ProduktDanniProps) {
  const { values, errors, editable, onChange } = poleta;
  const kesh = useQueryClient();

  // Видът идва от избора на човека в сесията, иначе от записа (Р223).
  const [izbranVid, setIzbranVid] = useState<VidNaProdukta | null>(null);
  const [pitaZaVadene, setPitaZaVadene] = useState(false);
  const [vadene, setVadene] = useState(false);
  const [otkazNaVadene, setOtkazNaVadene] = useState<string | null>(null);

  const vid: VidNaProdukta = izbranVid ?? (product?.hasVariations ? 'varianti' : 'obiknoven');

  // Латч при рендиране: видът, веднъж „с вариации“, не пада сам, когато
  // групата се разпусне от таба — табът не бива да изчезне изпод ръцете.
  if (izbranVid === null && product?.hasVariations) {
    setIzbranVid('varianti');
  }

  function smeniVida(nov: VidNaProdukta) {
    if (nov === vid) {
      return;
    }

    // Връщане към „Обикновен продукт“ при съществуваща група пита първо:
    // то ИЗВАЖДА продукта от групата, а това е запис, не само изглед.
    if (nov === 'obiknoven' && product?.hasVariations) {
      setPitaZaVadene(true);

      return;
    }

    setIzbranVid(nov);
    setOtkazNaVadene(null);

    if (nov === 'obiknoven' && tab === 'variacii') {
      onTabChange('osnovni');
    }
  }

  /** „Да“ на въпроса: напускане със списък само от самия продукт. */
  async function izvadi() {
    if (!product) {
      return;
    }

    setVadene(true);

    try {
      await zadaiVariaciite(product.id, [product.id]);
      setPitaZaVadene(false);
      setIzbranVid('obiknoven');
      setOtkazNaVadene(null);

      if (tab === 'variacii') {
        onTabChange('osnovni');
      }

      // Групата се вижда от табовете и менютата на няколко продукта.
      void kesh.invalidateQueries({ queryKey: ['produkt-variacii'] });
      void kesh.invalidateQueries({ queryKey: ['produkt', product.id] });
    } catch (greshka) {
      setPitaZaVadene(false);
      setOtkazNaVadene(opishiGreshka(greshka, 'Продуктът го няма.'));
    } finally {
      setVadene(false);
    }
  }

  function poleSData(pole: PoleSData): Omit<VhodSDataProps, 'id'> {
    return {
      name: pole,
      value: values[pole],
      error: errors[pole],
      editable,
      onChange: (data) => onChange({ [pole]: data }),
      onLeave: (nepalna) => {
        if (nepalna) {
          onErrorChange(pole, NEPALNA_DATA);
        } else if (errors[pole] === NEPALNA_DATA) {
          onErrorChange(pole, null);
        }
      },
    };
  }

  return (
    <ProduktSekciya
      title="Данни за продукт"
      titleExtra={
        <select
          className="forma__vhod prod-danni__vid"
          aria-label="Вид на продукта"
          value={vid}
          disabled={!editable}
          onChange={(event) => smeniVida(event.target.value as VidNaProdukta)}
        >
          <option value="obiknoven">Обикновен продукт</option>
          <option value="varianti">Продукт с вариации</option>
        </select>
      }
      active
    >
      <div className="prod-danni">
        {otkazNaVadene && (
          <p className="forma__greshka" role="alert">
            {otkazNaVadene}
          </p>
        )}

        <div className="prod-danni__tabove" role="tablist" aria-label="Данни за продукт">
          {TABOVE.filter(({ id }) => id !== 'variacii' || vid === 'varianti')
            .map(({ id, label, path }) => (
            <button
              key={label}
              type="button"
              role="tab"
              id={id && `tab-${id}`}
              aria-selected={id === tab}
              aria-controls={id && `panel-${id}`}
              className={id === tab ? 'prod-danni__tab prod-danni__tab--akt' : 'prod-danni__tab'}
              inert={!id}
              onClick={() => id && onTabChange(id)}
            >
              <Ikona path={path} size={16} />
              {label}
            </button>
          ))}
        </div>

        <div
          className="prod-danni__panel"
          role="tabpanel"
          id="panel-osnovni"
          aria-labelledby="tab-osnovni"
          hidden={tab !== 'osnovni'}
        >
          <Osnovni pricing={product?.pricing ?? null} dateField={poleSData} {...poleta} />
        </div>

        <div
          className="prod-danni__panel prod-danni__panel--pomosht"
          role="tabpanel"
          id="panel-inventar"
          aria-labelledby="tab-inventar"
          hidden={tab !== 'inventar'}
        >
          <ProduktInventar
            product={product}
            values={values}
            saved={poleta.saved}
            errors={errors}
            editable={editable}
            onChange={onChange}
            expectedOnField={poleSData('expectedOn')}
          />
        </div>

        <div
          className="prod-danni__panel prod-danni__panel--pomosht prod-dostavka"
          role="tabpanel"
          id="panel-dostavka"
          aria-labelledby="tab-dostavka"
          hidden={tab !== 'dostavka'}
        >
          <ProduktDostavka
            product={product}
            values={values}
            errors={errors}
            editable={editable}
            onChange={onChange}
          />
        </div>

        <div
          className="prod-danni__panel prod-danni__panel--pomosht"
          role="tabpanel"
          id="panel-svarzani"
          aria-labelledby="tab-svarzani"
          hidden={tab !== 'svarzani'}
        >
          <ProduktSvarzani product={product} active={tab === 'svarzani'} editable={editable} />
        </div>

        <div
          className="prod-danni__panel"
          role="tabpanel"
          id="panel-atributi"
          aria-labelledby="tab-atributi"
          hidden={tab !== 'atributi'}
        >
          <ProduktAtributi product={product} active={tab === 'atributi'} editable={editable} />
        </div>

        {vid === 'varianti' && (
          <div
            className="prod-danni__panel prod-danni__panel--pomosht"
            role="tabpanel"
            id="panel-variacii"
            aria-labelledby="tab-variacii"
            hidden={tab !== 'variacii'}
          >
            <ProduktVariacii product={product} active={tab === 'variacii'} editable={editable} />
          </div>
        )}

        <div
          className="prod-danni__panel prod-danni__panel--pomosht"
          role="tabpanel"
          id="panel-chesto-kupuvani"
          aria-labelledby="tab-chesto-kupuvani"
          hidden={tab !== 'chesto-kupuvani'}
        >
          <ProduktChestoKupuvani
            product={product}
            active={tab === 'chesto-kupuvani'}
            editable={editable}
          />
        </div>
      </div>

      {pitaZaVadene && product && (
        <Vapros
          title="Обикновен продукт"
          text={`Да извадя ли „${product.name}“ от вариациите? Другите продукти в групата остават свързани помежду си.`}
          confirmLabel="Извади"
          busy={vadene}
          onConfirm={() => void izvadi()}
          onClose={() => setPitaZaVadene(false)}
        />
      )}
    </ProduktSekciya>
  );
}

interface OsnovniProps
  extends Omit<ProduktDanniProps, 'product' | 'tab' | 'onTabChange' | 'onErrorChange'> {
  /** Записаното; `null` при нов продукт. */
  pricing: ProductPricing | null;
  dateField: (pole: PoleSData) => Omit<VhodSDataProps, 'id'>;
}

function Osnovni({
  pricing,
  clockOffset,
  values,
  saved,
  errors,
  editable,
  onChange,
  dateField,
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
              <PoleSDatata id="razprodazhba-ot" label="От" ref={ot} {...dateField('saleFrom')} />
              <PoleSDatata id="razprodazhba-do" label="До" {...dateField('saleTo')} />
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

interface PoleSDatataProps extends VhodSDataProps {
  label: string;
}

function PoleSDatata({ label, ...vhod }: PoleSDatataProps) {
  return (
    <div className="prod-danni__data">
      <label htmlFor={vhod.id}>{label}</label>
      <VhodSData {...vhod} />
    </div>
  );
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
