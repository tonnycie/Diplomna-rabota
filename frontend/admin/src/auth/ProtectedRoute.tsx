import type { ReactNode } from 'react';

import { useAuth } from './AuthProvider';

interface ProtectedRouteProps {
  roles: string[];
  children: ReactNode;
}

export function ProtectedRoute({ roles, children }: ProtectedRouteProps) {
  const { hasRole } = useAuth();

  if (!roles.some((role) => hasRole(role))) {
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