import { useEffect, useState, type FormEvent } from 'react';

import {
  chetiProfil,
  smeniParola,
  smeniPotrebitelskoIme,
  zapishiProfil,
  type Profil,
} from '../../api/profil';
import { Greshka, Pole, PoleParola, Uspeh, tekstNaGreshka } from './Forma';

/**
 * Настройки на профила (Етап 9): данни за контакт и смяна на парола.
 *
 * Двете са отделни форми с отделни бутони нарочно: смяната на парола отменя
 * сесии и иска текущата парола, а смяната на телефон — не. Един бутон за двете
 * би значел, че човек, който иска да поправи телефона си, трябва да напише и
 * паролата си.
 *
 * Имейлът НЕ се сменя оттук: новият адрес иска потвърждение и отмяна на
 * сесиите, тоест е отделно действие с друга тежест. Влиза в Етап 24 заедно с
 * останалите права по GDPR, и екранът го КАЗВА, вместо да мълчи.
 */
export function ProfilNastroyki() {
  const [profil, setProfil] = useState<Profil | null>(null);
  const [greshka, setGreshka] = useState<string | null>(null);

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

  if (profil === null) {
    return greshka === null ? (
      <p className="pf-chaka" role="status">
        Зареждане…
      </p>
    ) : (
      <Greshka tekst={greshka} />
    );
  }

  return (
    <>
      <DanniForma profil={profil} zapisan={setProfil} />
      <ImeForma profil={profil} zapisan={setProfil} />
      <ParolaForma />
    </>
  );
}

function DanniForma({
  profil,
  zapisan,
}: {
  profil: Profil;
  zapisan: (nov: Profil) => void;
}) {
  const [ime, setIme] = useState(profil.firstName ?? '');
  const [familiya, setFamiliya] = useState(profil.lastName ?? '');
  const [telefon, setTelefon] = useState(profil.phone ?? '');
  const [byuletin, setByuletin] = useState(profil.newsletterSubscribed);
  const [greshka, setGreshka] = useState<string | null>(null);
  const [uspeh, setUspeh] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setUspeh(null);
    setPrashta(true);

    try {
      const nov = await zapishiProfil(
        prazno(ime),
        prazno(familiya),
        prazno(telefon),
        byuletin,
      );

      zapisan(nov);
      setUspeh('Данните са запазени.');
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <section className="pf-blok" aria-labelledby="pf-danni-h">
      <h2 id="pf-danni-h">Данни за контакт</h2>

      <Greshka tekst={greshka} />
      <Uspeh tekst={uspeh} />

      <form onSubmit={izprati} noValidate>
        <div className="pf-dve">
          <Pole etiket="Име" stoynost={ime} promeni={setIme} avtomatichno="given-name" />
          <Pole
            etiket="Фамилия"
            stoynost={familiya}
            promeni={setFamiliya}
            avtomatichno="family-name"
          />
        </div>

        <Pole
          etiket="Телефон"
          stoynost={telefon}
          promeni={setTelefon}
          vid="tel"
          avtomatichno="tel"
          pomosht="Куриерът звъни на него преди доставка."
        />

        <div className="pf-pole">
          <label htmlFor="pf-imeyl">Имейл</label>
          <input id="pf-imeyl" type="email" value={profil.email} readOnly disabled />
          <p className="pf-pomosht">
            Смяната на имейл иска потвърждение на новия адрес — идва в по-късен етап.
          </p>
        </div>

        {/* Бюлетинът се пуска и спира оттук (решение 10): отметката от
            регистрацията не е окончателна присъда. */}
        <label className="pf-otmetka">
          <input
            type="checkbox"
            checked={byuletin}
            onChange={(sabitie) => setByuletin(sabitie.target.checked)}
          />
          <span>Абониран съм за бюлетина</span>
        </label>

        <button type="submit" className="pf-glaven" disabled={prashta}>
          {prashta ? 'Запазване…' : 'Запази данните'}
        </button>
      </form>
    </section>
  );
}

/**
 * Смяната на потребителското име (решение 5): с него се влиза, а пътят на
 * сървъра работи само върху себе си — чужд профил няма как да се посочи.
 * Сесиите остават: името не пътува в токена.
 */
function ImeForma({
  profil,
  zapisan,
}: {
  profil: Profil;
  zapisan: (nov: Profil) => void;
}) {
  const [novo, setNovo] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);
  const [uspeh, setUspeh] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setUspeh(null);
    setPrashta(true);

    try {
      const nov = await smeniPotrebitelskoIme(novo.trim());

      zapisan(nov);
      setNovo('');
      setUspeh('Потребителското име е сменено.');
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <section className="pf-blok" aria-labelledby="pf-ime-h">
      <h2 id="pf-ime-h">Потребителско име</h2>

      <Greshka tekst={greshka} />
      <Uspeh tekst={uspeh} />

      <form onSubmit={izprati} noValidate>
        <div className="pf-pole">
          <label htmlFor="pf-tekushto-ime">Текущо</label>
          <input id="pf-tekushto-ime" type="text" value={profil.username} readOnly disabled />
        </div>

        <Pole
          etiket="Ново потребителско име"
          stoynost={novo}
          promeni={setNovo}
          avtomatichno="username"
          pomosht="Малки латински букви, цифри и . _ - (3–30 знака). С него можеш да влизаш вместо с имейла."
        />

        <button type="submit" className="pf-glaven" disabled={prashta || novo.trim() === ''}>
          {prashta ? 'Сменяне…' : 'Смени името'}
        </button>
      </form>
    </section>
  );
}

function ParolaForma() {
  const [tekushta, setTekushta] = useState('');
  const [nova, setNova] = useState('');
  const [greshka, setGreshka] = useState<string | null>(null);
  const [uspeh, setUspeh] = useState<string | null>(null);
  const [prashta, setPrashta] = useState(false);

  async function izprati(sabitie: FormEvent) {
    sabitie.preventDefault();

    setGreshka(null);
    setUspeh(null);
    setPrashta(true);

    try {
      await smeniParola(tekushta, nova);

      setTekushta('');
      setNova('');
      setUspeh('Паролата е сменена. Другите отворени сесии са затворени.');
    } catch (problem) {
      setGreshka(tekstNaGreshka(problem));
    } finally {
      setPrashta(false);
    }
  }

  return (
    <section className="pf-blok" aria-labelledby="pf-parola-h">
      <h2 id="pf-parola-h">Смяна на паролата</h2>

      <Greshka tekst={greshka} />
      <Uspeh tekst={uspeh} />

      <form onSubmit={izprati} noValidate>
        <PoleParola
          etiket="Текуща парола"
          stoynost={tekushta}
          promeni={setTekushta}
          avtomatichno="current-password"
        />

        <PoleParola
          etiket="Нова парола"
          stoynost={nova}
          promeni={setNova}
          avtomatichno="new-password"
          pomosht="Поне 10 знака, с главна и малка буква, цифра и знак."
        />

        <button type="submit" className="pf-glaven" disabled={prashta}>
          {prashta ? 'Сменяне…' : 'Смени паролата'}
        </button>
      </form>
    </section>
  );
}

function prazno(stoynost: string): string | null {
  return stoynost.trim() === '' ? null : stoynost.trim();
}
