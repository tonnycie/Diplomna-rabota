import { useEffect, useState } from 'react';

import type { Adres } from '../../adres';
import { chetiProfil, izpratiPakPotvarzhdenie, type Profil } from '../../api/profil';
import { Vrazka } from '../../navigaciya';
import { Greshka, Uspeh, tekstNaGreshka } from './Forma';

/**
 * Прегледът на профила (Етап 9).
 *
 * Носи напомнянето за непотвърден имейл. То е ПОКАНА, не преграда (Р85): казва
 * какво печели човекът, не какво му е забранено, защото забрана няма.
 */
export function ProfilPregled({ adres }: { adres: Adres }) {
  const [profil, setProfil] = useState<Profil | null>(null);
  const [greshka, setGreshka] = useState<string | null>(null);
  const [uspeh, setUspeh] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  useEffect(() => {
    let otkazano = false;

    async function cheti() {
      try {
        const kazan = await chetiProfil();

        if (!otkazano) {
          setProfil(kazan);
        }
      } catch (problem) {
        if (!otkazano) {
          setGreshka(tekstNaGreshka(problem));
        }
      }
    }

    void cheti();

    return () => {
      otkazano = true;
    };
  }, []);

  async function izpratiPak() {
    setGreshka(null);
    setUspeh(null);
    setPrashta(true);

    try {
      await izpratiPakPotvarzhdenie();
      setUspeh('Изпратихме ново писмо. Провери пощата си.');
      setProfil(await chetiProfil());
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  if (greshka !== null && profil === null) {
    return <Greshka tekst={greshka} />;
  }

  if (profil === null) {
    return (
      <p className="pf-chaka" role="status">
        Зареждане…
      </p>
    );
  }

  return (
    <>
      {profil.emailConfirmed ? null : (
        <section className="pf-napomnyane" aria-labelledby="pf-napomnyane-h">
          <h2 id="pf-napomnyane-h">Потвърди имейла си</h2>
          <p>
            Пратихме връзка на {profil.email}. С потвърден имейл ще получаваш
            потвържденията за поръчките си и ще можеш да си върнеш паролата, ако я
            забравиш.
          </p>

          <Greshka tekst={greshka} />
          <Uspeh tekst={uspeh} />

          <button
            type="button"
            className="pf-vtoren"
            onClick={() => void izpratiPak()}
            disabled={prashta || !profil.canResendConfirmation}
          >
            {prashta ? 'Изпращане…' : 'Изпрати писмото пак'}
          </button>

          {profil.canResendConfirmation ? null : (
            <p className="pf-pomosht">
              Писмото е изпратено преди малко. Изчакай няколко минути.
            </p>
          )}
        </section>
      )}

      <section className="pf-blok" aria-labelledby="pf-danni-h">
        <h2 id="pf-danni-h">Данни за контакт</h2>

        <dl className="pf-danni">
          <dt>Имейл</dt>
          <dd>{profil.email}</dd>

          <dt>Име</dt>
          <dd>{Imeto(profil) ?? <span className="pf-prazno">не е попълнено</span>}</dd>

          <dt>Телефон</dt>
          <dd>{profil.phone ?? <span className="pf-prazno">не е попълнен</span>}</dd>
        </dl>

        <Vrazka adres={adres} kam="/profil/nastroyki" className="pf-vtoren">
          Промени данните
        </Vrazka>
      </section>

      <section className="pf-blok" aria-labelledby="pf-bruz-h">
        <h2 id="pf-bruz-h">Бърз достъп</h2>

        <ul className="pf-bruz">
          <li>
            <Vrazka adres={adres} kam="/profil/porachki">
              Моите поръчки
            </Vrazka>
          </li>
          <li>
            <Vrazka adres={adres} kam="/profil/adresi">
              Моите адреси
            </Vrazka>
          </li>
        </ul>
      </section>
    </>
  );
}

function Imeto(profil: Profil): string | null {
  const parcheta = [profil.firstName, profil.lastName].filter(
    (parche): parche is string => parche !== null && parche.trim() !== '',
  );

  return parcheta.length === 0 ? null : parcheta.join(' ');
}
