import { useState } from 'react';
import { Link } from 'react-router';

import { ApiError } from '../api/client';
import { useAuth } from '../auth/AuthProvider';
import { AuthKarta, VhodnoPole } from '../auth/AuthKarta';

export function LoginPage() {
  const { login } = useAuth();

  const [email, setEmail] = useState('');
  const [password, setPassword] = useState('');
  const [error, setError] = useState<string | null>(null);
  const [busy, setBusy] = useState(false);

  async function onSubmit(event: React.FormEvent<HTMLFormElement>) {
    event.preventDefault();
    setError(null);
    setBusy(true);

    try {
      await login(email, password);
    } catch (problem) {
      setError(
        problem instanceof ApiError
          ? // 429 носи своето съобщение от сървъра; за всичко останало то е
            // „Грешен имейл или парола“ — едно и също за непознат имейл и за
            // грешна парола, нарочно.
            problem.message
          : 'Нещо се обърка. Опитай пак след малко.',
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <AuthKarta
      lead="Вход в административния панел"
      error={error}
      onSubmit={onSubmit}
      footer={
        <Link className="vhod__vrazka" to="/zabravena-parola">
          Забравена парола
        </Link>
      }
    >
      {/* Едно поле за двете (решение 5): стойност с @ се търси по имейл,
          останалото — по потребителско име. type="text", не "email" —
          иначе браузърът спира „admin“ още преди сървъра. */}
      <VhodnoPole
        id="email"
        label="Потребителско име или имейл"
        type="text"
        autoComplete="username"
        value={email}
        onChange={setEmail}
      />

      <VhodnoPole
        id="parola"
        label="Парола"
        type="password"
        autoComplete="current-password"
        value={password}
        onChange={setPassword}
      />

      <button className="vhod__butoner" type="submit" disabled={busy}>
        {busy ? 'Влизане…' : 'Влез'}
      </button>
    </AuthKarta>
  );
}
