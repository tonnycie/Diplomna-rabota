import { evro } from '@shared/pari';

import type { Adres } from '../adres';
import { Stapki } from '../components/kolichka/Stapki';
import { useKolichkata } from '../kolichka/Kolichkata';
import { Vrazka } from '../navigaciya';

import './Kolichka.css';

/**
 * Доставката и плащането — Етап 12.
 *
 * Екранът влиза СЕГА и празен, защото бутонът в количката води някъде, а
 * „някъде“ не бива да е 404. Р90 от Етап 9 реши същото за „Моите поръчки“:
 * връзка, която води на нищо, е по-лоша от екран, който казва какво предстои.
 *
 * Разликата с обикновена заглушка е, че този екран ПОКАЗВА количката: човекът
 * вижда, че изборът му е стигнал дотук, вместо да се чуди дали се е изгубил.
 */
export function PorachkaPage({ adres }: { adres: Adres }) {
  const { kolichka, zarezhda } = useKolichkata();

  return (
    <main className="wrap kol" id="sadarzhanie">
      <Stapki stapka="dostavka" adres={adres} />

      <h1 className="kol__h1">Доставка и плащане</h1>

      {zarezhda ? (
        <p className="kol__sastoyanie">Зареждане…</p>
      ) : kolichka.items.length === 0 ? (
        <div className="kol__prazna">
          <p>Количката е празна.</p>
          <p className="kol__prazna-red">Няма какво да се поръча.</p>
          <Vrazka adres={adres} kam="/" className="kol__but kol__but--glaven">
            Към магазина
          </Vrazka>
        </div>
      ) : (
        <div className="kol__prazna">
          <p>
            Поръчката е за {kolichka.itemCount === 1 ? '1 продукт' : `${kolichka.itemCount} продукта`}
            {' '}на стойност {evro(kolichka.subtotal)}.
          </p>

          <p className="kol__prazna-red">
            Методите на доставка, плащането и завършването на поръчката влизат в
            следващите етапи. Количката е запазена — ще я намериш тук и после.
          </p>

          <Vrazka adres={adres} kam="/kolichka" className="kol__but">
            Назад към количката
          </Vrazka>
        </div>
      )}
    </main>
  );
}
