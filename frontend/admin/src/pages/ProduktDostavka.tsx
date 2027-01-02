import { useId } from 'react';
import { Link } from 'react-router';
import { useQuery } from '@tanstack/react-query';

import { POLICIES, useAuth } from '../auth/AuthProvider';
import { vzemiKlasove } from '../api/magazin';
import type { ProductDetail } from '../api/produkti';
import { Pomosht } from '../components/Pomosht';
import { etiketNaKlasa, RAZMERI } from '../dostavkaVPole';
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
    'Класът за доставка добавя надбавка към цената на доставката, например „Чупливо“ с '
    + '+1,50 €. Поръчката плаща една надбавка — най-високата сред продуктите в нея, колкото и '
    + 'продукти от класа да има. При безплатна доставка надбавка няма.',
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
        Теглото, размерите и класът за доставка са на варианта.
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

      <KlasNaDostavka
        value={values.shippingClassId}
        error={errors['shippingClassId']}
        editable={editable}
        onChange={(shippingClassId) => onChange({ shippingClassId })}
      />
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
 * Класът за доставка (Р318). Преди беше `<select>` с един зашит ред и без `onChange`:
 * изборът изглеждаше приет, а не се пазеше и не включваше „Обновяване“.
 *
 * Списъкът се чете отделно (и от редактора, политика `Staff`). Докато го няма или ако не
 * се зареди, менюто е неактивно, но записаният клас стои в него и не се губи.
 */
function KlasNaDostavka({
  value,
  error,
  editable,
  onChange,
}: {
  value: string;
  error?: string;
  editable: boolean;
  onChange: (shippingClassId: string) => void;
}) {
  const id = useId();
  const { hasPolicy } = useAuth();
  const klasove = useQuery({ queryKey: ['klasove-dostavka'], queryFn: vzemiKlasove });

  const spisak = klasove.data ?? [];
  const nyamaSpisak = klasove.data === undefined;

  // Записаният клас, който списъкът (още) не носи, остава избран: иначе само
  // отварянето на таба би го сменило на „Няма клас“.
  const neizvesten = value !== '' && !spisak.some((klas) => klas.id === value);
  const pod = error ?? (klasove.isError ? 'Класовете не се заредиха.' : undefined);

  return (
    <div className="prod-danni__pole">
      <label htmlFor={id}>Клас на доставка</label>
      <div>
        {/* `<select>` няма `readOnly`. */}
        <select
          id={id}
          className="forma__vhod"
          disabled={!editable || nyamaSpisak}
          value={value}
          aria-invalid={error ? true : undefined}
          aria-describedby={pod ? `${id}-pod` : undefined}
          onChange={(event) => onChange(event.target.value)}
        >
          <option value="">Няма клас на доставка</option>
          {neizvesten && (
            <option value={value}>{klasove.isPending ? 'Зарежда се…' : 'Записаният клас'}</option>
          )}
          {spisak.map((klas) => (
            <option key={klas.id} value={klas.id}>
              {etiketNaKlasa(klas)}
            </option>
          ))}
        </select>

        {pod && (
          <p className={error ? 'forma__greshka' : 'forma__podskazka'} id={`${id}-pod`}>
            {pod}{' '}
            {klasove.isError && (
              <button type="button" className="prod-dostavka__pak" onClick={() => void klasove.refetch()}>
                Опитай пак
              </button>
            )}
          </p>
        )}

        {hasPolicy(POLICIES.admin) && (
          <p className="forma__podskazka">
            <Link to="/nastroyki/dostavka#klasove">Управление на класовете</Link>
          </p>
        )}
      </div>
      <Pomosht label="Клас на доставка" text={POMOSHT.klas} />
    </div>
  );
}
