import type { MouseEvent, ReactNode } from 'react';

import type { Adres } from './adres';

/**
 * Връзка ВЪТРЕ в профилната зона, без презареждане (Етап 9).
 *
 * Останалата витрина ползва обикновени `<a href>` нарочно: всеки неин адрес се
 * рендира от сървъра (Р1), значи презареждането показва същата страница и
 * работи без JavaScript. В профила е обратното — съдържанието е лично и
 * сървърът рендира само рамката, затова презареждането там значи още една
 * обиколка за токена и празен екран по средата.
 *
 * Елементът пак е `<a href>`, не бутон: средният бутон, Ctrl+клик и „отвори в
 * нов таб“ трябва да работят, а те работят само на истинска връзка. Прихваща
 * се само обикновеният ляв клик.
 */
export function Vrazka({
  adres,
  kam,
  className,
  children,
  'aria-current': ariaCurrent,
}: {
  adres: Adres;
  kam: string;
  className?: string;
  children: ReactNode;
  'aria-current'?: 'page' | undefined;
}) {
  function natisni(sabitie: MouseEvent<HTMLAnchorElement>) {
    // Клик с модификатор или с друг бутон значи „отвори другаде“ — браузърът
    // знае какво да прави и не бива да му се пречи.
    if (
      sabitie.defaultPrevented ||
      sabitie.button !== 0 ||
      sabitie.metaKey ||
      sabitie.ctrlKey ||
      sabitie.shiftKey ||
      sabitie.altKey
    ) {
      return;
    }

    sabitie.preventDefault();
    adres.idi(kam);
  }

  return (
    <a href={kam} className={className} aria-current={ariaCurrent} onClick={natisni}>
      {children}
    </a>
  );
}
