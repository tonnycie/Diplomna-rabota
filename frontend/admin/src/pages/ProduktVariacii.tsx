import { useId, useRef } from 'react';
import { Link } from 'react-router';
import { useQueryClient } from '@tanstack/react-query';

import { opishiGreshka } from '../api/greshki';
import { imeNaSastoyanie } from '../api/produkti';
import type { ProductDetail, ProductListItem } from '../api/produkti';
import { vzemiVariaciite, zadaiVariaciite } from '../api/produkt-sadarzhanie';
import type { CompatibleProduct } from '../api/produkt-sadarzhanie';
import { Pomosht } from '../components/Pomosht';
import { TarsachkaZaIzbor } from '../components/TarsachkaNaProdukti';
import { useZapisVednaga } from '../hooks/useZapisVednaga';
import { razmeni } from '../podredba';

// Редът на закачен продукт е същият като в „Свързани продукти“.
import './Produkti.css';
import './ProduktSvarzani.css';

/** Въпросителната, с текста на собственика. */
const POMOSHT =
  'Разновидностите на същия модел — всяка е отделен продукт със своя страница и свое SEO. '
  + 'Продуктите в групата се показват взаимно като кръгчета на страниците си и водят една към '
  + 'друга. Редът тук важи за всички.';

interface ProduktVariaciiProps {
  /** Прочетеният продукт; `null` при нов. */
  product: ProductDetail | null;
  /** Отворен ли е табът: дотогава списъкът не се чете. */
  active: boolean;
  editable: boolean;
}

/**
 * Табът „Вариации“ (Р221–Р223): групата от самостоятелни продукти, със
 * самия продукт в списъка и общия ред. Записва се веднага, без „Обновяване“.
 */
export function ProduktVariacii({ product, active, editable }: ProduktVariaciiProps) {
  return product ? (
    <Grupata productId={product.id} active={active} editable={editable} />
  ) : (
    <p className="forma__podskazka">Запиши продукта, после закачи вариациите.</p>
  );
}

interface GrupataProps {
  productId: string;
  active: boolean;
  editable: boolean;
}

function Grupata({ productId, active, editable }: GrupataProps) {
  const kesh = useQueryClient();
  const id = useId();
  const pole = useRef<HTMLButtonElement>(null);

  const spisak = useZapisVednaga({
    queryKey: ['produkt-variacii', productId],
    active,
    read: () => vzemiVariaciite(productId),
    write: async (novo) => {
      const otgovor = await zadaiVariaciite(
        productId,
        novo.members.map((red) => red.id),
      );

      // Групата се вижда от табовете и страниците на НЯКОЛКО продукта:
      // по префикс за чуждите табове, точково за менюто „Вид на продукта“
      // на този (`hasVariations`).
      void kesh.invalidateQueries({ queryKey: ['produkt-variacii'] });
      void kesh.invalidateQueries({ queryKey: ['produkt', productId] });

      return otgovor;
    },
  });

  if (!spisak.data) {
    return spisak.error ? (
      <p className="forma__greshka" role="alert">
        {opishiGreshka(spisak.error, 'Продуктът го няма.')}
      </p>
    ) : (
      <p className="forma__podskazka">Зарежда…</p>
    );
  }

  const chlenove = spisak.data.members;

  // По ид, не по номер на реда: докато кликът стигне, списъкът може вече да
  // е друг. Мести се и самият продукт — редът е общ за групата.
  function premesti(koy: string, posoka: -1 | 1) {
    void spisak.zapishi((sega) => {
      const nomer = sega.members.findIndex((red) => red.id === koy);
      const kam = nomer + posoka;

      return nomer < 0 || kam < 0 || kam >= sega.members.length
        ? sega
        : { members: razmeni(sega.members, nomer, kam) };
    });
  }

  /** „Махни“ е за другите; последният друг разпуска групата на сървъра. */
  function mahni(koy: string) {
    void spisak.zapishi((sega) => ({
      members: sega.members.filter((red) => red.id !== koy),
    }));
    pole.current?.focus();
  }

  function dobavi(red: ProductListItem) {
    void spisak.zapishi((sega) =>
      sega.members.some((edin) => edin.id === red.id)
        ? sega
        : { members: [...sega.members, kamChlen(red, sega.members.length)] });
  }

  return (
    <div className="prod-danni__pole prod-svarz" role="group" aria-labelledby={id}>
      <span className="prod-danni__nadpis" id={id}>
        Вариации
      </span>

      <div>
        {editable && (
          <p className="forma__podskazka">
            Промените в този раздел се записват веднага.
            <span role="status">{spisak.isSaving && ' Записва…'}</span>
          </p>
        )}

        {editable && (
          <TarsachkaZaIzbor
            ref={pole}
            listName="Вариации"
            labelledBy={id}
            taken={chlenove.map((red) => red.id)}
            problem={spisak.problem}
            onPick={dobavi}
          />
        )}

        {/* Списък само от самия продукт значи „без група“. */}
        {chlenove.length <= 1 && (
          <p className="prod-svarz__nyama">Няма закачени вариации.</p>
        )}

        {chlenove.length > 1 && (
          <ul className="prod-savmestimost__spisak prod-svarz__spisak">
            {chlenove.map((red, nomer) => (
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
                  {red.id === productId ? (
                    <span>{red.name} (този продукт)</span>
                  ) : (
                    <Link to={`/produkti/${red.id}`} className="tabl__vrazka">
                      {red.name}
                    </Link>
                  )}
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
                      disabled={nomer === chlenove.length - 1}
                      aria-label={`Премести ${red.name} надолу`}
                      onClick={() => premesti(red.id, 1)}
                    >
                      ↓
                    </button>
                    {red.id !== productId && (
                      <button
                        type="button"
                        className="forma__but forma__but--tih"
                        aria-label={`Махни ${red.name}`}
                        onClick={() => mahni(red.id)}
                      >
                        Махни
                      </button>
                    )}
                  </span>
                )}
              </li>
            ))}
          </ul>
        )}

        {/* Отказът на последния запис, на място: конфликтът (И7) казва кой
            продукт е в чужда група. */}
        {spisak.problem && (
          <p className="forma__greshka" role="alert">
            {spisak.problem}
          </p>
        )}
      </div>

      <Pomosht label="Вариации" text={POMOSHT} />
    </div>
  );
}

/** Редът от търсачката, както ще го върне сървърът: вижда се веднага. */
function kamChlen(red: ProductListItem, sortOrder: number): CompatibleProduct {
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
