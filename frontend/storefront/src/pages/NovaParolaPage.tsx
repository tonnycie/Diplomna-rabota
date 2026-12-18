import { useState, type FormEvent } from 'react';

import type { Adres } from '../adres';
import { novaParola } from '../api/profil';
import { Greshka, Karta, PoleParola, Uspeh, tekstNaGreshka } from '../components/profil/Forma';
import { Vrazka } from '../navigaciya';
import './Profil.css';

/**
 * Нова парола по връзка от писмото (Етап 9).
 *
 * Имейлът и токенът идват от адреса — формата не ги показва и не ги пита:
 * човекът вече е доказал, че чете тази поща, а поле за имейл тук би позволило
 * да се подаде ЧУЖД имейл с токен за свой профил.
 */
export function NovaParolaPage({ adres }: { adres: Adres }) {
  const parametri = new URLSearchParams(adres.search);
  const imeyl = parametri.get('email') ?? '';
  const token = parametri.get('token') ?? '';

  const [parola, setParola] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);
  const [gotovo, setGotovo] = useState(false);
  const [prashta, setPrashta] = useState(false);

  const nepalnaVrazka = imeyl === '' || token === '';

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setPrashta(true);

    try {
      await novaParola(imeyl, token, parola);
      setGotovo(true);
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <main className="wrap pf-wrap" id="sadarzhanie">
      <Karta zaglavie="Нова парола">
        {nepalnaVrazka ? (
          <>
            <Greshka tekst="Връзката е непълна. Поискай нова от „Забравена парола“." />
            <p className="pf-pod">
              <Vrazka adres={adres} kam="/zabravena-parola">
                Поискай нова връзка
              </Vrazka>
            </p>
          </>
        ) : gotovo ? (
          <>
            <Uspeh tekst="Паролата е сменена." />
            <p className="pf-uvod">
              Отворените сесии са затворени — влез наново с новата парола.
            </p>
            <p className="pf-pod">
              <Vrazka adres={adres} kam="/vhod">
                Към входа
              </Vrazka>
            </p>
          </>
        ) : (
          <>
            <p className="pf-uvod">Избери си нова парола за {imeyl}.</p>

            <Greshka tekst={greshka} />

            <form onSubmit={izprati} noValidate>
              <PoleParola
                etiket="Нова парола"
                stoynost={parola}
                promeni={setParola}
                avtomatichno="new-password"
                pomosht="Поне 10 знака, с главна и малка буква, цифра и знак."
              />

              <button type="submit" className="pf-glaven" disabled={prashta}>
                {prashta ? 'Запазване…' : 'Запази новата парола'}
              </button>
            </form>
          </>
        )}
      </Karta>
    </main>
  );
}
