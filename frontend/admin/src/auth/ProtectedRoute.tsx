import type { ReactNode } from 'react';

import { useAuth } from './AuthProvider';

interface ProtectedRouteProps {
  /**
   * Политиката, която отваря екрана (решение 9). Същата проверка важи и на
   * сървъра с [Authorize] — тук е само за да не се рисува екран, чиито
   * заявки ще получат 403.
   */
  policy: string;
  children: ReactNode;
}

export function ProtectedRoute({ policy, children }: ProtectedRouteProps) {
  const { hasPolicy } = useAuth();

  if (!hasPolicy(policy)) {
    return (
      <div className="nedostap">
        <h1>Няма достъп</h1>
        <p>
          Тази част от панела е за друга роля. Ако смяташ, че е грешка, поискай достъп от
          администратор.
        </p>
      </div>
    );
  }

  return <>{children}</>;
}
