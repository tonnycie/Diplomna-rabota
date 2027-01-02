import { useState, type FormEvent } from 'react';

import { ApiError } from '../../api/client';
import { useVhodat } from '../../auth/Vhodat';
import { Greshka, Pole, PoleParola } from './Forma';

interface RegistraciyaFormaProps {
  onUspeh: () => void;
}

/**
 * Регистрацията (решение 10, Р237): име, фамилия, потребителско име, имейл и
 * парола — всички задължителни — плюс трите отметки. Съгласията се записват
 * на сървъра с дата и час; бюлетинът е по избор и е маркиран предварително
 * (решение на собственика).
 *
 * Полевите грешки от сървъра се показват под полетата и отметките. Връзки
 * към „Общи условия“ и „Политика за поверителност“ още няма — страниците
 * идват с Етап 15 (записан дълг).
 */
export function RegistraciyaForma({ onUspeh }: RegistraciyaFormaProps) {
  const { registriray } = useVhodat();

  const [ime, setIme] = useState('');
  const [familiya, setFamiliya] = useState('');
  const [potrebitelskoIme, setPotrebitelskoIme] = useState('');
  const [imeyl, setImeyl] = useState('');
  const [parola, setParola] = useState('');
  const [usloviya, setUsloviya] = useState(false);
  const [poveritelnost, setPoveritelnost] = useState(false);
  const [byuletin, setByuletin] = useState(true);

  const [greshka, setGreshka] = useState<string | null>(null);
  const [poPoleta, setPoPoleta] = useState<Record<string, string>>({});
  const [prashta, setPrashta] = useState(false);

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setPoPoleta({});
    setPrashta(true);

    try {
      await registriray({
        email: imeyl.trim(),
        password: parola,
        firstName: ime.trim(),
        lastName: familiya.trim(),
        username: potrebitelskoIme.trim(),
        acceptTerms: usloviya,
        acceptPrivacy: poveritelnost,
        newsletter: byuletin,
      });

      onUspeh();
    } catch (problem) {
      const poleta = polevite(problem);

      if (Object.keys(poleta).length > 0) {
        setPoPoleta(poleta);
      } else {
        setGreshka(obshtata(problem));
      }
    } finally {
      setPrashta(false);
    }
  }

  return (
    <form onSubmit={izprati} noValidate>
      <Greshka tekst={greshka} />

      <div className="pf-dve">
        <Pole
          etiket="Име"
          stoynost={ime}
          promeni={setIme}
          avtomatichno="given-name"
          zadalzhitelno
          greshka={poPoleta.FirstName}
        />
        <Pole
          etiket="Фамилия"
          stoynost={familiya}
          promeni={setFamiliya}
          avtomatichno="family-name"
          zadalzhitelno
          greshka={poPoleta.LastName}
        />
      </div>

      <Pole
        etiket="Потребителско име"
        stoynost={potrebitelskoIme}
        promeni={setPotrebitelskoIme}
        avtomatichno="username"
        zadalzhitelno
        pomosht="Малки латински букви, цифри и . _ - (3–30 знака). С него можеш и да влизаш."
        greshka={poPoleta.Username}
      />

      <Pole
        etiket="Имейл"
        stoynost={imeyl}
        promeni={setImeyl}
        vid="email"
        avtomatichno="email"
        zadalzhitelno
        greshka={poPoleta.Email}
      />

      <PoleParola
        etiket="Парола"
        stoynost={parola}
        promeni={setParola}
        avtomatichno="new-password"
        pomosht="Поне 10 знака, с главна и малка буква, цифра и знак."
        greshka={poPoleta.Password}
      />

      <Otmetka
        tekst="Съгласен съм с общите условия"
        stoynost={usloviya}
        promeni={setUsloviya}
        greshka={poPoleta.AcceptTerms}
      />

      <Otmetka
        tekst="Запознах се с политиката за поверителност"
        stoynost={poveritelnost}
        promeni={setPoveritelnost}
        greshka={poPoleta.AcceptPrivacy}
      />

      <Otmetka
        tekst="Абонирай ме за бюлетина"
        stoynost={byuletin}
        promeni={setByuletin}
      />

      <button type="submit" className="pf-glaven" disabled={prashta}>
        {prashta ? 'Създаване…' : 'Регистрирай се'}
      </button>
    </form>
  );
}

function Otmetka({
  tekst,
  stoynost,
  promeni,
  greshka,
}: {
  tekst: string;
  stoynost: boolean;
  promeni: (nova: boolean) => void;
  greshka?: string;
}) {
  return (
    <div className="pf-otmetka-blok">
      <label className="pf-otmetka">
        <input
          type="checkbox"
          checked={stoynost}
          onChange={(sabitie) => promeni(sabitie.target.checked)}
          aria-invalid={greshka ? true : undefined}
        />
        <span>{tekst}</span>
      </label>

      {greshka && <p className="pf-greshka-pole">{greshka}</p>}
    </div>
  );
}

/**
 * Полевите грешки от сървъра: ключовете идват с главна буква („Username“) и
 * се ползват направо — формата ги знае по същите имена.
 */
function polevite(problem: unknown): Record<string, string> {
  if (!(problem instanceof ApiError) || !problem.errors) {
    return {};
  }

  const rezultat: Record<string, string> = {};

  for (const [pole, spisak] of Object.entries(problem.errors)) {
    if (spisak.length > 0) {
      rezultat[pole] = spisak.join(' ');
    }
  }

  return rezultat;
}

function obshtata(problem: unknown): string {
  if (problem instanceof ApiError) {
    return problem.message;
  }

  return 'Нещо се обърка. Опитай пак.';
}
