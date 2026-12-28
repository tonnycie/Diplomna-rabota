import { useId, useRef } from 'react';
import { Link } from 'react-router';

import { opishiGreshka } from '../api/greshki';
import { imeNaSastoyanie } from '../api/produkti';
import type { ProductDetail, ProductListItem } from '../api/produkti';
import {
  vzemiSavmestimostta,
  vzemiVrazkite,
  zadaiKonsumativite,
  zadaiVrazkite,
} from '../api/produkt-sadarzhanie';
import type { CompatibleProduct } from '../api/produkt-sadarzhanie';
import { Pomosht } from '../components/Pomosht';
import { TarsachkaZaIzbor } from '../components/TarsachkaNaProdukti';
import { useZapisVednaga } from '../hooks/useZapisVednaga';
import { razmeni } from '../podredba';

// Редът на закачен продукт е този от „Съвместимост“ в старата форма.
import './Produkti.css';
import './ProduktSvarzani.css';

/** Въпросителните (И3), с текстовете на собственика. */
const POMOSHT = {
  upsells:
    'Какво да предложим вместо този продукт: по-добър и обикновено по-скъп модел. Показва се на '
    + 'страницата на продукта.',
  complements:
    'Какво върви заедно с този продукт: мастило, пълнители, калъф. Показва се в количката. '
    + 'Празно значи, че количката предлага съвместимите консумативи.',
  consumables:
    'Кои консумативи и аксесоари пасват на този продукт. Показват се на страницата му, а той '
    + 'излиза при тях като „Подходящо за“.',
};

interface ProduktSvarzaniProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  /** Отворен ли е табът: дотогава списъците не се четат. */
  active: boolean;
  editable: boolean;
}

/** Табът „Свързани продукти“ (Р212, Р44). Записва се веднага, не с „Обновяване“. */
export function ProduktSvarzani({ product, active, editable }: ProduktSvarzaniProps) {
  return product ? (
    <Spisatsite productId={product.id} active={active} editable={editable} />
  ) : (
    <p className="forma__podskazka">Запиши продукта, после закачи свързаните.</p>
  );
}

type Promyana = (redove: CompatibleProduct[]) => CompatibleProduct[];

interface SpisatsiteProps {
  productId: string;
  active: boolean;
  editable: boolean;
}

/** Трите списъка са две заявки: връзките и съвместимостта са в отделни таблици. */
function Spisatsite({ productId, active, editable }: SpisatsiteProps) {
  const vrazki = useZapisVednaga({
    queryKey: ['produkt-vrazki', productId],
    active,
    read: () => vzemiVrazkite(productId),
    write: ({ upsells, complements }) =>
      zadaiVrazkite(productId, idta(upsells), idta(complements)),
  });

  const savmestimost = useZapisVednaga({
    queryKey: ['produkt-savmestimost', productId],
    active,
    read: () => vzemiSavmestimostta(productId),
    write: ({ consumables }) => zadaiKonsumativite(productId, idta(consumables)),
  });

  if (!vrazki.data || !savmestimost.data) {
    const greshka = vrazki.error ?? savmestimost.error;

    return greshka ? (
      <p className="forma__greshka" role="alert">
        {opishiGreshka(greshka, 'Продуктът го няма.')}
      </p>
    ) : (
      <p className="forma__podskazka">Зарежда…</p>
    );
  }

  const { upsells, complements } = vrazki.data;
  const { fitsOn, consumables } = savmestimost.data;

  function smeniVrazka(spisak: 'upsells' | 'complements', promeni: Promyana) {
    void vrazki.zapishi((sega) => {
      const novi = promeni(sega[spisak]);

      return novi === sega[spisak] ? sega : { ...sega, [spisak]: novi };
    });
  }

  return (
    <>
      {editable && (
        <p className="forma__podskazka">
          Промените в този раздел се записват веднага.
          <span role="status">
            {(vrazki.isSaving || savmestimost.isSaving) && ' Записва…'}
          </span>
        </p>
      )}

      <Spisak
        label="От по-висок клас"
        help={POMOSHT.upsells}
        rows={upsells}
        // Другият списък не пречи: двата са различни места (Р212).
        taken={[productId, ...idta(upsells)]}
        problem={vrazki.problem}
        editable={editable}
        onChange={(promeni) => smeniVrazka('upsells', promeni)}
      />

      <Spisak
        label="Допълващи продукти"
        help={POMOSHT.complements}
        rows={complements}
        taken={[productId, ...idta(complements)]}
        problem={vrazki.problem}
        editable={editable}
        onChange={(promeni) => smeniVrazka('complements', promeni)}
      />

      <Otkaz text={vrazki.problem} />

      <hr className="prod-danni__liniya" />

      <Spisak
        label="Съвместими консумативи"
        help={POMOSHT.consumables}
        rows={consumables}
        // Тук посоката носи смисъла (Р44): продукт, на който този пасва, не може да пасва
        // и на него.
        taken={[productId, ...idta(consumables), ...idta(fitsOn)]}
        problem={savmestimost.problem}
        editable={editable}
        onChange={(promeni) => {
          void savmestimost.zapishi((sega) => {
            const novi = promeni(sega.consumables);

            return novi === sega.consumables ? sega : { ...sega, consumables: novi };
          });
        }}
      />

      <Otkaz text={savmestimost.problem} />
    </>
  );
}

