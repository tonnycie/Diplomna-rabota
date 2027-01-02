import { createContext, use, useCallback, useEffect, useMemo, useState } from 'react';
import type { ReactNode } from 'react';

import { api, refreshAccessToken, setAccessToken } from '../api/client';

export const ROLES = {
  administrator: 'Администратор',
  manager: 'Управител',
  editor: 'Редактор',
} as const;

/**
 * Петте политики на сървъра (решение 9). Панелът вече НЕ преписва кои роли
 * какво могат — пита /api/auth/permissions, където важи същата проверка като
 * [Authorize]. Така нова роля от екрана „Роли“ вижда правилните менюта без
 * промяна по панела.
 */
export const POLICIES = {
  admin: 'policy.admin',
  catalog: 'policy.catalog',
  orders: 'policy.orders',
  content: 'policy.content',
  staff: 'policy.staff',
} as const;

export interface AuthUser {
  id: string;
  email: string;
  username: string;
  firstName: string | null;
  lastName: string | null;
  roles: string[];
}

interface LoginResponse {
  accessToken: string;
  accessTokenExpiresAt: string;
  user: AuthUser;
}

interface PermissionsResponse {
  policies: string[];
}

type AuthStatus = 'checking' | 'anonymous' | 'authenticated';

interface AuthContextValue {
  status: AuthStatus;
  user: AuthUser | null;
  login: (email: string, password: string) => Promise<void>;
  logout: () => Promise<void>;
  hasPolicy: (policy: string) => boolean;
}

const AuthContext = createContext<AuthContextValue | null>(null);

export function AuthProvider({ children }: { children: ReactNode }) {
  const [status, setStatus] = useState<AuthStatus>('checking');
  const [user, setUser] = useState<AuthUser | null>(null);
  const [policies, setPolicies] = useState<string[]>([]);

  // При зареждане на панела питаме дали refresh бисквитката още важи.
  // Ако да — влизаме без екран за вход. Политиките се четат ПРЕДИ
  // състоянието да стане „влязъл“: иначе менюто за миг е празно и подскача.
  useEffect(() => {
    let cancelled = false;

    async function restore() {
      const renewed = await refreshAccessToken();

      if (cancelled) {
        return;
      }

      if (!renewed) {
        setStatus('anonymous');
        return;
      }

      try {
        const [me, prava] = await Promise.all([
          api.get<AuthUser>('/api/auth/me'),
          api.get<PermissionsResponse>('/api/auth/permissions'),
        ]);

        if (!cancelled) {
          setUser(me);
          setPolicies(prava.policies);
          setStatus('authenticated');
        }
      } catch {
        if (!cancelled) {
          setStatus('anonymous');
        }
      }
    }

    void restore();

    return () => {
      cancelled = true;
    };
  }, []);

  const login = useCallback(async (email: string, password: string) => {
    const result = await api.post<LoginResponse>('/api/auth/login', { email, password });

    setAccessToken(result.accessToken);

    const prava = await api.get<PermissionsResponse>('/api/auth/permissions');

    setPolicies(prava.policies);
    setUser(result.user);
    setStatus('authenticated');
  }, []);

  const logout = useCallback(async () => {
    try {
      await api.post('/api/auth/logout');
    } finally {
      setAccessToken(null);
      setUser(null);
      setPolicies([]);
      setStatus('anonymous');
    }
  }, []);

  const value = useMemo<AuthContextValue>(
    () => ({
      status,
      user,
      login,
      logout,
      hasPolicy: (policy: string) => policies.includes(policy),
    }),
    [status, user, policies, login, logout],
  );

  return <AuthContext value={value}>{children}</AuthContext>;
}

export function useAuth(): AuthContextValue {
  const context = use(AuthContext);

  if (!context) {
    throw new Error('useAuth трябва да се ползва вътре в <AuthProvider>.');
  }

  return context;
}
