import { Fragment } from 'react';
import type { ReactNode } from 'react';

import { useKolichkata } from '../../kolichka/Kolichkata';
import { IconPhone, IconReturn, IconTruck } from '../icons';

/** „50 €“ за цяло число, „61,50 €“ иначе — както го пише човек. */
function pragZaLentata(prag: number): string {
  const format = new Intl.NumberFormat('bg-BG', {
    minimumFractionDigits: Number.isInteger(prag) ? 0 : 2,
    maximumFractionDigits: 2,
  });

  return `${format.format(prag)}\u00a0€`;
}

/**
 * Служебната лента. На десктоп съобщенията стоят едно до друго; под 860px
 * се сменят на всеки 4 секунди, за да не отпадне нито едно.
 *
 * Прагът се чете от количката (Р251), не е зашит: той идва и при празна
 * количка, а смяна в „Магазин“ трябва да смени и лентата, и количката
 * наведнъж — иначе двете обещават различни числа. Докато количката се чете и
 * при праг нула съобщението го няма, а с него и разделителят. Останалите
 * съобщения се преномерират, защото при намалено движение се вижда само
 * първото: лента без него би била празна.
 */
export function TopStrip() {
  const { kolichka, zarezhda } = useKolichkata();

  const prag = zarezhda ? 0 : kolichka.freeShipping.threshold;

  const saobshteniya: { klyuch: string; sadarzhanie: ReactNode }[] = [];

  if (prag > 0) {
    saobshteniya.push({
      klyuch: 'dostavka',
      sadarzhanie: (
        <>
          <IconTruck />
          Безплатна доставка над <strong>{pragZaLentata(prag)}</strong>
        </>
      ),
    });
  }

  saobshteniya.push(
    {
      klyuch: 'vrashtane',
      sadarzhanie: (
        <>
          <IconReturn />
          Връщане до <strong>14 дни</strong>
        </>
      ),
    },
    {
      klyuch: 'telefon',
      sadarzhanie: (
        <>
          <IconPhone />
          Обадете се за <strong>консултация</strong>
        </>
      ),
    },
  );

  return (
    <div className="topstrip">
      <div className={saobshteniya.length === 2 ? 'topbar topbar--dve wrap' : 'topbar wrap'}>
        {saobshteniya.map((saobshtenie, nomer) => (
          <Fragment key={saobshtenie.klyuch}>
            {nomer > 0 && (
              <span className="sep" aria-hidden="true">·</span>
            )}
            <span className={`msg msg--${nomer + 1}`}>{saobshtenie.sadarzhanie}</span>
          </Fragment>
        ))}
      </div>
    </div>
  );
}