/** До списъците, които се записват заедно: другите са записани. */
function Otkaz({ text }: { text: string | null }) {
  return text ? (
    <p className="forma__greshka" role="alert">
      {text}
    </p>
  ) : null;
}

interface SpisakProps {
  label: string;
  help: string;
  rows: CompatibleProduct[];
  taken: string[];
  problem: string | null;
  editable: boolean;
  onChange: (promeni: Promyana) => void;
}

function Spisak({ label, help, rows, taken, problem, editable, onChange }: SpisakProps) {
  const id = useId();
  const pole = useRef<HTMLButtonElement>(null);

  // По ид, не по номер на реда: докато кликът стигне, списъкът може вече да е друг.
  function premesti(koy: string, posoka: -1 | 1) {
    onChange((redove) => {
      const nomer = redove.findIndex((red) => red.id === koy);
      const kam = nomer + posoka;

      return nomer < 0 || kam < 0 || kam >= redove.length ? redove : razmeni(redove, nomer, kam);
    });
  }

  function mahni(koy: string) {
    onChange((redove) => redove.filter((red) => red.id !== koy));

    // Редът изчезва заедно с бутона, на който е фокусът.
    pole.current?.focus();
  }

  return (
    <div className="prod-danni__pole prod-svarz" role="group" aria-labelledby={id}>
      <span className="prod-danni__nadpis" id={id}>
        {label}
      </span>

      {editable ? (
        <div>
          <TarsachkaZaIzbor
            ref={pole}
            listName={label}
            labelledBy={id}
            taken={taken}
            problem={problem}
            onPick={(red) =>
              onChange((redove) =>
                redove.some((edin) => edin.id === red.id)
                  ? redove
                  : [...redove, kamZakachen(red, redove.length)],
              )
            }
          />
        </div>
      ) : (
        rows.length === 0 && (
          <div>
            <p className="prod-svarz__nyama">Няма закачени продукти.</p>
          </div>
        )
      )}

      <Pomosht label={label} text={help} />

      {rows.length > 0 && (
        <ul className="prod-savmestimost__spisak prod-svarz__spisak">
          {rows.map((red, nomer) => (
            <li key={red.id}>
              {red.thumbUrl ? (
                <img
                  className="prod-plochka"
                  src={red.thumbUrl}
                  alt=""
                  width={40}
                  height={40}
                  loading="lazy"
                />
              ) : (
                <span className="prod-plochka prod-plochka--prazna" aria-hidden="true" />
              )}

              <span className="prod-savmestimost__ime">
                <Link to={`/produkti/${red.id}`} className="tabl__vrazka">
                  {red.name}
                </Link>
                <span className="prod-ime__red">
                  {red.brandName ?? '—'} · {imeNaSastoyanie(red.status)}
                </span>
              </span>

              {editable && (
                <span className="prod-svarz__deystviya">
                  <button
                    type="button"
                    className="forma__but"
                    disabled={nomer === 0}
                    aria-label={`Премести ${red.name} нагоре`}
                    onClick={() => premesti(red.id, -1)}
                  >
                    ↑
                  </button>
                  <button
                    type="button"
                    className="forma__but"
                    disabled={nomer === rows.length - 1}
                    aria-label={`Премести ${red.name} надолу`}
                    onClick={() => premesti(red.id, 1)}
                  >
                    ↓
                  </button>
                  <button
                    type="button"
                    className="forma__but forma__but--tih"
                    aria-label={`Махни ${red.name}`}
                    onClick={() => mahni(red.id)}
                  >
                    Махни
                  </button>
                </span>
              )}
            </li>
          ))}
        </ul>
      )}
    </div>
  );
}

function idta(redove: CompatibleProduct[]): string[] {
  return redove.map(({ id }) => id);
}

/** Редът от търсачката, както ще го върне сървърът: показва се, преди той да е отговорил. */
function kamZakachen(red: ProductListItem, sortOrder: number): CompatibleProduct {
  return {
    id: red.id,
    name: red.name,
    slug: red.slug,
    kind: red.kind,
    status: red.status,
    brandName: red.brandName,
    mainImageMediaAssetId: red.mainImageMediaAssetId,
    thumbUrl: red.mainImageMediaAssetId ? `/media/${red.mainImageMediaAssetId}/thumb` : null,
    minPrice: red.minPrice,
    sortOrder,
  };
}
