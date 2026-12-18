import { useEffect, useRef, useState } from 'react';

import type { Adres } from '../adres';
import { potvardiImeyl } from '../api/profil';
import { useVhodat } from '../auth/Vhodat';
import { Greshka, Karta, Uspeh, tekstNaGreshka } from '../components/profil/Forma';
import { Vrazka } from '../navigaciya';
import './Profil.css';

/**
 * Потвърждение на имейла по връзката от писмото (Етап 9).
 *
 * Екранът няма форма: връзката носи всичко и потвърждението тръгва само. Човек,
 * който е натиснал връзка в пощата си, не очаква втори бутон.
 *
 * Стражът `pusnato` пази от двойно изпращане в строгия режим на React, където
 * ефектите се пускат два пъти: втората заявка щеше да намери вече потвърден
 * имейл. Това не чупи нищо — сървърът връща успех и втория път (нарочно) — но
 * прави излишна обиколка, а в дневника оставя два записа за едно действие.
 */
export function PotvardiImeylPage({ adres }: { adres: Adres }) {
  const { sastoyanie, opresni } = useVhodat();

  const parametri = new URLSearchParams(adres.search);
  const imeyl = parametri.get('email') ?? '';
  const token = parametri.get('token') ?? '';

  const [greshka, setGreshka] = useState<string | null>(null);
  const [gotovo, setGotovo] = useState(false);
  const pusnato = useRef(false);

  useEffect(() => {
    if (pusnato.current || imeyl === '' || token === '') {
      return;
    }

    pusnato.current = true;

    async function potvardi() {
      try {
        await potvardiImeyl(imeyl, token);
        setGotovo(true);

        // Профилът в паметта още казва „непотвърден“. Опреснява се само ако
        // човекът е влязъл — връзката често се отваря на друго устройство.
        if (sastoyanie === 'vlyazal') {
          await opresni();
        }
      } catch (problem) {
        setGreshka(tekstNaGreshka(problem));
      }
    }

    void potvardi();
  }, [imeyl, token, sastoyanie, opresni]);

  const nepalnaVrazka = imeyl === '' || token === '';

  return (
    <main className="wrap pf-wrap" id="sadarzhanie">
      <Karta zaglavie="Потвърждение на имейла">
        {nepalnaVrazka ? (
          <Greshka tekst="Връзката е непълна. Отвори я от писмото." />
        ) : gotovo ? (
          <>
            <Uspeh tekst="Имейлът е потвърден." />
            <p className="pf-uvod">
              Вече ще получаваш потвържденията за поръчките си на {imeyl}.
            </p>
            <p className="pf-pod">
              <Vrazka adres={adres} kam="/profil">
                Към профила
              </Vrazka>
            </p>
          </>
        ) : greshka !== null ? (
          <>
            <Greshka tekst={greshka} />
            <p className="pf-uvod">
              Връзките важат седем дни. Поискай нова от профила си.
            </p>
            <p className="pf-pod">
              <Vrazka adres={adres} kam="/profil">
                Към профила
              </Vrazka>
            </p>
          </>
        ) : (
          <p className="pf-uvod" role="status">
            Проверяваме връзката…
          </p>
        )}
      </Karta>
    </main>
  );
}
