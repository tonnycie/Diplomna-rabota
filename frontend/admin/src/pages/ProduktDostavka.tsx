import { useId } from 'react';

import type { ProductDetail } from '../api/produkti';
import { Pomosht } from '../components/Pomosht';
import { RAZMERI } from '../dostavkaVPole';
import type { DostavkaVPoleta } from '../dostavkaVPole';
import { PoleSTekst } from './ProduktInventar';
import './ProduktDostavka.css';

/** Въпросителните (И3), с текстовете на собственика. */
const POMOSHT = {
  weightGrams:
    'Теглото на продукта с опаковката, в грамове. Ще влиза в товарителницата и в данните за '
    + 'Google.',
  razmeri:
    'Размерите на опакования продукт в сантиметри: дължина, ширина и височина. Ще влизат в '
    + 'товарителницата и в данните за Google.',
  klas:
    'Класовете за доставка групират сходни продукти, за да получат обща надбавка към цената на '
    + 'доставката. Засега класове няма: всички продукти се доставят по общите цени на методите.',
};

const IMENA_NA_RAZMERITE: Record<(typeof RAZMERI)[number], string> = {
  lengthCm: 'Дължина',
  widthCm: 'Ширина',
  heightCm: 'Височина',
};

interface ProduktDostavkaProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  values: DostavkaVPoleta;
  errors: Record<string, string>;
  editable: boolean;
  onChange: (promyana: Partial<DostavkaVPoleta>) => void;
}

/** Табът „Доставка“ на продукт с един вариант (Р214). */
export function ProduktDostavka({
  product,
  values,
  errors,
  editable,
  onChange,
}: ProduktDostavkaProps) {
  // Кой от няколкото варианта тежи толкова, не е ясно, както и при „Инвентар“ (Р208).
  if (product && !product.shipping) {
    return (
      <p className="forma__podskazka prod-danni__zaklyuchen">
        Този продукт има {product.stockSummary.variantCount} варианта и всеки е със своя опаковка.
        Теглото и размерите са на варианта.
      </p>
    );
  }

  return (
    <>
      <PoleSTekst
        label="Тегло (г)"
        help={POMOSHT.weightGrams}
        numeric
        value={values.weightGrams}
        error={errors['weightGrams']}
        editable={editable}
        onChange={(weightGrams) => onChange({ weightGrams })}
      />

      <Razmeri values={values} errors={errors} editable={editable} onChange={onChange} />

      <hr className="prod-danni__liniya" />

      <KlasNaDostavka editable={editable} />
    </>
  );
}

/** Трите размера са едно нещо за човека: общ етикет, а името на всеки е вътре в него. */
function Razmeri({
  values,
  errors,
  editable,
  onChange,
}: Omit<ProduktDostavkaProps, 'product'>) {
  const id = useId();

  // Правилото е едно за трите, затова и съобщението е едно; кое поле е, казва рамката му.
  const greshka = RAZMERI.map((pole) => errors[pole]).find(Boolean);

  return (
    <div className="prod-danni__pole" role="group" aria-labelledby={id}>
      <span className="prod-danni__nadpis" id={id}>
        Размери (см)
      </span>

      <div>
        <div className="prod-razmeri">
          {RAZMERI.map((pole) => (
            <input
              key={pole}
              className="forma__vhod"
              type="text"
              inputMode="decimal"
              placeholder={IMENA_NA_RAZMERITE[pole]}
              aria-label={IMENA_NA_RAZMERITE[pole]}
              readOnly={!editable}
              value={values[pole]}
              aria-invalid={errors[pole] ? true : undefined}
              aria-describedby={errors[pole] ? `${id}-greshka` : undefined}
              onChange={(event) => onChange({ [pole]: event.target.value })}
            />
          ))}
        </div>

        {greshka && (
          <p className="forma__greshka" id={`${id}-greshka`}>
            {greshka}
          </p>
        )}
      </div>

      <Pomosht label="Размери (см)" text={POMOSHT.razmeri} />
    </div>
  );
}

/**
 * Само за да се вижда, че клас няма (И2): класове не се правят, стойността не се пази и не
 * се праща.
 */
function KlasNaDostavka({ editable }: { editable: boolean }) {
  const id = useId();

  return (
    <div className="prod-danni__pole">
      <label htmlFor={id}>Клас на доставка</label>
      <div>
        {/* `<select>` няма `readOnly`. */}
        <select id={id} className="forma__vhod" disabled={!editable}>
          <option>Няма клас на доставка</option>
        </select>
      </div>
      <Pomosht label="Клас на доставка" text={POMOSHT.klas} />
    </div>
  );
}
