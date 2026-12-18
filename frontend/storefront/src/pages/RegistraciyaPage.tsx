import { useEffect, useState, type FormEvent } from 'react';

import type { Adres } from '../adres';
import { nakadeSledVhod } from '../auth/PazenaZona';
import { useVhodat } from '../auth/Vhodat';
import { Greshka, Karta, Pole, PoleParola, tekstNaGreshka } from '../components/profil/Forma';
import { Vrazka } from '../navigaciya';
import './Profil.css';

/**
 * Регистрация (Етап 9).
 *
 * Полетата са четири, от които две задължителни: имейл и парола. Името и
 * фамилията не са (Р91) — те се искат при първата поръчка, защото куриерът ги
 * носи на товарителницата, а поле, което не е нужно сега, намалява
 * регистрациите.
 *
 * След успех посетителят ВЛИЗА веднага (Р85) и продължава натам, накъдето е
 * отивал. Екран „провери си пощата“ няма: потвърждението не е врата.
 */
export function RegistraciyaPage({ adres }: { adres: Adres }) {
  const { sastoyanie, registriray } = useVhodat();

  const [imeyl, setImeyl] = useState('');
  const [parola, setParola] = useState('');
  const [ime, setIme] = useState('');
  const [familiya, setFamiliya] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  const nakade = nakadeSledVhod(adres.search);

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
      await registriray(
        imeyl,
        parola,
        ime.trim() === '' ? null : ime,
        familiya.trim() === '' ? null : familiya,
      );

      adres.idi(nakade, true);
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <main className="wrap pf-wrap" id="sadarzhanie">
      <Karta zaglavie="Създай профил">
        <p className="pf-uvod">
          Нужни са само имейл и парола. Името ще го попълниш при първата поръчка.
        </p>

        <Greshka tekst={greshka} />

        <form onSubmit={izprati} noValidate>
          <Pole
            etiket="Имейл"
            stoynost={imeyl}
            promeni={setImeyl}
            vid="email"
            avtomatichno="email"
            zadalzhitelno
            pomosht="С него влизаш и получаваш потвържденията за поръчките си."
          />

          <PoleParola
            etiket="Парола"
            stoynost={parola}
            promeni={setParola}
            avtomatichno="new-password"
            pomosht="Поне 10 знака, с главна и малка буква, цифра и знак."
          />

          <div className="pf-dve">
            <Pole etiket="Име" stoynost={ime} promeni={setIme} avtomatichno="given-name" />
            <Pole
              etiket="Фамилия"
              stoynost={familiya}
              promeni={setFamiliya}
              avtomatichno="family-name"
            />
          </div>

          <button type="submit" className="pf-glaven" disabled={prashta}>
            {prashta ? 'Създаване…' : 'Създай профил'}
          </button>
        </form>

        <p className="pf-pod">
          Имаш профил?{' '}
          <Vrazka adres={adres} kam={`/vhod${adres.search}`}>
            Влез
          </Vrazka>
        </p>
      </Karta>
    </main>
  );
}
