import { evro } from '@shared/pari';

import type { LentaBezplatnaDostavka } from '../../api/kolichka';

/**
 * Лентата „остават още … до безплатна доставка“ (Етап 10, Р101).
 *
 * ЕДИН компонент за трите места, на които макетите я рисуват: продуктовата
 * страница, количката и мини количката. Числото идва от една настройка и се
 * смята от едно правило в домейна — а макетите го изписват на ръка на три
 * места, което е точно начинът магазинът да обещае различни прагове.
 *
 * Двете състояния са от макета: под прага — частично запълване и остатъкът в
 * текста; над прага — пълна лента и потвърждение.
 */
export function LentaDostavka({
  lenta,
  klas,
}: {
  lenta: LentaBezplatnaDostavka;
  klas?: string;
}) {
  if (!lenta.show) {
    return null;
  }

  const dyal = Math.round(lenta.progress * 100);

  return (
    <p className={klas === undefined ? 'dostavka' : `dostavka ${klas}`}>
      <svg
        aria-hidden="true"
        width="17"
        height="17"
        viewBox="0 0 24 24"
        fill="none"
        stroke="currentColor"
        strokeWidth="1.7"
        strokeLinecap="round"
        strokeLinejoin="round"
      >
        <path d="M3 7h11v9H3z" />
        <path d="M14 10.5h3.6L21 13.6V16h-7z" />
        <circle cx="7.2" cy="18" r="1.9" />
        <circle cx="17" cy="18" r="1.9" />
      </svg>

      <span>
        {lenta.reached ? (
          'Доставката е безплатна за тази поръчка'
        ) : (
          <>
            Остават още <b>{evro(lenta.remaining)}</b> до безплатна доставка
          </>
        )}
      </span>

      {/*
        Лентата е картинка, не данни: числото вече е в текста до нея. Затова
        `aria-hidden` — екранен четец, който прочете и двете, казва едно и
        също два пъти.
      */}
      <span className="dostavka__lenta" aria-hidden="true">
        <i style={{ width: `${dyal}%` }} />
      </span>
    </p>
  );
}
