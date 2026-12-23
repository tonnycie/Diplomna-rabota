import type { Adres } from '../../adres';
import { Vrazka } from '../../navigaciya';

type Stapka = 'kolichka' | 'dostavka' | 'gotovo';

const REDAT: { id: Stapka; etiket: string; adres: string }[] = [
  { id: 'kolichka', etiket: 'Количка', adres: '/kolichka' },
  { id: 'dostavka', etiket: 'Доставка и плащане', adres: '/poracha' },
  // Третата стъпка няма СВОЙ адрес: тя е една поръчка, а не страница, на
  // която се отива предварително. Затова адресът е празен — стъпката се
  // откроява, когато се стигне до нея, но никога не е връзка.
  { id: 'gotovo', etiket: 'Готово', adres: '' },
];

/**
 * Трите стъпки (Етап 10).
 *
 * Checkout макетът ги описва точно: „Количка → Доставка и плащане → Готово.
 * Активната е откроена, изминатата е с отметка и остава кликаема.“ И посочва
 * какво прави конкурентът: количката показва стъпки без откроена активна, а
 * самият checkout няма индикатор изобщо.
 *
 * Три, не четири, защото доставката и плащането са един екран: разделянето им
 * на две страници добавя зареждане и връщане назад, без да намалява полетата.
 *
 * Бъдещите стъпки НЕ са връзки — те още не съществуват, а връзка напред кара
 * човека да мисли, че може да прескочи своята.
 */
export function Stapki({ stapka, adres }: { stapka: Stapka; adres: Adres }) {
  const sega = REDAT.findIndex((red) => red.id === stapka);

  return (
    <nav className="stapki" aria-label="Стъпки на поръчката">
      <ol>
        {REDAT.map((red, nomer) => {
          const minala = nomer < sega;
          const aktivna = nomer === sega;

          return (
            <li
              key={red.id}
              className={
                aktivna ? 'stapki__red stapki__red--akt' : minala ? 'stapki__red stapki__red--min' : 'stapki__red'
              }
              aria-current={aktivna ? 'step' : undefined}
            >
              <span className="stapki__nomer" aria-hidden="true">
                {minala ? '✓' : nomer + 1}
              </span>

              {minala && red.adres !== '' ? (
                <Vrazka adres={adres} kam={red.adres}>
                  {red.etiket}
                </Vrazka>
              ) : (
                <span>{red.etiket}</span>
              )}
            </li>
          );
        })}
      </ol>
    </nav>
  );
}
