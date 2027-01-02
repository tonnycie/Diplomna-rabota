import { useState } from 'react';

import { ApiError } from '../../api/client';
import { useVhodat } from '../../auth/Vhodat';
import { Pole } from './Pole';

/**
 * Профилът се предлага СЛЕД поръчката, не преди нея (решение 12 на макета).
 *
 * 42% от сайтовете искат регистрация преди или по време на плащането, и в
 * тестовете това се представя по-зле от предложението тук — когато всички
 * данни вече са въведени и остава единствено парола. Около един на четири
 * изоставя заради искане за профил; затова входът на checkout-а беше връзка, а
 * това е мястото, където профилът има смисъл.
 *
 * Ползите са КОНКРЕТНИ. „Създай си профил“ не убеждава никого: човекът току-що
 * е получил каквото е искал и няма причина да прави нищо повече.
 *
 * Имейлът е готов и НЕ се въвежда наново — остава само парола.
 */
export function PredlozhiProfil({ imeyl }: { imeyl: string }) {
  const { registriray } = useVhodat();

  const [ime, setIme] = useState('');
  const [familiya, setFamiliya] = useState('');
  const [potrebitelskoIme, setPotrebitelskoIme] = useState('');
  const [parola, setParola] = useState('');
  const [usloviya, setUsloviya] = useState(false);
  const [poveritelnost, setPoveritelnost] = useState(false);
  const [byuletin, setByuletin] = useState(true);
  const [greshka, setGreshka] = useState<string | null>(null);
  const [rabota, setRabota] = useState(false);
  const [gotovo, setGotovo] = useState(false);

  if (gotovo) {
    return (
      <section className="got__profil got__profil--gotov" aria-labelledby="got-profil-h">
        <h2 id="got-profil-h">Профилът е готов</h2>

        <p>
          Влязъл си. Следващия път адресът се попълва сам, а тази поръчка ще се
          появи в профила ти, щом я свържем с него.
        </p>
      </section>
    );
  }

  return (
    <section className="got__profil" aria-labelledby="got-profil-h">
      <h2 id="got-profil-h">Остава само парола</h2>

      <p className="got__profil-vavedenie">
        Данните ти вече са въведени. С парола те стават профил:
      </p>

      <ul className="got__polzi">
        <li>адресът не се въвежда отново при следващата поръчка;</li>
        <li>поръчките стоят на едно място, с номерата и датите им;</li>
        <li>напомняне за пълнител, когато му дойде времето.</li>
      </ul>

      <form className="got__profil-forma" onSubmit={izprati} noValidate>
        <p className="got__profil-imeyl">
          Профилът ще е на <strong>{imeyl}</strong>
        </p>

        {/* Регистрацията вече иска име, фамилия и потребителско име (Р237).
            Името не се взема от поръчката: тя го пази слято, а разделянето
            по интервал греши при двойни имена и фамилии с частици. */}
        <Pole id="got-ime" etiket="Име" zadalzhitelno>
          {(opisva) => (
            <input
              className="por-inp"
              id="got-ime"
              autoComplete="given-name"
              value={ime}
              aria-describedby={opisva}
              onChange={(sabitie) => setIme(sabitie.target.value)}
            />
          )}
        </Pole>

        <Pole id="got-familiya" etiket="Фамилия" zadalzhitelno>
          {(opisva) => (
            <input
              className="por-inp"
              id="got-familiya"
              autoComplete="family-name"
              value={familiya}
              aria-describedby={opisva}
              onChange={(sabitie) => setFamiliya(sabitie.target.value)}
            />
          )}
        </Pole>

        <Pole
          id="got-potrebitelsko"
          etiket="Потребителско име"
          zadalzhitelno
          obyasnenie="Малки латински букви, цифри и . _ - (3–30 знака)."
        >
          {(opisva) => (
            <input
              className="por-inp"
              id="got-potrebitelsko"
              autoComplete="username"
              maxLength={30}
              value={potrebitelskoIme}
              aria-describedby={opisva}
              onChange={(sabitie) => setPotrebitelskoIme(sabitie.target.value)}
            />
          )}
        </Pole>

        <Pole id="got-parola" etiket="Парола" zadalzhitelno greshka={greshka}>
          {(opisva) => (
            <input
              className="por-inp"
              id="got-parola"
              type="password"
              autoComplete="new-password"
              value={parola}
              aria-describedby={opisva}
              aria-invalid={greshka ? true : undefined}
              onChange={(sabitie) => {
                setParola(sabitie.target.value);
                setGreshka(null);
              }}
            />
          )}
        </Pole>

        <label className="got__profil-otmetka">
          <input
            type="checkbox"
            checked={usloviya}
            onChange={(sabitie) => setUsloviya(sabitie.target.checked)}
          />
          <span>Съгласен съм с общите условия</span>
        </label>

        <label className="got__profil-otmetka">
          <input
            type="checkbox"
            checked={poveritelnost}
            onChange={(sabitie) => setPoveritelnost(sabitie.target.checked)}
          />
          <span>Запознах се с политиката за поверителност</span>
        </label>

        <label className="got__profil-otmetka">
          <input
            type="checkbox"
            checked={byuletin}
            onChange={(sabitie) => setByuletin(sabitie.target.checked)}
          />
          <span>Абонирай ме за бюлетина</span>
        </label>

        <button className="por__but por__but--glaven" type="submit" disabled={rabota}>
          {rabota ? 'Създава се…' : 'Създай профил'}
        </button>
      </form>

      <p className="got__profil-posle">
        Не искаш профил? Нищо не се губи — поръчката върви по същия начин, а
        връзката от писмото я отваря по всяко време.
      </p>
    </section>
  );

  async function izprati(sabitie: React.FormEvent) {
    sabitie.preventDefault();

    if (rabota) {
      return;
    }

    if (parola.length < 8) {
      setGreshka('Паролата трябва да е поне 8 знака.');

      return;
    }

    if (!usloviya || !poveritelnost) {
      setGreshka('Отбележи общите условия и политиката за поверителност.');

      return;
    }

    setRabota(true);

    try {
      await registriray({
        email: imeyl,
        password: parola,
        firstName: ime.trim(),
        lastName: familiya.trim(),
        username: potrebitelskoIme.trim(),
        acceptTerms: usloviya,
        acceptPrivacy: poveritelnost,
        newsletter: byuletin,
      });

      setGotovo(true);
    } catch (problem) {
      setGreshka(
        problem instanceof ApiError
          ? problem.message
          : 'Профилът не се създаде. Опитай пак или се регистрирай по-късно.',
      );
    } finally {
      setRabota(false);
    }
  }
}
