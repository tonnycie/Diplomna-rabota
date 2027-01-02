import { useState, type FormEvent } from 'react';

import type { Adres } from '../adres';
import { zabravenaParola } from '../api/profil';
import { Greshka, Karta, Pole, Uspeh, tekstNaGreshka } from '../components/profil/Forma';
import { Vrazka } from '../navigaciya';
import './Profil.css';

/**
 * Изгубена парола (решение 14): полето приема потребителско име ИЛИ имейл —
 * писмото винаги отива на имейла на профила.
 *
 * Отговорът е ЕДИН и същ, независимо дали профилът съществува — така е от
 * Етап 1 и екранът не бива да го разваля: съобщението казва „ако имаме такъв
 * профил“, а не „изпратихме ви писмо“.
 */
export function ZabravenaParolaPage({ adres }: { adres: Adres }) {
  const [imeyl, setImeyl] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);
  const [gotovo, setGotovo] = useState(false);
  const [prashta, setPrashta] = useState(false);

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setPrashta(true);

    try {
      await zabravenaParola(imeyl);
      setGotovo(true);
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <main className="wrap pf-wrap" id="sadarzhanie">
      <Karta zaglavie="Изгубена парола">
        {gotovo ? (
          <>
            <Uspeh
              tekst={`Ако имаме профил с „${imeyl}“, изпратихме връзка за нова парола на имейла му.`}
            />
            <p className="pf-uvod">
              Връзката важи един час. Ако не си получил писмо, провери и папката със спам.
            </p>
            <p className="pf-pod">
              <Vrazka adres={adres} kam="/vhod">
                Обратно към входа
              </Vrazka>
            </p>
          </>
        ) : (
          <>
            <p className="pf-uvod">Въведете вашето потребителско име или имейл адрес.</p>

            <Greshka tekst={greshka} />

            <form onSubmit={izprati} noValidate>
              <Pole
                etiket="Потребителско име или имейл адрес"
                stoynost={imeyl}
                promeni={setImeyl}
                avtomatichno="username"
                zadalzhitelno
              />

              <button type="submit" className="pf-glaven" disabled={prashta}>
                {prashta ? 'Изпращане…' : 'Изпрати връзка'}
              </button>
            </form>

            <p className="pf-pod">
              <Vrazka adres={adres} kam="/vhod">
                Сетих се паролата
              </Vrazka>
            </p>
          </>
        )}
      </Karta>
    </main>
  );
}
