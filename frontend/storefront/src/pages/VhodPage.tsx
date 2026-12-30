import { useEffect } from 'react';

import type { Adres } from '../adres';
import { nakadeSledVhod } from '../auth/PazenaZona';
import { useVhodat } from '../auth/Vhodat';
import { RegistraciyaForma } from '../components/profil/RegistraciyaForma';
import { VhodForma } from '../components/profil/VhodForma';
import './Profil.css';

/**
 * Вход и регистрация на една страница, в две части (решение 11): вляво „Влез
 * в профила си“, вдясно „Регистрирай се“ — както във WooCommerce. На тясна
 * ширина (≤860 px) двете части са една под друга.
 *
 * Връща посетителя там, където е отивал (`?nakade=`), не винаги в профила:
 * човек, който е натиснал „Любими“ и е бил пратен тук, очаква да се върне на
 * любимите си.
 */
export function VhodPage({ adres }: { adres: Adres }) {
  const { sastoyanie } = useVhodat();

  const nakade = nakadeSledVhod(adres.search);

  // Вече влязъл посетител няма работа тук — например след „Назад“.
  // Пренасочва се със `replace`, иначе „Назад“ го връща пак тук.
  useEffect(() => {
    if (sastoyanie === 'vlyazal') {
      adres.idi(nakade, true);
    }
  }, [sastoyanie, adres, nakade]);

  return (
    <main className="wrap pf-wrap pf-wrap--shirok" id="sadarzhanie">
      <div className="pf-dve-karti">
        <section className="pf-karta" aria-labelledby="vhod-zaglavie">
          <h1 id="vhod-zaglavie">Влез в профила си</h1>
          <VhodForma onUspeh={() => adres.idi(nakade, true)} />
        </section>

        {/* id-то е целта на „Създаване на акаунт“ от попъпа в хедъра. */}
        <section className="pf-karta" id="registraciya" aria-labelledby="reg-zaglavie">
          <h2 id="reg-zaglavie">Регистрирай се</h2>
          <RegistraciyaForma onUspeh={() => adres.idi(nakade, true)} />
        </section>
      </div>
    </main>
  );
}
