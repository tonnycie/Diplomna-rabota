import { useState } from 'react';

import { ApiError } from '../api/client';
import { useAuth } from '../auth/AuthProvider';
import './LoginPage.css';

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
          ? problem.message
          : 'Нещо се обърка. Опитай пак след малко.',
      );
    } finally {
      setBusy(false);
    }
  }

  return (
    <main className="vhod">
      <form className="vhod__karta" onSubmit={onSubmit}>
        <h1 className="vhod__logo">Перо.</h1>
        <p className="vhod__lead">Вход в административния панел</p>

        {/* role="alert" — екранният четец съобщава грешката веднага */}
        {error && (
          <p className="vhod__greshka" role="alert">
            {error}
          </p>
        )}

        <label className="vhod__pole" htmlFor="email">
          Имейл
          <input
            id="email"
            name="email"
            type="email"
            autoComplete="username"
            required
            value={email}
            onChange={(event) => setEmail(event.target.value)}
          />
        </label>

        <label className="vhod__pole" htmlFor="parola">
          Парола
          <input
            id="parola"
            name="password"
            type="password"
            autoComplete="current-password"
            required
            value={password}
            onChange={(event) => setPassword(event.target.value)}
          />
        </label>

        <button className="vhod__butoner" type="submit" disabled={busy}>
          {busy ? 'Влизане…' : 'Влез'}
        </button>
      </form>
    </main>
  );
}