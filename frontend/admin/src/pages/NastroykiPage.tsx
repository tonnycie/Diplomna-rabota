import { Link } from 'react-router';

import './Nastroyki.css';

/**
 * Входът към настройките. Етап 6 добавя две — SEO и пренасочванията;
 * следващите етапи слагат доставка, плащане и имейли на същия ред.
 */
export function NastroykiPage() {
  return (
    <section>
      <h1 style={{ fontSize: 26, marginBottom: 8 }}>Настройки</h1>

      <p style={{ color: 'var(--ink2)', fontSize: 14, maxWidth: 640 }}>
        Онова, което важи за целия магазин. Данните за един продукт или една
        категория се пипат на техния екран.
      </p>

      <div className="nastr__spisak">
        <Link className="nastr__karta" to="/nastroyki/seo">
          <h2>SEO</h2>
          <p>
            Шаблони за заглавията и описанията, данните за разметката,
            `robots.txt` и двата предпазителя за индексиране.
          </p>
        </Link>

        <Link className="nastr__karta" to="/nastroyki/magazin">
          <h2>Магазин</h2>
          <p>
            Прагът за безплатна доставка, часът на приключване и банковите
            данни. Пипнати тук, те се сменят навсякъде наведнъж.
          </p>
        </Link>

        <Link className="nastr__karta" to="/nastroyki/danatsi">
          <h2>Данъци</h2>
          <p>
            Регистрацията и ставката на ДДС за новите поръчки и данъците върху
            печалбата по години — ориентирът в „Анализи → Печалба“.
          </p>
        </Link>

        <Link className="nastr__karta" to="/nastroyki/dostavka">
          <h2>Доставка и плащане</h2>
          <p>
            Методите, цените и сроковете. Срокът се изписва като конкретна дата —
            тя се изчислява от работните дни и официалните празници.
          </p>
        </Link>

        <Link className="nastr__karta" to="/nastroyki/prenasochvaniya">
          <h2>Пренасочвания</h2>
          <p>
            Старите адреси и къде отиват. Магазинът пише ред при всяка смяна
            на адрес; пренесен сайт си носи своите.
          </p>
        </Link>
      </div>

      <p style={{ color: 'var(--ink2)', fontSize: 13, marginTop: 20 }}>
        Шаблоните за имейли влизат в следващите етапи.
      </p>
    </section>
  );
}
