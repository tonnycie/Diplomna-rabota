import { useState } from 'react';
import { Link } from 'react-router';

import { poiskayNovaParola } from '../api/auth';
import { ApiError } from '../api/client';
import { AuthKarta, VhodnoPole } from '../auth/AuthKarta';

export function ZabravenaParolaPage() {
  const [email, setEmail] = useState('');
  const [izpratena, setIzpratena] = useState(false);
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  const kamVhoda = (
    <Link className="vhod__vrazka" to="/">
      Към входа
    </Link>
  );

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setBusy(true);

    try {
      await poiskayNovaParola(email);
      setIzpratena(true);
    } catch (problem) {
      setError(
        problem instanceof ApiError && problem.status === 429
          ? 'Прекалено много заявки от това устройство. Опитай пак след час.'
          : 'Нещо се обърка. Опитай пак след малко.',
      );
    } finally {
      setBusy(false);
    }
  }

  if (izpratena) {
    return (
      <AuthKarta
        lead="Забравена парола"
        // Нарочно не се казва „Писмото тръгна към този имейл“: това би
        // превърнало формата в справочник кои имейли съществуват. Сървърът
        // пази същата тайна — връща 204 и за непознат имейл.
        success="Ако имейлът е наш, писмото вече пътува. Провери пощата си, а и папката със спам."
        onSubmit={(event) => event.preventDefault()}
        footer={kamVhoda}
      />
    );
  }

  return (
    <AuthKarta
      lead="Въведи имейла си и ще получиш връзка за нова парола."
      error={error}
      onSubmit={onSubmit}
      footer={kamVhoda}
    >
      <VhodnoPole
        id="email"
        label="Имейл"
        type="email"
        autoComplete="username"
        value={email}
        onChange={setEmail}
      />

      <button className="vhod__butoner" type="submit" disabled={busy}>
        {busy ? 'Изпращане…' : 'Изпрати връзка'}
      </button>
    </AuthKarta>
  );
}
