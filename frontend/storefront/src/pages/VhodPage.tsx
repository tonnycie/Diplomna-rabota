import { useEffect, useState, type FormEvent } from 'react';

import type { Adres } from '../adres';
import { nakadeSledVhod } from '../auth/PazenaZona';
import { useVhodat } from '../auth/Vhodat';
import { Greshka, Karta, Pole, PoleParola, tekstNaGreshka } from '../components/profil/Forma';
import { Vrazka } from '../navigaciya';
import './Profil.css';

/**
 * Вход (Етап 9).
 *
 * Връща посетителя там, където е отивал (`?nakade=`), не винаги в профила:
 * човек, който е натиснал „Любими“ и е бил пратен тук, очаква да се върне на
 * любимите си.
 */
export function VhodPage({ adres }: { adres: Adres }) {
  const { sastoyanie, vlez } = useVhodat();

  const [imeyl, setImeyl] = useState('');
  const [parola, setParola] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  const nakade = nakadeSledVhod(adres.search);

  // Вече влязъл посетител няма работа във формата за вход — например след
  // натискане на „Назад“. Пренасочва се със `replace`, иначе „Назад“ го връща
  // пак тук и той е в капан между две страници.
  useEffect(() => {
    if (sastoyanie === 'vlyazal') {
      adres.idi(nakade, true);
    }
  }, [sastoyanie, adres, nakade]);

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setPrashta(true);

    try {
      await vlez(imeyl, parola);
      adres.idi(nakade, true);
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <main className="wrap pf-wrap" id="sadarzhanie">
      <Karta zaglavie="Вход">
        <Greshka tekst={greshka} />

        <form onSubmit={izprati} noValidate>
          <Pole
            etiket="Имейл"
            stoynost={imeyl}
            promeni={setImeyl}
            vid="email"
            avtomatichno="email"
            zadalzhitelno
          />

          <PoleParola
            etiket="Парола"
            stoynost={parola}
            promeni={setParola}
            avtomatichno="current-password"
          />

          <button type="submit" className="pf-glaven" disabled={prashta}>
            {prashta ? 'Влизане…' : 'Влез'}
          </button>
        </form>

        <p className="pf-pod">
          <a href="/zabravena-parola">Забравена парола?</a>
        </p>

        <p className="pf-pod">
          Нямаш профил?{' '}
          <Vrazka adres={adres} kam={`/registraciya${adres.search}`}>
            Създай си
          </Vrazka>
        </p>
      </Karta>
    </main>
  );
}
