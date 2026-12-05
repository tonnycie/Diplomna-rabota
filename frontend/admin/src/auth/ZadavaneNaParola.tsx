import { useState } from 'react';
import { Link, useSearchParams } from 'react-router';

import { ApiError } from '../api/client';
import { useAuth } from './AuthProvider';
import { AuthKarta, VhodnoPole } from './AuthKarta';

interface ZadavaneNaParolaProps {
  lead: string;
  butonTekst: string;
  /** Записва паролата по токена. Двата потока пращат различни полета. */
  zapishi: (email: string, token: string, parola: string) => Promise<void>;
  /** Какво се казва, когато сървърът откаже токена. */
  nevalidnaVrazka: string;
}

/**
 * Нулиране на парола и приемане на покана са един и същ екран: имейл и токен
 * от адреса, парола два пъти, после влизане. Различават се по текста и по
 * крайната точка — затова са един компонент с две обвивки, а не две почти
 * еднакви страници, които после се разминават при всяка поправка.
 */
export function ZadavaneNaParola({
  lead,
  butonTekst,
  zapishi,
  nevalidnaVrazka,
}: ZadavaneNaParolaProps) {
  const [parametri] = useSearchParams();
  const { login } = useAuth();

  const email = parametri.get('email') ?? '';
  const token = parametri.get('token') ?? '';

  const [parola, setParola] = useState('');
  const [potvarzhdenie, setPotvarzhdenie] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [gotovo, setGotovo] = useState(false);
  const [busy, setBusy] = useState(false);

  // Адрес без имейл или без токен не може да свърши работа — казва се
  // веднага, вместо човекът да измисли парола и да получи отказ след това.
  const vrazkataERazvalena = !email || !token;

  const kamVhoda = (
    <Link className="vhod__vrazka" to="/">
      Към входа
    </Link>
  );

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();

    if (parola !== potvarzhdenie) {
      setError('Двете пароли не съвпадат.');
      return;
    }

    setError(null);
    setBusy(true);

    try {
      await zapishi(email, token, parola);
    } catch (problem) {
      setError(opishiGreshka(problem, nevalidnaVrazka));
      setBusy(false);
      return;
    }

    // Паролата е записана. Влизаме сами: човекът я написа два пъти преди
    // секунда и няма смисъл да я иска трети път. Ако влизането не стане —
    // например ограничаването на честотата го е хванало — паролата пак е
    // сменена, и точно това трябва да му се каже, иначе ще реши, че нищо
    // не е станало, и ще поиска нова връзка.
    try {
      await login(email, parola);
    } catch {
      setGotovo(true);
      setBusy(false);
    }
  }

  if (gotovo) {
    return (
      <AuthKarta
        lead={lead}
        success="Паролата е записана. Влез с нея."
        onSubmit={(event) => event.preventDefault()}
        footer={kamVhoda}
      />
    );
  }

  return (
    <AuthKarta
      lead={lead}
      error={error ?? (vrazkataERazvalena ? nevalidnaVrazka : null)}
      onSubmit={onSubmit}
      footer={kamVhoda}
    >
      {!vrazkataERazvalena && (
        <>
          <p className="vhod__komu">{email}</p>

          <VhodnoPole
            id="parola"
            label="Нова парола"
            type="password"
            autoComplete="new-password"
            value={parola}
            onChange={setParola}
            hint="Поне 10 знака, с главна и малка буква, цифра и знак като ! или -"
          />

          <VhodnoPole
            id="potvarzhdenie"
            label="Повтори паролата"
            type="password"
            autoComplete="new-password"
            value={potvarzhdenie}
            onChange={setPotvarzhdenie}
          />

          <button className="vhod__butoner" type="submit" disabled={busy}>
            {busy ? 'Записване…' : butonTekst}
          </button>
        </>
      )}
    </AuthKarta>
  );
}

function opishiGreshka(problem: unknown, nevalidnaVrazka: string): string {
  if (!(problem instanceof ApiError)) {
    return 'Нещо се обърка. Опитай пак след малко.';
  }

  if (problem.status === 429) {
    return 'Прекалено много опити. Изчакай малко и опитай пак.';
  }

  // Слабата парола си заслужава истинското съобщение: сървърът го е съставил
  // от правилата на Identity и то не казва нищо за чужд профил.
  if (problem.code === 'auth.weak_password') {
    return problem.message;
  }

  // Непознат имейл, изтекъл токен, вече използван токен и подправен токен
  // идват под един код — нарочно. Съобщението на сървъра е вярно, но не
  // казва какво да направи човекът; затова екранът слага своето.
  if (problem.code === 'auth.invalid_reset_token' || problem.code === 'auth.invalid_invite') {
    return nevalidnaVrazka;
  }

  return problem.message;
}
