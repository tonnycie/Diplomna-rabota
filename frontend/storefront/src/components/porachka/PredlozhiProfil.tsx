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

  const [parola, setParola] = useState('');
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

    setRabota(true);

    try {
      // Името не се пита пак: то е в поръчката. Но профилът го иска по
      // отделно на малко и фамилно, а поръчката го пази слято (решение 6 на
      // checkout макета) — затова тук се оставя празно и човекът го допълва
      // в профила, ако иска. Разделянето на име по интервал греши при двойни
      // имена и при фамилии с частици.
      await registriray(imeyl, parola, null, null);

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
